# Catalog of defects injected into WildTracker

The catalog is the basis of the experiment: every defect is injected into the code separately
(`python3 experiment/defects.py apply <ID>`), the full regression test suite is run without stopping at the first
failure, the failed tests are recorded and the code is restored (`defects.py revert`). The results form the
test x defect detection matrix. This file is generated from `defects.json` (`defects.py export`).

## Construction rules

- 80 defects in 8 categories; the categories correspond to application areas, not to test levels.
- Every defect is one small change in one place of the code (the `find` field occurs in the file exactly once), described in `defects.json`.
- The defects are modelled on typical mistakes made by programmers; the change class follows Zhao et al. (2017): data, computation, interface, logic/control. The category "Frontend-backend integration" corresponds to the integration defects described by Gregor et al. (2025).
- The catalog was prepared from the application code and the requirements matrix, **without running the tests and without stating the expected detection level**, so that the defects are not fitted to the existing test suite. The level at which a defect is detected is a result of the experiment.
- Every defect must keep the code compilable (checked by the `catalog` job of the experiment-detection.yml workflow); defects that do not compile would be detected trivially by the build itself.
- Severity: critical (security, data loss), major (a main function works incorrectly), minor (edge case, presentation).

## Summary

| Category | Count | critical | major | minor |
|---|---|---|---|---|
| Business logic | 10 | 0 | 5 | 5 |
| Data validation | 10 | 0 | 4 | 6 |
| Database access and data persistence | 10 | 0 | 5 | 5 |
| Authentication and authorization | 10 | 9 | 1 | 0 |
| Request and response handling | 10 | 0 | 3 | 7 |
| Frontend logic | 10 | 1 | 6 | 3 |
| User interface | 10 | 0 | 2 | 8 |
| Frontend-backend integration | 10 | 1 | 8 | 1 |
| **Total** | **80** | **11** | **34** | **35** |

Classes after Zhao et al.: logic-control 31, interface 22, data 19, computation 8.

Layers: frontend 22, application 16, api 14, infrastructure 10, integration 10, domain 8.

## Business logic

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-BL01 | Approval is possible also for rejected and closed reports (wrong transition rule) | `Domain/Entities/SightingReport.cs` | F12 | logic-control | major |
| D-BL02 | Approval sets the status Resolved instead of Verified | `Domain/Entities/SightingReport.cs` | F12 | data | major |
| D-BL03 | Rejection does not change the report status | `Domain/Entities/SightingReport.cs` | F12 | data | major |
| D-BL04 | Closing is possible for pending reports (verification skipped) | `Domain/Entities/SightingReport.cs` | F12 | logic-control | major |
| D-BL05 | The last-seen date of the animal moves back to older reports instead of only moving forward | `Application/Services/SightingReportService.cs` | F08 | computation | minor |
| D-BL06 | Editing a report does not update the last-seen date of the animal | `Application/Services/SightingReportService.cs` | F08, F10 | logic-control | minor |
| D-BL07 | The identifier uniqueness check skips trimming of spaces (a duplicate is caught only by the database index) | `Application/Services/AnimalService.cs` | F05 | data | minor |
| D-BL08 | The total number of reports in the statistics omits closed reports | `Application/Services/StatsService.cs` | F15 | computation | minor |
| D-BL09 | Monthly statistics truncate the window to 12 months instead of 36 | `Application/Services/StatsService.cs` | F15 | computation | minor |
| D-BL10 | Activating an account deactivates the user | `Application/Services/UserService.cs` | F17 | logic-control | major |

## Data validation

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-VAL01 | The domain accepts a latitude up to 180 degrees | `Domain/ValueObjects/Coordinates.cs` | F09, F10 | logic-control | minor |
| D-VAL02 | The domain rejects valid negative longitudes (western hemisphere) | `Domain/ValueObjects/Coordinates.cs` | F09, F10 | logic-control | major |
| D-VAL03 | Creating a report accepts an observation date in the future | `Application/Validators/SightingReportValidators.cs` | F09 | logic-control | minor |
| D-VAL04 | Editing a report accepts an observation date in the future | `Application/Validators/SightingReportValidators.cs` | F10 | logic-control | minor |
| D-VAL05 | Registration accepts a password shorter than 8 characters | `Application/Validators/AuthValidators.cs` | F01 | data | major |
| D-VAL06 | No validation of an empty animal identifier (the error comes only from the domain as a 500) | `Application/Validators/AnimalValidators.cs` | F05, N2 | logic-control | minor |
| D-VAL07 | The domain limits the region name to 10 characters instead of 100 | `Domain/ValueObjects/LocationDetails.cs` | F09, F10 | data | major |
| D-VAL08 | Required fields accept values consisting of spaces only | `Domain/Common/DomainGuard.cs` | F01, F05, F06, F14 | logic-control | minor |
| D-VAL09 | Changing a role accepts a non-existent role value | `Application/Validators/UserValidators.cs` | F17 | logic-control | major |
| D-VAL10 | The registration form does not check that the password and its repetition match | `frontend/src/pages/RegisterPage.jsx` | F01 | logic-control | minor |

