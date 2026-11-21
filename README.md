# MediTrack API

## Audit record retention

Users referenced by audit records cannot be physically deleted because audit-log foreign keys use `NO ACTION`. Deactivate those users instead so the audit history remains intact.
