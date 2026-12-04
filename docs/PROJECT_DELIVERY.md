# MedTrack Project Delivery Guide

MedTrack is a three-repository application for managing pharmaceutical field work. The Flutter apps communicate with an ASP.NET Core API; the API authenticates users, enforces company and role boundaries, and persists records in PostgreSQL.

## Components

| Component | Repository | Responsibility |
|---|---|---|
| Backend | `MediTrack` | .NET 10 Web API, JWT authentication, authorization, business rules, PostgreSQL persistence, EF Core migrations |
| Company App | `medtrack_company_app` | Company Admin dashboard, team and client management, task assignment, report review |
| Representative App | `medtrack_representative_app` | Assigned tasks, visits, report submission, report history, performance |

The app setup and verification instructions are in the `README.md` at the root of each Flutter app repository.

## Architecture and security boundaries

1. A user signs in through `POST /api/Auth/login`; the API returns a short-lived JWT.
2. The apps send the JWT as a bearer token. `GET /api/me` returns the authenticated account.
3. Role policies distinguish SystemAdmin, CompanyAdmin, and Representative APIs.
4. The Backend derives user/company scope from server-side identity and persisted records. Client-provided IDs do not replace authorization checks.
5. EF Core persists application data in PostgreSQL. Company and Representative report queries remain scoped to the authenticated account.

The Company Admin app uses company routes under `/api/company-admin/`. Client and Representative listing includes inactive records for management filters while enforcing company scope. The Representative app uses `/api/representative/` tasks, visits, and insights routes. Report submission is performed through the Representative visit workflow; Company Admin review uses pending, approve, and request-revision routes.

Representative insights are:

- `GET /api/representative/reports` — paginated submitted-report history, with supported filters.
- `GET /api/representative/reports/{reportId}` — an owned report's details.
- `GET /api/representative/performance` — persisted metrics over inclusive company-local calendar dates.

Performance metrics count completed and abandoned visits by terminal timestamp, submitted report versions, and recorded evaluation scores. The completed-visit rate is completed visits divided by completed plus abandoned visits; the average and rate are null when there is insufficient data.

## Required tools

- .NET 10 SDK and EF Core CLI 10.x
- PostgreSQL compatible with the active Npgsql/EF Core migrations
- Flutter SDK and Dart `^3.14.0`
- Windows desktop tooling if running the apps as Windows desktop applications

## Configuration names

Provide values only through an approved local/deployment secret manager. Do not commit credentials or paste them into documentation.

Backend:

- `ConnectionStrings__DefaultConnection`
- `Jwt__SigningKey`
- `ASPNETCORE_ENVIRONMENT` (optional; `Development` enables Swagger UI and OpenAPI)

PostgreSQL container initialization, if using the official image:

- `POSTGRES_DB`
- `POSTGRES_USER`
- `POSTGRES_PASSWORD`

Backend database integration tests:

- `MEDITRACK_TEST_CONNECTION_STRING`

Flutter apps:

- `MEDTRACK_API_BASE_URL`

Company App can also persist its API address in SharedPreferences under `medtrack_api_base_url`. Both apps must point at the same running Backend listener.

## Startup order

1. Start an approved PostgreSQL instance and securely configure the Backend database connection and JWT key.
2. From the Backend repository root, apply the active schema migrations:

   ```powershell
   dotnet ef database update --project MediTrack.Api.csproj --context ApplicationDbContext
   ```

3. For a new empty database, create the first SystemAdmin using the interactive bootstrap tool. It intentionally refuses databases with existing users.
4. Start the Backend on a chosen local address, for example:

   ```powershell
   dotnet run --project .\MediTrack.Api.csproj --urls http://127.0.0.1:5098
   ```

   In Development, verify `/openapi/v1.json` or `/swagger`.

5. In each Flutter repository, fetch packages and launch with the same Backend URL:

   ```powershell
   flutter pub get
   flutter run -d windows --dart-define=MEDTRACK_API_BASE_URL=http://127.0.0.1:5098
   ```

6. Sign in with authorized, non-production SystemAdmin/CompanyAdmin/Representative accounts created through the approved setup flow.

## Verification commands

Backend:

```powershell
dotnet build .\MediTrack.Api.csproj
dotnet test .\tests\MediTrack.Api.Tests\MediTrack.Api.Tests.csproj
```

The Backend test project contains database-backed tests. Configure `MEDITRACK_TEST_CONNECTION_STRING` to the approved isolated PostgreSQL database before running the full suite. Visit-start integration tests additionally require loopback port `55433` and database name `meditrack_isolated_test`.

Run these commands from each Flutter repository:

```powershell
flutter test
dart format --output=none --set-exit-if-changed lib test
flutter analyze --no-fatal-infos
```

## Known limitations and verification status

- For a manual end-to-end demonstration, use an approved isolated database and non-production accounts: sign in as SystemAdmin and provision a company/admin; sign in to the Company App to add a Representative, client, medicine, and task; sign in as that Representative to retrieve the assigned task, start/complete a visit, and submit a report; review the pending report as CompanyAdmin, then verify the approved/revision state and Representative history/performance. Repeat with a second company/account and confirm cross-tenant report/task IDs are not disclosed. Sign out and confirm private app state is cleared.
- The isolated test database is currently stopped. Do not use the old test or development databases as a substitute.
- The last completed Backend full test run reported 119 passed and 2 failed. The two failures were traced to an invalid test fixture state (CompanyAdmin without a company) and missing minimum company-name validation; fixes are now present but require database-backed verification.
- Current Flutter suites pass: Company App 36 tests and Representative App 35 tests. Flutter tests use test adapters and are not live API or database verification.
- Authenticated end-to-end workflows have not been completed against a running Backend with approved test accounts.
- The Company App performance dashboard uses local demo data; no Company Admin performance API is implemented. Representative performance is API-backed.
- There is no dedicated notifications API. V1 does not send Representative invitations or password-reset messages.
- Client records use the existing Customer model and are listed through the company-scoped client endpoint.
- Preserve unrelated working-tree files and generated Flutter registrant changes; review and stage only intended submission files.
