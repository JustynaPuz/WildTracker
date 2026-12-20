# Experiment: selection of regression tests

Tools and data for the experiment of the master's thesis (comparison of variants of the test suite).

| File | Description |
|---|---|
| `extract_tests.py` | List of all tests with their level (unit, integration, api, ui, e2e) and number of cases -> `tests.json` |
| `map_requirements.py` | Assignment of tests to requirements F01-F17, N1-N3 -> `tests-requirements.csv`, `requirements-matrix.json` and a Markdown table |
| `requirements-matrix.md` | Requirements x test levels matrix (number of test cases) |
| `defects.json` | Catalog of 80 defects (8 categories x 10): file, code change, description, requirements, class, severity |
| `defect-catalog.md` | Readable version of the catalog with its construction rules (generated: `defects.py export`) |
| `defects.py` | Injecting one defect into the code and restoring the original |
| `build_variants.py` | Composition of variants W1-W5: all tests of the dominant levels + a greedy supplement up to 20/20 requirements -> `variants/W*.json`, `variants/variant-composition.md` |
| `variants.json` | Studied variants of the test suite (W0-W6): test levels or a list of selected tests (`"*"` = the whole level) |
| `detection.py` | Detection measurement: every defect separately, the full test suite, the result of every test |
| `detection_matrix.py` | Test x defect matrix, test times, effectiveness and requirement coverage of the variants |
| `variant.py` | Test run arguments of a variant (for the `experiment-timing.yml` workflow) |
| `timing.py` | Repeated measurements of the regression time of the variants in GitHub Actions and their analysis |
| `select_tests.py` | Test selection (variant W6): ILP, greedy method and a two-stage heuristic, cross-validation, Pareto front |
| `results_latex.py` | LaTeX tables, pgfplots figures and macros with values for chapter 6 of the thesis (the generated text is Polish) |
| `common.py` | Shared functions: test identifiers, levels, reading of TRX and Playwright reports |
| `dispatch.py` | Starts a GitHub Actions workflow with `gh`, waits for it and downloads its artifacts (used by `experiment-all.yml` and `timing.py`) |
| `workflows/` | Source of the GitHub Actions workflows `experiment-all.yml`, `experiment-detection.yml` and `experiment-timing.yml` |

Rebuilding (from the repository root):

```bash
python3 experiment/extract_tests.py
python3 experiment/map_requirements.py > experiment/requirements-matrix.md
python3 experiment/build_variants.py
```

The assignment uses rules (the test file + keywords in the name), so after adding new tests
review `tests-requirements.csv` and fix the rules if needed.

Injecting defects (always one at a time; `revert` before the next one):

```bash
python3 experiment/defects.py check          # does the catalog match the current code
python3 experiment/defects.py apply D-BL01   # injects a defect
python3 experiment/defects.py revert         # restores the original file
```

## Whole experiment in one run (overnight)

The workflow **Experiment - full run** (`experiment-all.yml`) does steps 1-4 below in one run: the detection matrix, the
times of W0-W5, the selection of W6, the time of W6, the analysis and the LaTeX tables. Start it from Actions
(Run workflow, branch `develop`; inputs: `repetitions` of the time measurement, default 10, `baseline_runs`, `defects`).
In the morning download the artifact `all-results` (the whole `experiment/results/`, including `latex/`).
The child runs (`experiment-detection.yml`, `experiment-timing.yml`) are visible in the Actions list.

## Course of the experiment

> The workflow files of the experiment are in `experiment/workflows/` (the source) and are copied to
> `.github/workflows/` (GitHub runs them from there). After changing the source copy it again:
> `cp experiment/workflows/*.yml .github/workflows/`.
> The detection workflow starts with the `catalog` job: it checks the catalog and builds the code with all defects at once.

1. **Defect detection** (locally or in GitHub Actions):

   ```bash
   cd Tests/WildTracker.UI.Tests && npm ci && npx playwright install chromium && cd ../..
   python3 experiment/detection.py baseline --repetitions 3   # code without a defect, finds flaky tests
   python3 experiment/detection.py defects                    # the 80 defects one by one; can be interrupted and resumed
   python3 experiment/detection.py status
   python3 experiment/detection_matrix.py                     # results/detection-matrix.csv and the summary
   ```

   The same in GitHub Actions (in parallel, about 20 defects at a time): the workflow **Experiment - defect
   detection** (`experiment-detection.yml`); the results are in the artifact `detection-matrix`.
   Locally you need the .NET SDK, Docker and Node; one run takes several minutes, so the whole series takes hours.

2. **Variant W6**: a list of tests determined by an algorithm from the detection matrix and the W0 times
   (first measure W0 in step 3, because the job overheads are determined from its times):

   ```bash
   pip install scipy numpy
   python3 experiment/timing.py run --variants W0 --repetitions 25
   python3 experiment/select_tests.py              # results/selection.md and results/W6-tests.json
   ```

   Commit the file `results/W6-tests.json` to the repository before measuring the time of W6.

3. **Regression time** of every variant in GitHub Actions (the workflow `experiment-timing.yml` must be on the
   default branch; a logged-in `gh` is needed):

   ```bash
   python3 experiment/timing.py run --repetitions 25 --ref develop
   python3 experiment/timing.py analyze                       # results/timing-summary.md, results/timing.csv
   ```

Test identifiers: for .NET `<class>.<method>` (the `[TestCase]` cases of one method are counted together),
for Playwright `<file> › <describe> › <title>`. A test detects a defect if it passes in all runs without
a defect and fails in all runs with the defect.

4. **Tables and figures for the thesis** (after steps 1-3):

   ```bash
   python3 experiment/results_latex.py --out ~/Desktop/OKNO/Magisterska/Latex/EE-dyplom/wyniki
   ```
