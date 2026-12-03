# MediTrack Entity Relationship Diagram

The diagram includes all 17 tables represented by the active PostgreSQL migration set: application tables, the customized ASP.NET Identity user table, and the three Identity user-support tables. It excludes the archived SQL Server migration history and excludes non-persisted DTOs.

```mermaid
erDiagram
    Companies {
        integer Id PK
        varchar Name
        varchar TimeZoneId
        boolean IsActive
        timestamptz CreatedAtUtc
        timestamptz UpdatedAtUtc
    }

    AspNetUsers {
        text Id PK
        integer CompanyId FK
        varchar Role
        varchar FullName
        boolean IsActive
        varchar Email
        varchar NormalizedEmail
        varchar UserName
        varchar NormalizedUserName
    }

    AspNetUserClaims {
        integer Id PK
        text UserId FK
        text ClaimType
        text ClaimValue
    }

    AspNetUserLogins {
        text LoginProvider PK
        text ProviderKey PK
        text UserId FK
        text ProviderDisplayName
    }

    AspNetUserTokens {
        text UserId PK, FK
        text LoginProvider PK
        text Name PK
        text Value
    }

    AuditLogs {
        bigint Id PK
        integer CompanyId FK
        text ActorUserId FK
        varchar Action
        varchar EntityType
        varchar EntityId
        varchar Details
        timestamptz OccurredAtUtc
    }

    Customers {
        integer Id PK
        integer CompanyId FK
        varchar Name
        varchar Address
        varchar Phone
        numeric Latitude
        numeric Longitude
        boolean IsActive
    }

    Medicines {
        integer Id PK
        integer CompanyId FK
        varchar Name
        varchar Strength
        varchar DosageForm
        varchar Description
        boolean IsActive
    }

    Representatives {
        text UserId PK, FK
        integer CompanyId FK
        varchar Role
        varchar EmployeeCode
        boolean IsActive
    }

    RepresentativeMedicines {
        integer Id PK
        integer CompanyId FK
        text RepresentativeId FK
        integer MedicineId FK
        timestamptz AssignedAtUtc
    }

    Tasks {
        integer Id PK
        integer CompanyId FK
        text RepresentativeId FK
        integer CustomerId FK
        date ScheduledDate
        varchar Status
        text CreatedByUserId FK
        timestamptz CancelledAtUtc
        text CancelledByUserId FK
        varchar CancelReason
    }

    TaskMedicines {
        integer TaskId PK, FK
        integer MedicineId PK, FK
        integer CompanyId FK
    }

    Visits {
        integer Id PK
        integer CompanyId FK
        integer TaskId FK
        text RepresentativeId FK
        integer CustomerId FK
        numeric CustomerLatitude
        numeric CustomerLongitude
        numeric CheckInLatitude
        numeric CheckInLongitude
        numeric CheckInAccuracyMeters
        varchar Status
        text AbandonedByUserId FK
    }

    VisitMedicines {
        integer VisitId PK, FK
        integer MedicineId PK, FK
        integer CompanyId FK
        varchar MedicineName
        varchar Strength
        varchar DosageForm
        varchar Description
    }

    VisitReports {
        integer Id PK
        integer CompanyId FK
        integer VisitId FK
        integer VersionNumber
        varchar Summary
        varchar Notes
        varchar NextStep
        text SubmittedByUserId FK
        varchar Status
        text ReviewedByUserId FK
        varchar ReviewComment
    }

    Evaluations {
        integer Id PK
        integer CompanyId FK
        integer VisitId FK
        text EvaluatorUserId FK
        smallint Score
        varchar Comment
        timestamptz CreatedAtUtc
    }

    IdempotencyKeys {
        bigint Id PK
        text UserId FK
        varchar Operation
        varchar IdempotencyKey
        integer ResultEntityId
        timestamptz CreatedAtUtc
        timestamptz ExpiresAtUtc
    }

    Companies o|--o{ AspNetUsers : tenant_membership
    Companies ||--o{ Customers : owns
    Companies ||--o{ Medicines : owns
    Companies ||--o{ Representatives : employs
    Companies ||--o{ RepresentativeMedicines : scopes
    Companies ||--o{ Tasks : scopes
    Companies ||--o{ Visits : scopes
    Companies o|--o{ AuditLogs : scopes

    AspNetUsers ||--o| Representatives : profile
    AspNetUsers ||--o{ AspNetUserClaims : has_claims
    AspNetUsers ||--o{ AspNetUserLogins : has_logins
    AspNetUsers ||--o{ AspNetUserTokens : has_tokens
    AspNetUsers ||--o{ AuditLogs : acts
    AspNetUsers ||--o{ IdempotencyKeys : owns_keys
    AspNetUsers ||--o{ Tasks : creates
    AspNetUsers o|--o{ Tasks : cancels
    AspNetUsers o|--o{ Visits : records_abandonment
    AspNetUsers ||--o{ VisitReports : submits
    AspNetUsers o|--o{ VisitReports : reviews
    AspNetUsers ||--o{ Evaluations : evaluates

    Representatives ||--o{ RepresentativeMedicines : assigned
    Medicines ||--o{ RepresentativeMedicines : assigned
    Representatives ||--o{ Tasks : receives
    Customers ||--o{ Tasks : scheduled_for
    Tasks ||--o{ TaskMedicines : includes
    Medicines ||--o{ TaskMedicines : assigned_to_task

    Tasks ||--o| Visits : has_visit
    Representatives ||--o{ Visits : conducts
    Customers ||--o{ Visits : visited
    Visits ||--o{ VisitMedicines : snapshots
    Medicines ||--o{ VisitMedicines : captured_as
    Visits ||--o{ VisitReports : has_versions
    Visits ||--o| Evaluations : receives
```

## Reading the diagram

- Every row of a dependent table has mandatory foreign keys unless the relevant column is nullable. Examples of optional references are `AspNetUsers.CompanyId` for a SystemAdmin, `Tasks.CancelledByUserId`, `Visits.AbandonedByUserId`, `VisitReports.ReviewedByUserId`, and `AuditLogs.CompanyId`.
- `TaskMedicines` and `VisitMedicines` are explicit many-to-many link tables. `VisitMedicines` also stores medicine values as they appeared at check-in.
- `RepresentativeMedicines` records the CompanyAdmin's available representative-to-medicine assignments. Its database foreign keys are scalar references; the API validates that the referenced records belong to the same company.
- `Tasks` and `Visits` have unique composite alternate keys `(CompanyId, Id)` used as principals for tenant-scoped composite foreign keys. A unique index on `Visits(CompanyId, TaskId)` limits a task to one visit.
- `VisitReports` link to a Visit, not directly to an Evaluation. An Evaluation is linked to a Visit and limited to one per company/visit. Approval code creates it; revision requests do not.
- `AuditLogs.EntityType` and `EntityId` are descriptive values, not foreign keys. `IdempotencyKeys.ResultEntityId` is also not a foreign key.
- The database has no Identity role tables. Application roles are stored as `AspNetUsers.Role`.

The four composite alternate keys are present in entity configurations and in the initial migration. The model snapshot expresses them through composite `HasPrincipalKey` relationship metadata rather than standalone alternate-key calls. Source-only limits are documented in [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md#source-alignment-notes).