## Database access and data persistence

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-DB01 | Animal search ignores the identifier | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | logic-control | minor |
| D-DB02 | Animal search results are in reverse alphabetical order | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | data | minor |
| D-DB03 | Animal paging skips the first page of results (off-by-one error) | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | computation | major |
| D-DB04 | The upper bound of the report date range is exclusive instead of inclusive | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11 | logic-control | minor |
| D-DB05 | The status filter always adds pending reports | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11, F16 | logic-control | major |
| D-DB06 | Reports are sorted from the oldest instead of from the newest | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11, F15 | data | major |
| D-DB07 | User lookup by e-mail is case-sensitive (login with capital letters does not work) | `Infrastructure/Persistence/Repositories/AppUserRepository.cs` | F01, F02 | data | major |
| D-DB08 | Notes are returned from the newest instead of in the order they were added | `Infrastructure/Persistence/Repositories/ObservationNoteRepository.cs` | F14 | data | minor |
| D-DB09 | Deleting a report with notes fails with a foreign key error instead of deleting the notes | `Infrastructure/Persistence/Configurations/SightingReportConfiguration.cs` | F13, F14, N3 | interface | major |
| D-DB10 | No unique index on the animal identifier | `Infrastructure/Persistence/Configurations/AnimalConfiguration.cs` | F05, N3 | data | minor |

## Authentication and authorization

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-AUTH01 | A ranger can delete reports | `Api/Controllers/SightingReportController.cs` | F13, N1 | interface | critical |
| D-AUTH02 | A ranger can delete animals | `Api/Controllers/AnimalController.cs` | F07, N1 | interface | critical |
| D-AUTH03 | A ranger can delete notes | `Api/Controllers/ObservationNoteController.cs` | F14, N1 | interface | critical |
| D-AUTH04 | A viewer can create reports | `Api/Controllers/SightingReportController.cs` | F09, N1 | interface | critical |
| D-AUTH05 | Every logged-in user can manage accounts and roles | `Api/Controllers/UsersController.cs` | F17, N1 | interface | critical |
| D-AUTH06 | A deactivated user can log in | `Application/Services/AuthService.cs` | F02, F17 | logic-control | critical |
| D-AUTH07 | The administrator account logs in with any password | `Application/Services/AuthService.cs` | F02 | logic-control | critical |
| D-AUTH08 | The API accepts expired JWT tokens | `Api/Program.cs` | F03 | logic-control | critical |
| D-AUTH09 | A newly registered account gets the Ranger role instead of Viewer | `Application/Services/AuthService.cs` | F01, N1 | data | critical |
| D-AUTH10 | The user management page is available in the interface to every logged-in user | `frontend/src/components/AdminRoute.jsx` | F17, N1 | logic-control | major |

## Request and response handling

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-API01 | A missing resource is returned as 400 instead of 404 | `Api/Middleware/ExceptionHandlingMiddleware.cs` | N2 | interface | major |
| D-API02 | A conflict (duplicate, disallowed status transition) is returned as 400 instead of 409 | `Api/Middleware/ExceptionHandlingMiddleware.cs` | N2, F05, F12 | interface | major |
| D-API03 | Validation errors are returned with code 422 instead of 400 | `Api/Program.cs` | N2 | interface | minor |
| D-API04 | Creating an animal returns 200 without the Location header instead of 201 | `Api/Controllers/AnimalController.cs` | F05, N2 | interface | minor |
| D-API05 | The HATEOAS link "resolve" is offered for pending reports instead of verified ones | `Api/Controllers/SightingReportController.cs` | F12, N2 | interface | minor |
| D-API06 | The link to the next page of reports skips one page | `Api/Controllers/ApiControllerBase.cs` | F11, N2 | computation | minor |
| D-API07 | The animal movement trail returns only one sighting by default | `Api/Controllers/AnimalController.cs` | F08 | data | major |
| D-API08 | The months parameter of the monthly statistics is ignored | `Api/Controllers/StatsController.cs` | F15 | interface | minor |
| D-API09 | The report paging metadata gives raw instead of normalised page values | `Application/Services/SightingReportService.cs` | F11, N2 | interface | minor |
| D-API10 | The report API response does not contain the forest district | `Application/Mappers/SightingReportMapper.cs` | F09, F11 | data | minor |

