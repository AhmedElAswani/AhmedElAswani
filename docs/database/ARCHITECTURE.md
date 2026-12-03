# MediTrack System Architecture

```mermaid
flowchart LR
    subgraph External["External client applications (not included in this repository)"]
        RepApp["Representative Flutter application"]
        AdminApp["CompanyAdmin Flutter application"]
        SysAdminTool["Optional SystemAdmin provisioning client"]
    end

    subgraph Backend["MediTrack ASP.NET Core Web API"]
        Https["HTTPS REST endpoints"]
        Auth["Authentication<br/>ASP.NET Core Identity + JWT bearer validation"]
        Policies["Authorization policies<br/>Representative / CompanyAdmin / SystemAdmin"]
        Controllers["API controllers<br/>workflow and tenant checks"]
        DbContext["ApplicationDbContext<br/>EF Core entity configurations"]
        Npgsql["Npgsql PostgreSQL provider"]
        Migrations["Active EF Core PostgreSQL migrations<br/>applied by operator/tooling"]
    end

    subgraph Database["PostgreSQL database"]
        Tables["Application and Identity tables"]
        Constraints["Foreign keys, alternate keys,<br/>unique/check constraints and indexes"]
        PgFeatures["Partial unique indexes, xmin concurrency,<br/>PL/pgSQL triggers and row locks"]
    end

    RepApp -->|"JSON API + JWT"| Https
    AdminApp -->|"JSON API + JWT"| Https
    SysAdminTool -->|"SystemAdmin API + JWT"| Https
    Https --> Auth
    Auth --> Policies
    Policies --> Controllers
    Controllers --> DbContext
    DbContext --> Npgsql
    Npgsql -->|"SQL / transactions"| Tables
    Tables --- Constraints
    Tables --- PgFeatures
    Migrations -.->|"schema evolution"| Tables
```

## Component responsibilities

- **Flutter applications:** The Representative and CompanyAdmin clients are external to this backend repository. They call the HTTP API and do not connect directly to PostgreSQL. The SystemAdmin endpoint can be used by a provisioning client; the repository also contains a separate bootstrap utility.
- **Authentication and authorization:** ASP.NET Core Identity manages application users and password hashes. The API issues and validates JWT bearer tokens and applies role policies. Controllers additionally reload the database user to validate active status and tenant context.
- **API controllers:** Controllers implement the business workflows, input validation, company scoping, state transitions, and transactions. The authenticated user's database row, not a client-supplied `CompanyId`, is the tenant source for CompanyAdmin operations.
- **Data access:** `ApplicationDbContext` inherits `IdentityUserContext<ApplicationUser>` and applies entity configurations from the API assembly. Npgsql maps these entities to PostgreSQL.
- **PostgreSQL:** Relational constraints enforce many key relationships and business invariants. Composite company-scoped foreign keys protect selected cross-tenant references. Other tenant checks, authorization rules, and status transitions remain in application code.
- **Migrations:** Migrations define the PostgreSQL schema and two database triggers. `Program.cs` does not automatically apply migrations at API startup; the README describes applying them through EF tooling.

PostgreSQL is used because the actual provider configuration and active migrations target it. The implementation uses PostgreSQL-specific facilities where needed; it does not configure PostgreSQL row-level security or EF global query filters.
