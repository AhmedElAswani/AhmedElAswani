# MediTrack Database Documentation

This directory documents the database model evidenced by the current ASP.NET Core entities, EF Core configurations, PostgreSQL migrations, and model snapshot. It is intended as a companion to the application source and graduation-project report.

## Documents

| File | Contents |
|---|---|
| [ERD.md](./ERD.md) | Complete Mermaid entity relationship diagram and relationship overview. |
| [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md) | PostgreSQL tables, columns, data types, nullability, keys, constraints, indexes, triggers, and delete behavior. |
| [DATA_DICTIONARY.md](./DATA_DICTIONARY.md) | Business meaning of each persisted entity and its important fields. |
| [DATABASE_RELATIONSHIPS.md](./DATABASE_RELATIONSHIPS.md) | Relational and tenant-scope relationships with their business meaning and enforcement boundaries. |
| [ARCHITECTURE.md](./ARCHITECTURE.md) | Mermaid view of the external Flutter clients, backend layers, authentication, and PostgreSQL. |
| [WORKFLOWS.md](./WORKFLOWS.md) | Mermaid diagrams for task, visit, report, revision, and tenant-access workflows. |

## Viewing the diagrams

The diagrams use Mermaid fenced code blocks. GitHub renders Mermaid in Markdown. In Visual Studio Code, open the Markdown preview; if Mermaid rendering is unavailable in the installed VS Code version, use a Mermaid-compatible Markdown preview extension or view the files on GitHub.

The documentation contains seven diagrams: one ERD, one system architecture diagram, and five workflow diagrams.

## Scope and evidence

The active database provider is PostgreSQL through Npgsql. The active migration chain is the PostgreSQL baseline `20261126182617_InitialPostgreSql`, followed by `20261127064458_AddVisitTaskContextFreeze` and `20261127121858_EnforceOneVisitPerTask`. SQL Server migrations under `Migrations/SqlServerArchive/` are historical archive files and are not part of this active schema.

The schema description is source-based; it was not validated by connecting to a PostgreSQL database or applying migrations. `ApplicationDbContext` inherits `IdentityUserContext<ApplicationUser>`, so the active schema contains `AspNetUsers` and the Identity user claims, logins, and tokens tables. It does not configure Identity roles, role claims, or user-role join tables.

There are 17 persisted tables: 14 application entities (including `ApplicationUser`) and three Identity dependent tables. The four composite alternate keys used by tenant-scoped relationships are declared in entity configurations and the initial PostgreSQL migration; the model snapshot represents their principal-key use through relationship metadata rather than standalone alternate-key calls. Source-only limits are noted in [DATABASE_SCHEMA.md](./DATABASE_SCHEMA.md#source-alignment-notes).

The table count is based on migration-backed PostgreSQL tables, not DTOs or navigation properties. The three explicit application join entities—`RepresentativeMedicines`, `TaskMedicines`, and `VisitMedicines`—are included because each is persisted as a table.

## Why PostgreSQL

PostgreSQL is the database selected by the actual application configuration (`UseNpgsql`) and active migrations. The relational model supplies foreign keys, unique and check constraints, and transactional writes. The implementation also relies on PostgreSQL-specific partial unique indexes, `xmin` row-version concurrency, SQL row locks, and PL/pgSQL triggers to support concurrent visit/report workflows and preserve task context after a visit exists. This describes what the code uses; it does not assert an undocumented original design rationale.
