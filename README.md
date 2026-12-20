# WildTracker

WildTracker is a learning project that simulates a real-world web application used to register and review **wildlife observations**.  
The app works on **synthetic (controlled) data** so it can be reliably used for automation, regression testing, and CI/CD practice.

The main goal is not the domain itself, but building a realistic environment to practice:
- designing a clean backend API,
- creating a modern frontend,
- and setting up a test strategy (unit / API / integration / UI / E2E) that stays fast in CI/CD while still catching defects.

---

## What the app does (MVP)

WildTracker lets users:
- manage a list of **species** (CRUD),
- create and edit **observations** (CRUD),
- browse observations with **filters** (e.g., species and date range),
- authenticate and use role-based permissions (**JWT + RBAC**).

---

## Tech Stack

### Backend
- **.NET (C#)** — ASP.NET Core Web API  
- **PostgreSQL**
- **Entity Framework Core** (schema created on startup with `EnsureCreated`; no migrations yet)
- **JWT authentication** + role-based access control (RBAC)
- **OpenAPI** document with **Scalar** UI for API documentation

### Frontend
- **React** (separate web app communicating with the backend via REST API)

### Testing
- **NUnit** + **NSubstitute** — unit tests (`Tests/WildTracker.Unit.Tests`)
- **Testcontainers (PostgreSQL)** + **Respawn** — integration tests of the persistence layer: repositories and EF Core against a real database, no HTTP (`Tests/WildTracker.Integration.Tests/Persistence`)
- **WebApplicationFactory** + **Testcontainers (PostgreSQL)** — API tests over HTTP against the in-process API (`Tests/WildTracker.Integration.Tests/API`)
- **Playwright (TypeScript)** — UI and E2E tests against the Docker Compose stack (`Tests/WildTracker.UI.Tests`)

### Dev & Runtime
- **Docker Compose** (repeatable local and CI environments)

---

## Why this project exists

WildTracker is designed to be close to what you see in commercial projects:
- separate frontend + backend,
- authentication and permissions,
- a database schema created and seeded automatically on startup,
- repeatable environment with Docker,
- automated tests executed in CI/CD.

This makes it a good playground for learning automation engineering and building a strong portfolio project.

---

## Setup and running

### Option A — Docker (recommended)

**Prerequisites:** Docker Desktop installed and running.

```bash
# From the WildTracker/ directory (where docker-compose.yml is located):
docker compose up --build
```

This starts three containers:

| Container | URL |
|-----------|-----|
| Frontend (React) | http://localhost:5173 |
| Backend API + docs (Scalar) | http://localhost:5000/scalar/v1 |
| PostgreSQL | localhost:5432 |

The database schema is created automatically on first startup. Data is persisted in a named Docker volume (`postgres_data`).

To stop everything:
```bash
docker compose down
```

To stop and delete all data (wipe the database):
```bash
docker compose down -v
```

---

### Option B — Local development

**Prerequisites:** .NET 10 SDK, Node.js 22+, PostgreSQL 16.

**1. Start PostgreSQL** and create a database named `wildtracker` with user `wildtracker` / password `wildtracker`, or update `Api/appsettings.json` with your connection string.

**2. Run the backend:**
```bash
cd Api
dotnet run
# API available at http://localhost:5000
# API docs at http://localhost:5000/scalar/v1
```

**3. Run the frontend:**
```bash
cd frontend
npm install
npm run dev
# App available at http://localhost:5173
```

The Vite dev server proxies `/api/*` requests to `http://localhost:5000`, so the frontend talks to the local backend automatically.

---

## How to use the application

### Animals

Navigate to **Animals** (`/animals`) to:
- View all registered animals in a table
- Create a new animal with identifier, name, species, health status, and optional description
- Delete an animal (only when it has no sighting reports)
- Animal identifiers are unique regardless of letter case

### Sighting Reports

Navigate to **Reports** (`/reports`) to:
- Browse sighting reports with optional filters by animal and status
- Create a new report (select animal, date/time observed, report type, source, GPS coordinates)
- **Approve** or **Reject** pending reports
- Edit a report while it is **Pending** (reviewed reports are read-only; notes can still be added)
- View and add **observation notes** on any report (click the *Notes* button in a row)
- Delete a report
- Rejected reports do not count as sightings: they are left out of the movement trail, "Last seen" and the species and monthly charts
- Paginate through results (10 per page)

### Users

Admins manage accounts at `/users`:
- Deactivating a user or changing their role ends their current session; Admins cannot deactivate or demote themselves

### API (Scalar)

The full REST API is documented at `http://localhost:5000/scalar/v1` (OpenAPI document: `/openapi/v1.json`). Endpoints:

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/animals` | List all animals |
| POST | `/api/animals` | Create animal |
| GET | `/api/animals/{id}` | Get animal by ID |
| PUT | `/api/animals/{id}` | Update animal |
| DELETE | `/api/animals/{id}` | Delete animal |
| GET | `/api/reports` | Search reports (query: animalId, status, page, pageSize) |
| POST | `/api/reports` | Create report |
| GET | `/api/reports/{id}` | Get report by ID |
| PUT | `/api/reports/{id}` | Update report |
| DELETE | `/api/reports/{id}` | Delete report |
| POST | `/api/reports/{id}/approve` | Approve report |
| POST | `/api/reports/{id}/reject` | Reject report |
| GET | `/api/notes/report/{reportId}` | Get notes for a report |
| POST | `/api/notes` | Add observation note |

---

## Tests and CI/CD

Run the test levels locally (Docker must be running for everything except unit tests):

```bash
dotnet test Tests/WildTracker.Unit.Tests
dotnet test Tests/WildTracker.Integration.Tests --filter "FullyQualifiedName~WildTracker.Integration.Tests.Persistence"   # integration
dotnet test Tests/WildTracker.Integration.Tests --filter "FullyQualifiedName~WildTracker.Integration.Tests.API"           # API
cd Tests/WildTracker.UI.Tests && npm ci && npx playwright test                                                            # UI + E2E (needs docker compose up)
```

The GitHub Actions pipeline (`.github/workflows/ci.yml`) runs on every push and pull request:

| Stage | Job | Needs |
|-------|-----|-------|
| CI | Unit tests (also builds the solution) | — |
| CI | Integration tests | Unit tests |
| CI | API tests | Unit tests |
| CI | Frontend build | — |
| CI | E2E (Playwright, Chromium) | Unit tests, Frontend build |
| CD | Publish Docker images to GHCR (push to `main`/`master` only) | all of the above |
| — | Pipeline timing (job durations → summary + `timing.json` artifact) | always runs last |

`nightly.yml` runs the E2E tests on Chromium, Firefox and WebKit every night.

### Reports and logs

- **Logs**: every .NET test is logged on its own line with its result and duration; Playwright uses the `list` reporter.
  When the E2E job fails, the logs of every container are printed in collapsible groups and uploaded as `compose-logs-*`.
- **Run summary**: each test job adds a section with counts (passed, failed, flaky, skipped), the failed tests with
  their messages and the slowest tests (`.github/scripts/test_report.py`). Failed tests also appear as annotations.
- **Check runs**: all test results are published as checks (`dorny/test-reporter`), one per test level.
- **Regression report**: the last job combines the summaries of all levels with the duration of every job
  (`.github/scripts/regression_report.py`) and uploads `timing.json` and `regression-report.json`.
- **Artifacts**: raw results (`test-results-*` with `.trx`, `playwright-report-*` with the HTML report),
  and for failed E2E tests screenshots, videos and traces (`playwright-traces-*`).

### Code coverage

The .NET test projects reference `coverlet.collector`, so line and branch coverage can be collected per test level:

```bash
dotnet test Tests/WildTracker.Unit.Tests --collect:"XPlat Code Coverage" --results-directory TestResults/unit
dotnet test Tests/WildTracker.Integration.Tests --collect:"XPlat Code Coverage" --results-directory TestResults/integration
```

Each run writes a `coverage.cobertura.xml` file. Coverage is not collected in the CI pipeline on purpose:
instrumentation slows the tests down and would distort the measured regression time.
