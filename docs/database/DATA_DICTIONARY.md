# MediTrack Data Dictionary

This dictionary describes the business purpose of each persisted table in the active PostgreSQL schema. The three ASP.NET Identity support tables are included because they are part of the actual database, even though the application does not define separate domain model classes for them.

## Application and Identity user

### Company (`Companies`)

Represents a tenant organization using MediTrack. Its identity key is `Id`; `Name` and `TimeZoneId` provide a display name and the timezone used by company-local schedule calculations. `IsActive` controls application access to tenant workflows. Created/updated timestamps are application-maintained. Company names are not unique in the database.

### Application user (`AspNetUsers`)

Stores login credentials and account/profile information for SystemAdmin, CompanyAdmin, and Representative users. It extends ASP.NET Identity's user record with `FullName`, `CompanyId`, `Role`, activity state, and timestamps. Passwords are stored as Identity password hashes, not plaintext. `CompanyId` is absent for SystemAdmin and required for the two tenant-scoped roles by a database check constraint. `IsActive`, the database role, and company state are checked by application authorization/workflow code.

The database permits at most one SystemAdmin by a filtered unique index. Application roles are text values checked against the three supported role names. There are no persisted role-definition or user-role join tables.

### Identity user claims (`AspNetUserClaims`)

Stores optional claim type/value pairs associated with an Identity user. The Identity user ID is mandatory. Deleting a user cascades to these support rows.

### Identity user logins (`AspNetUserLogins`)

Stores external login provider/key pairs for a user, with an optional display name. The provider and provider key together form the primary key. User deletion cascades to these rows.

### Identity user tokens (`AspNetUserTokens`)

Stores optional token values by user, provider, and token name. Those three identifying fields form the primary key. User deletion cascades to token rows.

## Company setup and assignments

### Representative (`Representatives`)

Stores the tenant-specific representative profile keyed one-to-one by the associated Identity `UserId`. It records the `CompanyId`, a constrained profile `Role`, an optional company-local `EmployeeCode`, activity state, and timestamps. `ApplicationUser.IsActive` and `Representative.IsActive` are separate persisted flags; endpoint code maintains and checks them together.

### Medicine (`Medicines`)

Stores a company's medicine catalog: name, optional strength, dosage form and description, active state, and timestamps. `(CompanyId, Id)` is a unique alternate key used to scope TaskMedicine and VisitMedicine references. Medicine names are not required to be unique.

### Representative medicine assignment (`RepresentativeMedicines`)

Represents a CompanyAdmin assignment between a representative and a medicine, with the company identifier and assignment timestamp. The scalar foreign keys identify the Company, Representative and Medicine independently; the API verifies tenant consistency when creating and reading assignments. The representative/medicine pair is unique, so the same pair cannot be assigned twice.

## Scheduling and field activity

### Customer (`Customers`)

Represents a client location within a company. Name, optional address and phone, latitude/longitude, active state and timestamps support task scheduling and visit validation. The coordinate columns have numeric precision but no PostgreSQL range check. Tasks and Visits reference customers through company-scoped composite keys.

### Task (`Tasks`)

Represents a scheduled assignment of a representative to a customer on a `ScheduledDate`. It stores tenant, representative, customer, creating user, status and timestamps. Cancellation is represented by status `Cancelled` plus actor, time and nonblank reason; a check constraint requires those values to agree. The only persisted Task statuses are `Scheduled` and `Cancelled`. The `Version` model property maps to PostgreSQL `xmin` for optimistic concurrency.

The task's representative, customer, schedule date and assigned medicine rows are frozen by database triggers after a Visit exists. The API also prevents cancellation or update after a Visit exists. A Visit does not change `Tasks.Status`.

### Task medicine (`TaskMedicines`)

Associates a Task with each assigned Medicine. Its composite primary key `(TaskId, MedicineId)` prevents duplicate medicines on a task. Composite foreign keys that include `CompanyId` require the Task and Medicine to be in the same company. The trigger prevents inserts, updates and deletes after a Visit exists.

### Visit (`Visits`)

Represents a field visit for a Task, performed by a Representative for a Customer. It records start time, check-in GPS coordinate and accuracy, a snapshot of the customer's coordinates, status, and optional completion/abandonment metadata. Its allowed statuses are `InProgress`, `Completed`, and `Abandoned`; a check constraint validates related state fields. A unique company/task index allows at most one Visit per Task, and a partial unique representative index allows at most one `InProgress` Visit per representative. `Version` maps to PostgreSQL `xmin`.

### Visit medicine (`VisitMedicines`)

Captures the medicines associated with the Task at visit start. Along with MedicineId it stores medicine name, strength, dosage form and description values as they existed at that point. This preserves a visit-time representation when the medicine catalog is later edited. Composite company-scoped foreign keys link the row to both Visit and Medicine.

## Reporting, evaluation, and operational records

### Visit report (`VisitReports`)

Stores each submitted report version for a Visit. `VersionNumber` is positive and unique within a company/visit. The report holds summary, optional notes/next step, submitter/time, status and optional review metadata. Statuses are `PendingReview`, `Approved`, and `RevisionRequested`. Check constraints enforce allowed status, nonblank summary, positive version number, and basic consistency of review fields. Resubmission creates a new row, and submitted report content is not edited through the available API workflow. Review updates the existing row's `Status`, `ReviewedByUserId`, `ReviewedAtUtc`, and `ReviewComment`, so the row itself is not fully immutable. These application behaviors are not enforced by a database trigger. `Version` maps to PostgreSQL `xmin`.

### Evaluation (`Evaluations`)

Stores the score and optional comment given by an evaluator for a Visit, with an evaluation timestamp. A check constraint restricts the score to 1–5, and a unique company/visit index allows at most one Evaluation per Visit. Current report-review code creates it when a report is approved; it is linked to the Visit, not directly to a VisitReport.

### Idempotency key (`IdempotencyKeys`)

Stores an idempotency key for a user and operation, an optional generic result entity ID, and creation/expiration timestamps. The database enforces a unique `(UserId, Operation, IdempotencyKey)` tuple, an allowed operation set, and expiration after creation. Application code assigns a seven-day lifetime for successful visit-start and report-submit operations. `ResultEntityId` has no foreign key because it can identify results of different operations.

### Audit log (`AuditLogs`)

Records an actor, optional company, action label, descriptive entity type/ID, optional details, and occurrence time. `EntityType` and `EntityId` intentionally do not form a foreign key to all business entities. The currently inspected report-review controller writes audit rows on approval and revision request. The schema itself does not restrict action names or guarantee that every business mutation has an audit row.

## Database-level versus application-level behavior

The schema enforces the declared keys, relationships, selected status/state rules, and PostgreSQL triggers described in [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md). Other rules—such as role authorization, active-company checks, GPS range/distance validation, schedule-date eligibility, and some same-company relationship checks—are implemented by API controller logic. There are no EF global query filters or PostgreSQL row-level security policies in the inspected source.
