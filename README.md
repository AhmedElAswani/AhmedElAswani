# MedTrack Backend

This repository contains the ASP.NET Core API and PostgreSQL persistence layer for the MedTrack Company and Representative Flutter apps. For first-time setup, safe local database preparation, account creation, and the complete three-project run order, see [MEDTRACK_HOW_TO_RUN.md](MEDTRACK_HOW_TO_RUN.md). The delivery checklist is in [the project delivery guide](docs/PROJECT_DELIVERY.md).

## Requirements and configuration

The API targets .NET 10, EF Core 10, and PostgreSQL. Install the .NET 10 SDK and EF Core CLI tools (`dotnet-ef` 10.x). PostgreSQL-compatible hosted databases are supported when their SSL requirements are configured correctly.

Provide these settings through a local secret manager or the hosting platform's secret configuration:

- `ConnectionStrings__DefaultConnection`
- `Jwt__SigningKey`
- `ASPNETCORE_ENVIRONMENT` (optional; use `Development` to expose Swagger UI and OpenAPI)

Never commit database credentials or JWT signing material. Do not pass secrets as command-line literals or put them in Flutter configuration.

## Database setup

Configure PostgreSQL through an approved local or hosted PostgreSQL service. If using the official PostgreSQL container image, its initialization variables are `POSTGRES_DB`, `POSTGRES_USER`, and `POSTGRES_PASSWORD`; supply values through a secret manager, not source files.

From the repository root, create the schema by applying the active EF Core migrations:

```powershell
dotnet ef database update --project MediTrack.Api.csproj --context ApplicationDbContext
```

After all migrations have been applied, initialize the first SystemAdmin interactively:

```powershell
dotnet run --project tools/MediTrack.AdminBootstrap -- create
```

The bootstrap utility refuses to create an administrator if users already exist, requires all active migrations to be applied, and refuses a database named `MediTrack`. It prompts for the email, full name, and password.

The files under `Migrations/SqlServerArchive/` preserve the historical SQL Server migrations and snapshot for reference. They are excluded from compilation and are not active EF Core migrations; PostgreSQL uses the separate active migration baseline in `Migrations/`.

## Run the API

After configuring the database connection and JWT signing key, start the API using the checked-in HTTP launch profile:

```powershell
dotnet run --project .\MediTrack.Api.csproj --launch-profile http
```

The profile listens at `http://localhost:5097` and sets the Development environment. OpenAPI is available at `http://localhost:5097/openapi/v1.json` and Swagger UI at `http://localhost:5097/swagger`. The Flutter app's API base URL must match the address and port used here. No stable demo accounts are seeded; use the interactive bootstrap utility and local account-provisioning flow described in the main guide.

## API overview

Authenticated routes use JWT bearer tokens. Role policies and server-side identity/company scoping are enforced by the API.

- Authentication: `POST /api/Auth/login`, `GET /api/me`
- System administration: `POST /api/system-admin/companies`
- Company representatives: `GET`, `POST`, `PUT`, deactivate under `/api/company-admin/representatives`; medicine assignments are nested under that route
- Company clients: `GET` and `POST /api/company-admin/clients`, `PUT` client/location, and `POST` deactivate
- Company medicines: `/api/company-admin/medicines`
- Company tasks: `/api/company-admin/tasks`
- Report review: `GET /api/company-admin/reports/pending`, `POST /api/company-admin/reports/{reportId}/approve`, `POST /api/company-admin/reports/{reportId}/request-revision`
- Representative tasks and visits: `/api/representative/tasks`, `/api/representative/visits`
- Representative report submission: `POST /api/representative/visits/{visitId}/reports`
- Representative insights: `GET /api/representative/reports`, `GET /api/representative/reports/{reportId}`, `GET /api/representative/performance`

Representative insights are scoped to the authenticated Representative and company. Performance date ranges use inclusive company-local calendar dates; the response counts completed and abandoned visits by terminal timestamp, submitted report versions, recorded evaluation scores, and completed/(completed + abandoned). Rates and averages are null when there is no denominator/data.

