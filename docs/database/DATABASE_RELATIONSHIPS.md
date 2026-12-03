# MediTrack Database Relationships

This document explains the relational meaning of the active schema. The authoritative table/column/key inventory is in [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md); the complete diagram is in [ERD.md](./ERD.md).

## Company and user relationships

`AspNetUsers.CompanyId` references `Companies.Id`. It is nullable because a SystemAdmin has no tenant; `CK_AspNetUsers_Role_CompanyId` requires a company for CompanyAdmin and Representative roles. A separate `Representatives` row is a one-to-one profile keyed by `Representatives.UserId`, which references the Identity user. That profile also references a Company.

Company ownership is represented on customers, medicines, representatives, tasks and visits, and is also recorded on assignments, report/evaluation history and optionally audit rows. The CompanyAdmin controllers derive the tenant identifier from the authenticated user's database row. Representative controller queries also use the authenticated user's representative profile and company.

These are not global database filters: `ApplicationDbContext` has no `HasQueryFilter` configuration, and PostgreSQL RLS is not configured. Tenant scope is applied by controller queries and selected composite foreign keys.

## Representative and medicine assignments

`RepresentativeMedicines` is a link/assignment table between Representatives and Medicines. Its surrogate `Id` is the primary key, while a unique index on `(RepresentativeId, MedicineId)` prevents duplicate assignments. Its `CompanyId` is separately linked to Company. The Representative and Medicine FKs are scalar, not composite tenant keys; therefore the FK constraints alone do not ensure that both records belong to the same Company recorded on the assignment. The CompanyAdmin endpoints perform that tenant validation.

## Customer and task relationships

Each Task belongs to one Company, one Representative, and one Customer. The Task-to-Customer relationship is a composite FK `(CompanyId, CustomerId)` to `(CompanyId, Id)` on Customers, preventing a Task from referencing a customer in another tenant.

Task-to-Representative uses only `RepresentativeId` as its FK. It does not include `CompanyId`, so the database alone does not ensure the representative belongs to the task's company. Task management controllers select the Representative using both user ID and the authenticated CompanyId and verify active state.

Tasks also reference their creator and, optionally, the user who cancelled them. Foreign keys preserve these user references. Cancellation fields are checked together: a Scheduled Task has no cancellation metadata; a Cancelled Task has an actor, timestamp, and nonblank reason.

## Task and task medicines

`TaskMedicines` is the explicit many-to-many association between Tasks and Medicines. The `(TaskId, MedicineId)` composite primary key prevents duplicate pairs. Both FKs include `CompanyId`, linking to the alternate keys `(CompanyId, Id)` on Tasks and Medicines. Thus these join rows cannot connect a task and medicine from different companies.

The PostgreSQL `TR_TaskMedicines_FreezeContextAfterVisit` trigger locks the parent task row(s) and rejects insert, update, or delete when a Visit exists for an affected task. This protects the set of assigned medicines as historical visit context.

## Task and visit relationship

A Visit references its Task through `(CompanyId, TaskId)` to the Task alternate key. The final unique index on `(CompanyId, TaskId)` makes the relationship one Task to zero-or-one Visit. A Visit also carries its own CompanyId and references its Representative and Customer. The Customer relation is company-scoped with `(CompanyId, CustomerId)`; the Representative relation is scalar and relies on application validation for tenant matching.

`TR_Tasks_FreezeContextAfterVisit` prevents changes to a Task's `RepresentativeId`, `CustomerId`, or `ScheduledDate` after any Visit exists. The trigger does not prevent changes to unrelated task fields; broader update/cancellation eligibility is handled by application code.

## Visit and visit medicines

`VisitMedicines` is an explicit many-to-many association between Visits and Medicines and has composite primary key `(VisitId, MedicineId)`. Composite FKs `(CompanyId, VisitId)` and `(CompanyId, MedicineId)` connect it to tenant-matched Visit and Medicine records. The row also retains medicine name, strength, dosage form and description as a visit-time snapshot, rather than relying exclusively on the current catalog data.

## Visit reports and evaluations

One Visit may have multiple `VisitReports` rows for report history and revision versions. Each report references its Visit through `(CompanyId, VisitId)`, has a positive version number, and is unique within that Visit by `(CompanyId, VisitId, VersionNumber)`. Filtered unique indexes permit at most one `PendingReview` report and at most one `Approved` report per Visit at any given time. Resubmission creates a new report row, and submitted report content is not edited through the available API workflow. Review updates the existing row's status and review metadata, so the row is not fully immutable. The schema does not enforce version sequence or report-content immutability.

An Evaluation references a Visit with the same company-scoped composite key and references its evaluator user. Its unique `(CompanyId, VisitId)` index limits a Visit to one Evaluation. There is no FK from Evaluation to VisitReport; approval logic associates the evaluation with the Visit while reviewing its latest report.

Report submitter and optional reviewer are user FKs. They do not include CompanyId as part of the user reference; actor-to-tenant consistency is checked by the API workflow.

## Idempotency and audit relationships

Each IdempotencyKey belongs to one Identity user. The unique `(UserId, Operation, IdempotencyKey)` index defines its idempotency namespace. `ResultEntityId` is nullable and intentionally has no FK to Visit, VisitReport, or Task, because the column is generic and the operation determines how the result is loaded. The schema validates that expiry is later than creation; application code sets a seven-day lifetime for successful start/report submission and checks expiration during requests.

Each AuditLog references its actor user and may reference a Company. Its `EntityType` and `EntityId` form a searchable descriptive reference, not a relational FK. Therefore the database does not guarantee that the described entity exists or remains present. Current report review code writes the report review audit row in the same transaction as the report state change and (for approval) Evaluation.

## Referential actions and record retention

Application-domain foreign keys use `NO ACTION`; deleting a referenced Company, user, customer, medicine, representative, task, visit, or report-related principal is blocked while references remain. The API uses active flags for soft deactivation rather than deleting business history. The Identity support tables for user claims, logins, and tokens are the exception: their user FKs cascade on user deletion.

## Tenant enforcement boundaries

Composite tenant-scoped foreign keys explicitly enforce company matching for:

- Task → Customer.
- TaskMedicine → Task and Medicine.
- Visit → Task and Customer.
- VisitMedicine → Visit and Medicine.
- VisitReport → Visit.
- Evaluation → Visit.

The database does not encode company equality in scalar FKs for Task → Representative, Visit → Representative, RepresentativeMedicine → Representative/Medicine, or user actor references. Those workflows rely on API tenant checks. A CompanyId column on its own does not provide row-level security; PostgreSQL RLS and EF query filters are absent.
