# Database-Supported Workflows

These diagrams distinguish persisted statuses from conditions enforced by application code. They describe the current implementation rather than proposed states.

## 1. Task lifecycle

```mermaid
flowchart TD
    Create["CompanyAdmin creates task"] --> Scheduled["Task.Status = Scheduled"]
    Scheduled --> BeforeVisit{"Does a visit exist?"}
    BeforeVisit -->|"No"| Update["Task context and TaskMedicines may be updated"]
    Update --> Scheduled
    BeforeVisit -->|"No; cancellation requested"| Cancel{"Cancellation reason valid?"}
    Cancel -->|"Yes"| Cancelled["Task.Status = Cancelled<br/>actor, timestamp, reason stored"]
    Cancel -->|"No"| Scheduled
    BeforeVisit -->|"Yes"| Frozen["Task remains Scheduled;<br/>context and medicines are frozen"]
    Frozen --> VisitWorkflow["Related Visit proceeds independently"]
```

`Scheduled` and `Cancelled` are the only Task statuses permitted by the PostgreSQL check constraint. Visit completion or abandonment does not change `Tasks.Status`. The API refuses cancellation after any Visit exists, and a PostgreSQL trigger also prevents changing task representative, customer, or scheduled date after a Visit exists. A second trigger prevents inserting, updating, or deleting a TaskMedicine row after a Visit exists.

## 2. Representative visit lifecycle

```mermaid
stateDiagram-v2
    [*] --> EligibilityCheck
    EligibilityCheck --> InProgress: task is Scheduled / due today / active tenant records / valid GPS
    EligibilityCheck --> [*]: rejected by application validation
    InProgress --> Completed: first report submitted
    InProgress --> Abandoned: representative abandons with reason
    Completed --> [*]
    Abandoned --> [*]
```

`Visits.Status` is constrained to `InProgress`, `Completed`, or `Abandoned`. A check constraint couples each status to its completion/abandonment metadata. The API validates the scheduled local date, active company/representative/client, GPS accuracy, and distance. Unique indexes enforce at most one Visit per `(CompanyId, TaskId)` and at most one `InProgress` Visit per representative. A task cannot be started again after its one Visit is created, even if the Visit is no longer in progress.

## 3. Report submission and review

```mermaid
flowchart TD
    InProgress["Visit.Status = InProgress<br/>no report exists"] --> Submit["Representative submits report"]
    Submit --> V1["Visit.Status = Completed<br/>Report v1 = PendingReview"]
    V1 --> Review{"CompanyAdmin reviews latest report"}
    Review -->|"Approve; score 1-5"| Approved["Report = Approved<br/>Evaluation created<br/>AuditLog written"]
    Review -->|"Request revision; reason"| Revision["Report = RevisionRequested<br/>AuditLog written"]
    Approved --> Final["Approved report is final"]
    Revision --> Resubmit["Representative submits new version"]
    Resubmit --> NewPending["Version + 1 = PendingReview<br/>Visit remains Completed"]
    NewPending --> Review
```

Report review requires the latest report to be `PendingReview` and the Visit to be `Completed`. Approval, Evaluation creation, and the audit record are saved in one transaction. Revision requests save the report status and audit record together and do not create an Evaluation. PostgreSQL check constraints enforce allowed report statuses, positive version numbers, nonblank summaries, and review metadata requirements. Partial unique indexes limit each Visit to one pending report and one approved report at a time.

## 4. Report revision and resubmission

```mermaid
stateDiagram-v2
    [*] --> PendingReview: submit first version (v1)
    PendingReview --> Approved: CompanyAdmin approves / evaluation created
    PendingReview --> RevisionRequested: CompanyAdmin requests revision
    RevisionRequested --> NewPendingReview: Representative submits v(n+1) as a new report row
    NewPendingReview --> Approved: CompanyAdmin approves
    NewPendingReview --> RevisionRequested: CompanyAdmin requests another revision
    Approved --> [*]: final
```

Each resubmission adds a new `VisitReports` row with a higher `VersionNumber`; submitted report content is not edited through the available API workflow. CompanyAdmin review updates the existing report row's `Status`, `ReviewedByUserId`, `ReviewedAtUtc`, and `ReviewComment`, so the row itself is not fully immutable. `Approved` is terminal in application behavior. The schema's unique `(CompanyId, VisitId, VersionNumber)` index prevents duplicate version numbers; the API controls state eligibility, and no database trigger enforces report-content immutability.

## 5. Multi-tenant data access

```mermaid
flowchart TD
    Request["Client sends HTTPS request with bearer JWT"] --> Validate["JWT signature, issuer, audience, and lifetime validated"]
    Validate --> Role["Endpoint role policy checked"]
    Role --> User["Controller loads authenticated user from AspNetUsers"]
    User --> Tenant{"Endpoint / account type"}
    Tenant -->|"Representative"| RepTenant["Load Representative profile and its company;<br/>company must exist and be active"]
    Tenant -->|"CompanyAdmin"| AdminTenant["Use CompanyId from database user;<br/>company must exist and be active"]
    Tenant -->|"SystemAdmin"| Global["SystemAdmin operation;<br/>no CompanyId tenant scope"]
    RepTenant --> Query["Controller queries constrain company and/or ownership"]
    AdminTenant --> Query
    Global --> GlobalQuery["Global company provisioning operation"]
    Query --> EF["ApplicationDbContext / EF Core"]
    EF --> PG["PostgreSQL constraints and indexes"]
```

Tenant identity comes from the authenticated database user, not request payloads. Application controllers scope entity reads and writes to the authenticated company and, for Representative endpoints, the authenticated representative. Composite foreign keys enforce company matching for Task-to-Customer, TaskMedicine-to-Task/Medicine, Visit-to-Task/Customer, VisitMedicine-to-Visit/Medicine, and VisitReport/Evaluation-to-Visit.

This is not database row-level security: the schema has no PostgreSQL RLS policies and the context defines no global query filters. Several other foreign keys are scalar references (for example Task-to-Representative and RepresentativeMedicine-to-Representative/Medicine), so company matching for those operations is enforced by application queries and validation rather than by a composite database foreign key.