Company clients use the existing Customer entity and table. The list route returns active and inactive clients belonging only to the authenticated CompanyAdmin's company.

## Audit record retention

Users referenced by audit records cannot be physically deleted because audit-log foreign keys use `NO ACTION`. Deactivate those users instead so the audit history remains intact.

## CompanyAdmin Representative management

An active CompanyAdmin can add, update, and deactivate Representatives through:

- `POST /api/company-admin/representatives`
- `PUT /api/company-admin/representatives/{userId}`
- `POST /api/company-admin/representatives/{userId}/deactivate`

Adding a Representative requires an initial password in the request. Identity validates and hashes it; the API does not return it. V1 does not send invitations or password-reset messages. Updating a Representative does not change the login email, company, role, or active status. Deactivation is rejected while the Representative has an `InProgress` visit and preserves existing tasks and history.

CompanyAdmin can list, assign, and remove Representative Medicine assignments through:

- `GET /api/company-admin/representatives/{representativeId}/medicines`
- `POST /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`
- `DELETE /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`

New assignments require an active Representative and Medicine. Existing assignments remain visible after deactivation; removing one deletes only the assignment link and preserves TaskMedicine, Visit, and visit-history records.

## CompanyAdmin Client management

An active CompanyAdmin can add, update, change the location, and deactivate Clients through:

- `POST /api/company-admin/clients`
- `PUT /api/company-admin/clients/{clientId}`
- `PUT /api/company-admin/clients/{clientId}/location`
- `POST /api/company-admin/clients/{clientId}/deactivate`

Clients use the existing `Customer` entity and `Customers` table. Deactivation preserves Tasks, Visits, Reports, and history, but prevents new visits from starting for the Client. An already `InProgress` Visit can continue. Visit records retain the location snapshot captured when they started.

## CompanyAdmin Medicine management

An active CompanyAdmin can list, add, update, and deactivate Medicines through:

- `GET /api/company-admin/medicines`
- `POST /api/company-admin/medicines`
- `PUT /api/company-admin/medicines/{medicineId}`
- `POST /api/company-admin/medicines/{medicineId}/deactivate`

Medicine lists are scoped to the CompanyAdmin's company and include inactive records. Deactivation sets `IsActive` to false and preserves the Medicine record and its existing relationships.

## CompanyAdmin Task management

An active CompanyAdmin can list, view, create, update, and cancel company Tasks through:

- `GET /api/company-admin/tasks`
- `GET /api/company-admin/tasks/{taskId}`
- `POST /api/company-admin/tasks`
- `PUT /api/company-admin/tasks/{taskId}`
- `POST /api/company-admin/tasks/{taskId}/cancel`

Task create and update requests include `representativeId`, `clientId`, `scheduledDate` (`YYYY-MM-DD`), and `medicineIds`. The API derives the company and task creator from the authenticated CompanyAdmin. Scheduled dates may be in the past, present, or future; Representatives can start a Visit only on the task's scheduled date in the company's timezone.

Tasks use the existing `Scheduled` and `Cancelled` statuses. Responses also include Visit status and timestamps because completion and abandonment are recorded on the related Visit. Task context and medicines cannot be changed after a Visit exists. A task can be cancelled only before any Visit exists; cancellation requires a reason and preserves the Task and its medicines.

## Database integration tests

The database-backed test suite requires an available isolated PostgreSQL database with active migrations. The visit-start test fixture accepts only `meditrack_isolated_test` on loopback port `55433`. Configure `MEDITRACK_TEST_CONNECTION_STRING` through a secure local environment mechanism, then run:

```powershell
dotnet test .\tests\MediTrack.Api.Tests\MediTrack.Api.Tests.csproj
```

The visit-start fixture rejects non-loopback hosts, other ports, and databases with any other name. Never point tests at a development, production, or Supabase database. Do not store credentials in source files or commit them.

## Known limitations

- Database-backed integration tests and live end-to-end workflows require an available isolated PostgreSQL database and authorized test accounts.
- V1 does not send Representative invitations or password-reset messages.
- There is no dedicated notifications API.
