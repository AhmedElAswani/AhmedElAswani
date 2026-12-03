# MediTrack API

## PostgreSQL setup

The API targets .NET 10 and uses EF Core 10 with the Npgsql PostgreSQL provider. Install the .NET 10 SDK and the EF Core CLI tools (`dotnet-ef` 10.x). A fresh PostgreSQL database is required; Supabase is supported.

Configure `ConnectionStrings:DefaultConnection` through a secret store or environment variable. Do not put database credentials in this repository or in Flutter applications. For local development, use .NET user secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=YOUR_HOST;Port=5432;Database=YOUR_DATABASE;Username=YOUR_USER;Password=YOUR_PASSWORD;SSL Mode=Require"
```

For deployment, set the `ConnectionStrings__DefaultConnection` environment variable through the hosting platform's secret configuration. Use the SSL settings required by your PostgreSQL host.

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

Visit-start integration tests require the active migrations on a disposable local PostgreSQL database named `meditrack_visit_test`. Set `MEDITRACK_TEST_CONNECTION_STRING` to a loopback connection string and run:

```powershell
$env:MEDITRACK_TEST_CONNECTION_STRING = "Host=127.0.0.1;Port=5432;Database=meditrack_visit_test;Username=postgres;Password=YOUR_TEST_PASSWORD"
dotnet test .\tests\MediTrack.Api.Tests\MediTrack.Api.Tests.csproj
```

The tests reject non-loopback hosts and databases with any other name. Never point them at a development, production, or Supabase database.