## Frontend logic

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-FE01 | The reports view treats a viewer as a user with write access | `frontend/src/pages/ReportsPage.jsx` | N1, F09, F10, F12 | logic-control | major |
| D-FE02 | The animals view treats a ranger as an administrator | `frontend/src/pages/AnimalsPage.jsx` | N1, F07 | logic-control | major |
| D-FE03 | The "to date" filter skips reports from the last day of the range | `frontend/src/pages/ReportsPage.jsx` | F11 | computation | minor |
| D-FE04 | Changing the status filter does not return to the first page of results | `frontend/src/pages/ReportsPage.jsx` | F11 | logic-control | minor |
| D-FE05 | The number of report pages is rounded down (the last partial page is unavailable) | `frontend/src/pages/ReportsPage.jsx` | F11 | computation | major |
| D-FE06 | The animal health status filter is ignored | `frontend/src/pages/AnimalsPage.jsx` | F04 | logic-control | major |
| D-FE07 | The status filter on the map is ignored | `frontend/src/pages/MapPage.jsx` | F16 | logic-control | major |
| D-FE08 | The dashboard shows the second instead of the first five latest sightings | `frontend/src/pages/DashboardPage.jsx` | F15 | computation | minor |
| D-FE09 | Logout does not remove the token from the browser storage | `frontend/src/context/AuthContext.jsx` | F02 | data | critical |
| D-FE10 | Saving an animal edit clears its description | `frontend/src/pages/AnimalsPage.jsx` | F06 | data | major |

## User interface

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-UI01 | Approve/Reject buttons are visible also for verified and rejected reports | `frontend/src/pages/ReportsPage.jsx` | F12 | logic-control | minor |
| D-UI02 | The Resolve button does not appear for verified reports | `frontend/src/pages/ReportsPage.jsx` | F12 | logic-control | major |
| D-UI03 | The note delete button is visible to a ranger | `frontend/src/pages/ReportsPage.jsx` | F14, N1 | logic-control | minor |
| D-UI04 | The note input is visible to a viewer | `frontend/src/pages/ReportsPage.jsx` | F14, N1 | logic-control | minor |
| D-UI05 | The report list shows the identifier instead of the animal name | `frontend/src/pages/ReportsPage.jsx` | F11 | data | minor |
| D-UI06 | The "Users" menu link is visible to all roles | `frontend/src/components/Layout.jsx` | F17, N1 | logic-control | minor |
| D-UI07 | The "Pending" card in the statistics shows the number of verified reports | `frontend/src/pages/StatsPage.jsx` | F15 | data | minor |
| D-UI08 | The animal delete button is visible to a ranger | `frontend/src/pages/AnimalsPage.jsx` | F07, N1 | logic-control | minor |
| D-UI09 | The account status in the users panel is displayed inverted | `frontend/src/pages/UsersPage.jsx` | F17 | logic-control | major |
| D-UI10 | The header shows the first name instead of the role of the logged-in user | `frontend/src/components/Layout.jsx` | F02 | data | minor |

## Frontend-backend integration

| ID | Description | File | Requirements | Class | Severity |
|---|---|---|---|---|---|
| D-INT01 | The frontend calls a non-existent approval endpoint | `frontend/src/api/reports.js` | F12 | interface | major |
| D-INT02 | Editing a note sends POST instead of PUT | `frontend/src/api/notes.js` | F14 | interface | major |
| D-INT03 | The movement trail is fetched from a wrong address | `frontend/src/api/animals.js` | F08 | interface | major |
| D-INT04 | The Authorization header without the Bearer scheme | `frontend/src/api/client.js` | F02, F03 | interface | critical |
| D-INT05 | The observation time is sent as local time without a time zone (shifted by the zone difference; depends on the time zone of the environment) | `frontend/src/pages/ReportsPage.jsx` | F09 | data | major |
| D-INT06 | Changing a role sends a field with a wrong name (the role is not changed as selected) | `frontend/src/pages/UsersPage.jsx` | F17 | interface | major |
| D-INT07 | Searching reports by animal sends a parameter the API does not know | `frontend/src/pages/ReportsPage.jsx` | F11 | interface | major |
| D-INT08 | The animal list sends the page size parameter under a wrong name (paging mismatch) | `frontend/src/pages/AnimalsPage.jsx` | F04 | interface | minor |
| D-INT09 | The frontend reads the statistics by species from a wrong field of the response | `frontend/src/api/stats.js` | F15 | interface | major |
| D-INT10 | An expired or invalid session (401) does not redirect to the login page | `frontend/src/api/client.js` | F03 | interface | major |
