"""Starts a GitHub Actions workflow with the GitHub CLI, waits for it and downloads its artifacts.

Used by the experiment-all.yml workflow (GH_TOKEN = the workflow token) and usable locally (gh auth login).

  python3 experiment/dispatch.py experiment-detection.yml --ref develop -f defects= -f baseline_runs=3 \\
      --title "Defect detection (all)" --download detection-matrix --out experiment/results

The run is identified by its title (the run-name of the workflow), so that several runs of the same
workflow can be started at the same time. Prints the conclusion of the run; the exit code is 0 unless
--strict is given.
"""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time


def gh(*args, check=True, retries=4):
    """Runs the GitHub CLI; repeats a failed call after a pause (rate limits, short outages of the API)."""
    for attempt in range(retries + 1):
        p = subprocess.run(['gh', *args], capture_output=True, text=True)
        if p.returncode == 0 or not check:
            return p.stdout
        if attempt == retries:
            raise RuntimeError(f'gh {" ".join(args[:3])} failed: {p.stderr.strip()[:500]}')
        time.sleep(30 * (attempt + 1))


def run_list(workflow):
    return json.loads(gh('run', 'list', '--workflow', workflow, '--limit', '50', '--json', 'databaseId,displayTitle'))


def dispatch(workflow, fields, ref, title):
    """Starts the workflow and returns the id of the new run (found by its title)."""
    before = {r['databaseId'] for r in run_list(workflow)}
    args = ['workflow', 'run', workflow]
    for k, v in fields.items():
        args += ['-f', f'{k}={v}']
    if ref:
        args += ['--ref', ref]
    gh(*args)
    for _ in range(60):   # the new run appears in the list after a few seconds
        time.sleep(8)
        new = [r['databaseId'] for r in run_list(workflow)
               if r['databaseId'] not in before and r['displayTitle'].strip() == title.strip()]
        if new:
            return max(new)
    raise RuntimeError(f'The run titled "{title}" of {workflow} was not found')


def wait(run_id, interval=45):
    """Polls the run until it is completed (one API call per poll) and returns its conclusion."""
    while True:
        info = json.loads(gh('run', 'view', str(run_id), '--json', 'status,conclusion'))
        if info['status'] == 'completed':
            return info['conclusion']
        time.sleep(interval)


def download(run_id, pattern, out):
    """Downloads the artifacts matching the pattern and merges their files into the directory out."""
    os.makedirs(out, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        gh('run', 'download', str(run_id), '--pattern', pattern, '--dir', tmp, check=False)
        for art in glob.glob(os.path.join(tmp, '*')):
            src = art if os.path.isdir(art) else tmp
            shutil.copytree(src, out, dirs_exist_ok=True)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('workflow')
    p.add_argument('--ref')
    p.add_argument('-f', action='append', default=[], metavar='NAME=VALUE', help='workflow input')
    p.add_argument('--title', required=True, help='exact title (run-name) of the started run')
    p.add_argument('--download', help='pattern of the artifacts to download')
    p.add_argument('--out', default='experiment/results')
    p.add_argument('--strict', action='store_true', help='exit with an error unless the run succeeded')
    args = p.parse_args()
    fields = dict(x.split('=', 1) for x in args.f)
    run_id = dispatch(args.workflow, fields, args.ref, args.title)
    print(f'started run {run_id}: {args.title}', flush=True)
    conclusion = wait(run_id)
    print(f'run {run_id} finished: {conclusion}', flush=True)
    if args.download:
        download(run_id, args.download, args.out)
    if args.strict and conclusion != 'success':
        sys.exit(1)


if __name__ == '__main__':
    main()
