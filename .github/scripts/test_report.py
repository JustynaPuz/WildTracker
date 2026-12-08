#!/usr/bin/env python3
"""Turns test results of one test level into a readable report.

Reads .trx files (dotnet test) or a Playwright JSON report and writes:
  * a Markdown section to $GITHUB_STEP_SUMMARY (counts, durations, failed and slowest tests),
  * a JSON summary used later by the regression report of the whole pipeline.

usage: test_report.py --level "Unit" --format trx --out summary.json TestResults/*.trx
       test_report.py --level "E2E"  --format playwright --out summary.json results.json
"""
import argparse
import glob
import json
import os
import re
import sys
import xml.etree.ElementTree as ET
from datetime import datetime

TRX_NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def parse_timespan(value: str) -> float:
    """TRX durations look like 00:00:01.2345678."""
    match = re.match(r"(\d+):(\d+):(\d+(?:\.\d+)?)", value or "")
    if not match:
        return 0.0
    h, m, s = match.groups()
    return int(h) * 3600 + int(m) * 60 + float(s)


def parse_iso(value: str) -> datetime:
    # .NET writes 7 fractional digits, Python accepts at most 6
    value = re.sub(r"(\.\d{6})\d+", r"\1", value)
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


def read_trx(paths):
    tests, starts, finishes = [], [], []
    for path in paths:
        root = ET.parse(path).getroot()
        times = root.find("t:Times", TRX_NS)
        if times is not None and times.get("start") and times.get("finish"):
            starts.append(parse_iso(times.get("start")))
            finishes.append(parse_iso(times.get("finish")))
        for result in root.iterfind(".//t:UnitTestResult", TRX_NS):
            outcome = result.get("outcome", "")
            status = {"Passed": "passed", "Failed": "failed", "Error": "failed",
                      "Timeout": "failed", "Aborted": "failed"}.get(outcome, "skipped")
            message = result.findtext(".//t:ErrorInfo/t:Message", default="", namespaces=TRX_NS)
            tests.append({
                "name": result.get("testName", "?"),
                "status": status,
                "seconds": parse_timespan(result.get("duration", "")),
                "message": message.strip(),
            })
    wall = (max(finishes) - min(starts)).total_seconds() if starts else sum(t["seconds"] for t in tests)
    return tests, wall


def read_playwright(paths):
    tests, wall = [], 0.0

    def walk(suite, titles):
        titles = titles + ([suite["title"]] if suite.get("title") else [])
        for spec in suite.get("specs", []):
            for test in spec.get("tests", []):
                results = test.get("results", [])
                status = {"expected": "passed", "unexpected": "failed",
                          "flaky": "flaky", "skipped": "skipped"}.get(test.get("status"), "failed")
                errors = [e.get("message", "") for r in results for e in r.get("errors", [])]
                name = " › ".join(titles[1:] + [spec["title"]])  # titles[0] is the file name
                tests.append({
                    "name": f"[{test.get('projectName', '')}] {name}",
                    "status": status,
                    "seconds": sum(r.get("duration", 0) for r in results) / 1000,
                    "retries": max(0, len(results) - 1),
                    "message": re.sub(r"\x1b\[[0-9;]*m", "", errors[-1]).strip() if errors else "",
                })
        for child in suite.get("suites", []):
            walk(child, titles)

    for path in paths:
        report = json.load(open(path, encoding="utf-8"))
        wall += report.get("stats", {}).get("duration", 0) / 1000
        for suite in report.get("suites", []):
            walk(suite, [])
    return tests, wall


def fmt_seconds(seconds: float) -> str:
    return f"{seconds:.2f} s" if seconds < 60 else f"{int(seconds // 60)} min {seconds % 60:.0f} s"


def markdown(level, summary, tests):
    icon = "✅" if summary["failed"] == 0 else "❌"
    lines = [
        f"## {icon} {level} tests",
        "",
        "| Total | Passed | Failed | Flaky | Skipped | Test time |",
        "|---:|---:|---:|---:|---:|---:|",
        f"| {summary['total']} | {summary['passed']} | {summary['failed']} | {summary['flaky']} "
        f"| {summary['skipped']} | {fmt_seconds(summary['wall_seconds'])} |",
        "",
    ]
    failed = [t for t in tests if t["status"] == "failed"]
    if failed:
        lines += ["### Failed tests", ""]
        for t in failed:
            message = (t["message"] or "no message").splitlines()
            first = message[0][:200] if message else ""
            lines += [f"<details><summary><code>{t['name']}</code>: {first}</summary>", "",
                      "```", "\n".join(message[:40]), "```", "</details>", ""]
    flaky = [t for t in tests if t["status"] == "flaky"]
    if flaky:
        lines += ["### Flaky tests (passed after a retry)", ""]
        lines += [f"- `{t['name']}` (retries: {t['retries']})" for t in flaky] + [""]
    slowest = sorted(tests, key=lambda t: t["seconds"], reverse=True)[:5]
    if slowest:
        lines += ["<details><summary>Slowest tests</summary>", "", "| Test | Time |", "|---|---:|"]
        lines += [f"| `{t['name']}` | {fmt_seconds(t['seconds'])} |" for t in slowest]
        lines += ["", "</details>", ""]
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--level", required=True)
    parser.add_argument("--format", choices=["trx", "playwright"], required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("patterns", nargs="+")
    args = parser.parse_args()

    paths = sorted({p for pattern in args.patterns for p in glob.glob(pattern, recursive=True)})
    if not paths:
        print(f"::warning title={args.level} tests::No result files found for {args.patterns}")
        tests, wall = [], 0.0
    else:
        tests, wall = (read_trx if args.format == "trx" else read_playwright)(paths)

    count = lambda status: sum(1 for t in tests if t["status"] == status)
    summary = {
        "level": args.level,
        "total": len(tests),
        "passed": count("passed"),
        "failed": count("failed"),
        "flaky": count("flaky"),
        "skipped": count("skipped"),
        "wall_seconds": round(wall, 2),
        "sum_test_seconds": round(sum(t["seconds"] for t in tests), 2),
        "failed_tests": [t["name"] for t in tests if t["status"] == "failed"],
        "flaky_tests": [t["name"] for t in tests if t["status"] == "flaky"],
    }
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2, ensure_ascii=False)

    # failures also become annotations, visible on the run page and in the PR
    for t in tests:
        if t["status"] == "failed":
            first = (t["message"].splitlines() or [""])[0].replace("%", "%25")
            print(f"::error title={args.level}: {t['name']}::{first[:300]}")

    report = markdown(args.level, summary, tests)
    print(report)
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as f:
            f.write(report + "\n")


if __name__ == "__main__":
    sys.exit(main())
