#!/usr/bin/env python3
"""Regression report of one pipeline run: test results per level + job durations.

usage: regression_report.py timing.json summaries/ regression-report.json
  timing.json - job durations collected from the GitHub API
  summaries/  - directory with the JSON summaries written by test_report.py
"""
import glob
import json
import os
import sys

LEVEL_ORDER = ["Unit", "Integration", "API", "UI/E2E"]


def fmt(seconds) -> str:
    seconds = float(seconds)
    return f"{seconds:.1f} s" if seconds < 60 else f"{int(seconds // 60)} min {seconds % 60:.0f} s"


def main(timing_path, summaries_dir, out_path):
    timing = json.load(open(timing_path, encoding="utf-8"))
    levels = [json.load(open(p, encoding="utf-8"))
              for p in glob.glob(os.path.join(summaries_dir, "**", "*.json"), recursive=True)]
    levels.sort(key=lambda s: LEVEL_ORDER.index(s["level"]) if s["level"] in LEVEL_ORDER else 99)

    totals = {k: sum(s[k] for s in levels) for k in ("total", "passed", "failed", "flaky", "skipped")}
    report = {**timing, "levels": levels, "totals": totals}
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)

    icon = "✅" if totals["failed"] == 0 and all(j["conclusion"] == "success" for j in timing["jobs"]) else "❌"
    lines = [
        f"# {icon} Regression report",
        "",
        f"Commit `{timing['sha'][:7]}` · run {timing['run_id']} (attempt {timing['attempt']}) · "
        f"wall-clock time **{fmt(timing['wall_clock_seconds'])}**",
        "",
        "## Tests per level",
        "",
        "| Level | Total | Passed | Failed | Flaky | Skipped | Test time |",
        "|---|---:|---:|---:|---:|---:|---:|",
    ]
    for s in levels:
        lines.append(f"| {s['level']} | {s['total']} | {s['passed']} | {s['failed']} | {s['flaky']} "
                     f"| {s['skipped']} | {fmt(s['wall_seconds'])} |")
    lines.append(f"| **All** | **{totals['total']}** | **{totals['passed']}** | **{totals['failed']}** "
                 f"| **{totals['flaky']}** | **{totals['skipped']}** | |")

    failed = [(s["level"], name) for s in levels for name in s["failed_tests"]]
    if failed:
        lines += ["", "## Failed tests", ""] + [f"- **{lvl}**: `{name}`" for lvl, name in failed]

    lines += ["", "## Job durations", "", "| Job | Result | Duration |", "|---|---|---:|"]
    for job in sorted(timing["jobs"], key=lambda j: j["started_at"]):
        mark = {"success": "✅", "failure": "❌", "cancelled": "⚪"}.get(job["conclusion"], "")
        lines.append(f"| {job['name']} | {mark} {job['conclusion']} | {fmt(job['seconds'])} |")

    markdown = "\n".join(lines) + "\n"
    print(markdown)
    if os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf-8") as f:
            f.write(markdown)


if __name__ == "__main__":
    main(*sys.argv[1:4])
