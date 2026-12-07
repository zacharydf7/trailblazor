"""Tallies the browser tests CI retried, from the retried-tests artifacts of its recent runs on main.

    python3 .github/scripts/flake_tally.py RUNS_FOLDER TALLY_FILE FLAKY_FILE

RUNS_FOLDER holds a folder per run, named by its id, with that run's retried-tests artifacts inside, and the run ids in
RUNS_FOLDER/order.txt. A run with no artifact ran no browser tests, or came before CI kept them, and is left out.
TALLY_FILE gets the comment for #280, and FLAKY_FILE the tests retried in at least FLAKY_RUNS of the counted runs, one
per line. It reads three environment variables: MARKER, the line the comment starts with; WINDOW_DAYS, how many days
the runs cover; and FLAKY_RUNS.
"""

import json
import os
import sys
from datetime import datetime, timezone
from pathlib import Path

MARKER = os.environ["MARKER"]
WINDOW_DAYS = int(os.environ["WINDOW_DAYS"])
FLAKY_RUNS = int(os.environ["FLAKY_RUNS"])


def read_runs(folder):
    runs = []
    for run_id in (folder / "order.txt").read_text().split():
        files = list((folder / run_id).rglob("retried-tests.jsonl"))
        if not files:
            continue
        records = [json.loads(line) for file in files for line in file.read_text().splitlines() if line.strip()]
        runs.append((run_id, records))
    return runs


def tally(runs):
    tests = {}
    for run_id, records in runs:
        for record in records:
            entry = tests.setdefault(record["test"], {"runs": set(), "failed_again": 0, "browsers": set()})
            entry["runs"].add(run_id)
            entry["failed_again"] += 0 if record["passedOnRetry"] else 1
            entry["browsers"].update(name for name in record["browsers"].split(",") if name)
    return sorted(tests.items(), key=lambda item: (-len(item[1]["runs"]), -item[1]["failed_again"], item[0]))


def comment(runs, tests):
    today = datetime.now(timezone.utc).strftime("%Y-%m-%d")
    lines = [MARKER, f"## Flake tally, updated {today}", ""]
    if not runs:
        lines.append(f"No finished CI run on main in the last {WINDOW_DAYS} days saved a list of retried tests.")
        return "\n".join(lines) + "\n"
    lines.append(f"Browser tests CI retried across the {len(runs)} finished runs on main in the last {WINDOW_DAYS} days "
                 "that saved a list of retried tests.")
    lines.append(f"A test retried in {FLAKY_RUNS} or more of them gets an issue of its own.")
    lines.append("")
    if not tests:
        lines.append("None.")
        return "\n".join(lines) + "\n"
    lines += ["| Test | Browsers | Runs with a retry | Failed again |", "| --- | --- | --- | --- |"]
    for name, entry in tests:
        short = name.removeprefix("Trailblazor.BrowserTests.")
        browsers = ", ".join(sorted(entry["browsers"])) or "-"
        lines.append(f"| `{short}` | {browsers} | {len(entry['runs'])} | {entry['failed_again']} |")
    return "\n".join(lines) + "\n"


def main():
    folder, tally_file, flaky_file = (Path(arg) for arg in sys.argv[1:4])
    runs = read_runs(folder)
    tests = tally(runs)
    tally_file.write_text(comment(runs, tests))
    flaky_file.write_text("".join(f"{name}\n" for name, entry in tests if len(entry["runs"]) >= FLAKY_RUNS))


if __name__ == "__main__":
    main()
