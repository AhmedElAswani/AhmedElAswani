# MediTrack Flutter API Handoff Documentation

### Idempotency-Key
- Required on `POST /api/representative/visits/{visitId}/reports` and `POST /api/representative/tasks/{taskId}/visits/start`
- Header name: `Idempotency-Key`
- Value: UUID string (max 100 characters)
- Behavior:
  - First request with new key: processes normally, returns 201 Created
  - Same key + same data: returns prior result (idempotent replay)
  - Same key + different data: returns 409 `IDEMPOTENCY_KEY_REUSED`
- Flutter must generate a unique UUID per request and store it to avoid re-use

### Date/Time Formats
- **API date format**: `yyyy-MM-dd` (e.g., "2024-01-15")
- **ScheduledDate**: Query parameter on `GET /api/representative/tasks`, sent as string in this format
- **Server-side timezone**: If date parameter is omitted from `GetTasks`, the server uses the company's `TimeZoneId` + current UTC to determine the local date
- **Decimal precision**: Coordinates rounded to 6 decimal places (`decimal.Round(value, 6)`)
- **Dates in responses**: ISO-like format from .NET `DateTime`/`DateOnly`, e.g., "2024-01-15T10:30:00Z"

### Decimal and Numeric Formats
- **Currency/values**: Standard decimal representation
- **GPS coordinates**: `decimal` type, 6 decimal places of precision
- **AccuracyMeters**: `decimal`, must be > 0 and ≤ 100 for visit start
- **Scores**: `byte` (1-5) for evaluations
- **IDs**: `int` for most entity IDs; `string` for UserId/RepresentativeId

### JSON Serialization
- **CamelCase**: Property names in JSON are camelCase (e.g., `accessToken`, `companyName`)
- **Null handling**: Nullable fields sent as `null` or omitted; Flutter should handle both
- **Response envelopes**: Most success responses return directly (not wrapped); error responses wrapped in `{ code: string, message: string }` format as `ApiErrorResponse`
### A. Authentication

#### Login
- **Method**: `POST`
- **Route**: `/api/auth/login`
- **Role**: Public (no auth required)
- **Headers**: `Content-Type: application/json`
- **Query parameters**: None
- **Request JSON**:
  ```json
  {
    "email": "admin@testcompany.com",
    "password": "ValidPassword123"
  }
  ```
- **Successful response (200)**:
  ```json
  {
    "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
    "tokenType": "Bearer",
    "expiresIn": 900
  }
  ```
- **Error responses**:
- 401: `{"message":"Invalid email or password."}` (anonymous object, not ApiErrorResponse; no `code` field)
  - 401 if user.IsActive = false
  - 401 if user.EmailConfirmed = false
  - 401 if user is locked out
  - 401: `{"code":"INVALID_CREDENTIALS","message":"Invalid email or password."}` (anonymous object, not ApiErrorResponse)
  - 401 if user.IsActive = false
  - 401 if user.EmailConfirmed = false
  - 401 if user is locked out

#### Get Profile
- **Method**: `GET`
- **Route**: `/api/me`
- **Role**: Authenticated (JWT required)
- **Headers**: `Authorization: Bearer <accessToken>`
- **Query parameters**: None
- **Successful response (200)**:
  ```json
  {
    "id": "user-id-string",
    "email": "admin@testcompany.com",
    "fullName": "System Admin",
    "role": "CompanyAdmin",
    "companyId": 1,
    "isActive": true
  }
  ```
- **Error responses**:
  - 401: Unauthenticated
  - 404: `{"code":"CURRENT_USER_NOT_FOUND","message":"The authenticated user could not be found."}` (if user removed from DB)
### B. Task List

#### Get Tasks
- **Method**: `GET`
### C. Task Details

#### Get Task
- **Method**: `GET`
### D. Start Visit

#### Start Visit
- **Method**: `POST`
### E. Active Visit

#### Get Active Visit
- **Method**: `GET`
### F. Submit Visit Report

#### Submit Visit Report
- **Method**: `POST`
### G. Abandon Visit
## 3. CompanyAdmin API Contracts

### B. Client Management

### C. Medicine Management

#### List Medicines
- **Method**: `GET`
- **Route**: `/api/company-admin/medicines`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Query parameters**: None
- **Successful response (200)**:
  ```json
  [
    {
      "id": 101,
      "name": "Paracetamol",
      "strength": "500mg",
      "dosageForm": "Tablet",
      "description": "Pain relief tablet",
      "isActive": true,
      "createdAtUtc": "2024-01-15T10:30:00Z",
      "updatedAtUtc": "2024-01-15T10:30:00Z"
    }
  ]
  ```
- **Error responses**: 401, 403 (standard CompanyAdmin error patterns)

#### Add Medicine
- **Method**: `POST`
- **Route**: `/api/company-admin/medicines`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Request JSON** (`AddMedicineRequest`):
  ```json
  {
    "name": "Paracetamol",
    "strength": "500mg",
    "dosageForm": "Tablet",
    "description": "Pain relief tablet"
  }
  ```
  *All fields optional except Name (must be non-empty).*
- **Successful response (201)**:
  ```json
  {
    "id": 101,
    "name": "Paracetamol",
    "strength": "500mg",
    "dosageForm": "Tablet",
    "description": "Pain relief tablet",
    "isActive": true,
    "createdAtUtc": "2024-01-15T10:30:00Z",
    "updatedAtUtc": "2024-01-15T10:30:00Z"
  }
  ```
- **Error responses**:
  - 400:
    - `{"code":"INVALID_MEDICINE_NAME","message":"A non-empty Medicine name of at most 200 characters is required."}`
    - `{"code":"INVALID_MEDICINE_STRENGTH","message":"Medicine strength must be at most 100 characters."}` (strength > 100)
    - `{"code":"INVALID_MEDICINE_DOSAGE_FORM","message":"Medicine dosage form must be at most 50 characters."}` (dosageForm > 50)
    - `{"code":"INVALID_MEDICINE_DESCRIPTION","message":"Medicine description must be at most 1000 characters."}` (description > 1000)
  - 401/403: Same patterns
  - 500: Operation failed

**Business rules**:
1. Name required, max 200 chars; others optional but validated if sent
2. Strength max 100 chars; DosageForm max 50 chars; Description max 1000 chars
3. Medicine CompanyId = admin.CompanyId (never sent by Flutter)
4. After add: `IsActive = true`

#### Update Medicine
- **Method**: `PUT`
- **Route**: `/api/company-admin/medicines/{medicineId}`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**: `medicineId` (positive integer)
- **Request JSON**: Same as Add (name, strength, dosageForm, description — optional)
- **Successful response (200)**: Returns `CompanyAdminMedicineResponse`
- **Error responses**: Same validation as Add, plus 404 if not found.

#### Deactivate Medicine
- **Method**: `POST`
- **Route**: `/api/company-admin/medicines/{medicineId}/deactivate`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**: `medicineId` (positive integer)
- **Successful response (204)**: No content
- **Error responses**:
  - 400: `{"code":"INVALID_MEDICINE_ID","message":"Medicine ID must be a positive integer."}`
  - 401/403: Same
  - 404: `{"code":"MEDICINE_NOT_FOUND","message":"Medicine was not found."}`
#### Add Client
- **Method**: `POST`
- **Route**: `/api/company-admin/clients`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Request JSON** (`AddClientRequest`):
  ```json
  {
    "name": "Test Clinic",
    "address": "123 Main Street, Suite 5",
    "phone": "555-1234",
    "latitude": 30.123456,
    "longitude": 31.123457
  }
  ```
- **Successful response (201)**:
  ```json
  {
    "id": 1,
    "name": "Test Clinic",
    "address": "123 Main Street, Suite 5",
    "phone": "555-1234",
    "latitude": 30.123456,
    "longitude": 31.123457,
    "isActive": true,
    "createdAtUtc": "2024-01-15T10:30:00Z",
    "updatedAtUtc": "2024-01-15T10:30:00Z"
  }
  ```
- **Error responses**:
  - 400:
    - `{"code":"INVALID_CLIENT_NAME","message":"A non-empty Client name of at most 200 characters is required."}` (name missing or > 200)
    - `{"code":"INVALID_CLIENT_ADDRESS","message":"Client address must be at most 300 characters."}` (address > 300 chars)
    - `{"code":"INVALID_CLIENT_PHONE","message":"Client phone must be at most 30 characters."}` (phone > 30 chars)
    - `{"code":"INVALID_CLIENT_LOCATION","message":"Latitude and longitude are both required."}` (missing lat/lng)
    - `{"code":"INVALID_CLIENT_LOCATION","message":"Latitude or longitude is outside its valid range."}` (lat outside [-90,90] or lng outside [-180,180])
  - 401: Unauthenticated
  - 403: `{"code":"FORBIDDEN","message":"A CompanyAdmin account is required."}` (wrong role) or `{"code":"COMPANY_ADMIN_COMPANY_REQUIRED","message":"The CompanyAdmin must belong to a company."}` (user.CompanyId null) or `{"code":"INACTIVE_COMPANY","message":"The CompanyAdmin company is not active."}`

**Business rules**:
1. Name required, max 200 chars
2. Address max 300 chars (optional — if sent, validated)
3. Phone max 30 chars (optional)
4. Latitude/longitude both required; must be valid coordinates
5. Client CompanyId = admin.CompanyId (never sent by Flutter)
6. Latitude rounded to 6 decimal places; Longitude rounded to 6 decimal places

#### Update Client
- **Method**: `PUT`
- **Route**: `/api/company-admin/clients/{clientId}`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**: `clientId` (positive integer)
- **Request JSON** (`UpdateClientRequest`): Same fields as Add (name, address, phone — all optional/trimmed)
- **Successful response (200)**: Returns `CompanyAdminClientResponse` (same structure as 201 response)
- **Error responses**: Same as Add plus 404 if client not found or not belonging to admin's company.

#### Update Client Location
- **Method**: `PUT`
- **Route**: `/api/company-admin/clients/{clientId}/location`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**: `clientId` (positive integer)
- **Request JSON** (`UpdateClientLocationRequest`):
  ```json
  {
    "latitude": 30.123457,
    "longitude": 31.123458
  }
  ```
- **Successful response (200)**: Returns `CompanyAdminClientResponse`
- **Error responses**:
  - 400: `{"code":"INVALID_CLIENT_LOCATION","message":"Latitude and longitude are both required."}` or `"Latitude or longitude is outside its valid range."`
  - 401/403: Same as Add
  - 404: `{"code":"CLIENT_NOT_FOUND","message":"Client was not found."}`

#### Deactivate Client
- **Method**: `POST`
- **Route**: `/api/company-admin/clients/{clientId}/deactivate`
- **Role**: CompanyAdmin
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**: `clientId` (positive integer)
- **Successful response (204)**: No content
- **Error responses**:
  - 400: `{"code":"INVALID_CLIENT_ID","message":"Client ID must be a positive integer."}` (clientId ≤ 0)
  - 401/403: Same as Add
  - 404: `{"code":"CLIENT_NOT_FOUND","message":"Client was not found."}`
### A. Authentication & Profile

**Identical to Representative** — use `POST /api/auth/login` and `GET /api/me`.

- **Login**: `POST /api/auth/login` — same as Representative
- **Get Profile**: `GET /api/me` — returns `CurrentUserResponse` with `Id`, `Email`, `FullName`, `Role`, `CompanyId`, `IsActive`

#### Abandon Visit
- **Method**: `POST`
- **Route**: `~/api/representative/visits/{visitId}/abandon`
- **Role**: Representative
- **Headers**:
  - `Authorization: Bearer <accessToken>`
  - (No Idempotency-Key required for abandon)
- **Route parameters**:
  - `visitId` (positive integer, required)
- **Request JSON** (`AbandonVisitRequest`):
  ```json
  {
    "reason": "Patient appointment cancelled, rescheduling needed"
  }
  ```
- **Successful response (200)**:
  ```json
  {
    "visitId": 42,
    "status": "Abandoned",
    "abandonedAtUtc": "2024-01-15T10:40:00Z",
    "reason": "Patient appointment cancelled, rescheduling needed"
  }
  ```
- **Error responses**:
  - 400:
    - `{\"code\":\"INVALID_VISIT_ID\",\"message\":\"Visit ID must be a positive integer.\"}` (visitId ≤ 0)
    - `{\"code\":\"INVALID_ABANDON_REASON\",\"message\":\"A non-empty abandonment reason of at most 500 characters is required.\"}` (reason empty, only whitespace, or > 500 chars)
  - 401: Unauthenticated
  - 403: `{\"code\":\"INACTIVE_REPRESENTATIVE\",\"message\":\"The representative account is inactive.\"}`
  - 404: `{\"code\":\"VISIT_NOT_FOUND\",\"message\":\"Visit was not found.\"}` (visit not belonging to user's company)
  - 409: `{\"code\":\"VISIT_NOT_IN_PROGRESS\",\"message\":\"Only an InProgress visit can be abandoned.\"}` (visit.Status ≠ "InProgress")
  - 417: `{\"code\":\"VISIT_STATE_CONFLICT\",\"message\":\"Visit state changed before it could be abandoned.\"}`

**Business rules**:
1. Reason must be non-empty, ≤ 500 chars; else 400
2. Only InProgress visits can be abandoned; else 409
3. After abandoning: visit.Status = "Abandoned"; visit.AbandonedAtUtc = now; visit.AbandonReason = reason
4. Abandoned visits **cannot** receive reports (409 error if attempted)
5. Concurrency: if state changed before save, returns 417 `VISIT_STATE_CONFLICT`
- **Route**: `~/api/representative/visits/{visitId}/reports`
- **Role**: Representative
- **Headers**:
  - `Authorization: Bearer <accessToken>`
  - `Idempotency-Key: <UUID>` (required, max 100 chars)
- **Route parameters**:
  - `visitId` (positive integer, required)
- **Request JSON** (`SubmitVisitReportRequest`):
  ```json
  {
    "summary": "Patient reported headache, took paracetamol, feeling better",
    "notes": "Patient also mentioned mild dizziness, advised rest",
    "nextStep": "Follow up in 2 days"
  }
  ```
  *All fields optional in terms of sending, but summary must be non-empty non-whitespace.*
- **Successful response (201)**:
  ```json
  {
    "id": 10,
    "visitId": 42,
    "versionNumber": 1,
    "status": "PendingReview",
    "summary": "Patient reported headache, took paracetamol, feeling better",
    "notes": "Patient also mentioned mild dizziness, advised rest",
    "nextStep": "Follow up in 2 days",
    "submittedAtUtc": "2024-01-15T10:35:00Z"
  }
  ```
- **Error responses**:
  - 400:
    - `{\"code\":\"INVALID_VISIT_ID\",\"message\":\"Visit ID must be a positive integer.\"}` (visitId ≤ 0)
    - `{\"code\":\"INVALID_IDEMPOTENCY_KEY\",\"message\":\"A non-empty Idempotency-Key of at most 100 characters is required.\"}`
    - `{\"code\":\"INVALID_REPORT_SUMMARY\",\"message\":\"A non-empty summary of at most 2000 characters is required.\"}`
    - `{\"code\":\"INVALID_REPORT_NOTES\",\"message\":\"Notes must be at most 4000 characters.\"}`
    - `{\"code\":\"INVALID_REPORT_NEXT_STEP\",\"message\":\"NextStep must be at most 1000 characters.\"}`
  - 401: Unauthenticated
  - 403: `{\"code\":\"INACTIVE_REPRESENTATIVE\",\"message\":\"The representative account is inactive.\"}`
  - 404: `{\"code\":\"VISIT_NOT_FOUND\",\"message\":\"Visit was not found.\"}` (visit not belonging to user's company)
  - 409:
    - `{\"code\":\"REPORT_APPROVED_FINAL\",\"message\":\"An approved report is final and cannot be revised.\"}` (latest report status = "Approved")
    - `{\"code\":\"VISIT_ABANDONED\",\"message\":\"An abandoned visit cannot receive a report.\"}`
    - `{\"code\":\"REPORT_PENDING_REVIEW\",\"message\":\"A report is already pending review for this visit.\"}`
    - `{\"code\":\"REPORT_NOT_ACCEPTED\",\"message\":\"A report can only be submitted for an InProgress visit or a visit whose latest report was revision-requested.\"}`
  - 500: `{\"code\":\"VISIT_REPORT_SUBMISSION_FAILED\",\"message\":\"The visit report could not be submitted.\"}`

**Business rules**:
1. Summary must be non-empty, ≤ 2000 chars; else 400
2. Notes must be ≤ 4000 chars; else 400 (optional)
3. NextStep must be ≤ 1000 chars; else 400 (optional)
4. Idempotency-Key required; invalid/empty → 400
5. If latest report status = "Approved" → 409 final (cannot revise approved report)
6. If visit.Status = "Abandoned" → 409 cannot report on abandoned visit
7. If latest report status = "PendingReview" → 409 report already pending review
8. Can only submit for: visit.Status = "InProgress" AND no latest report; OR visit.Status = "Completed" AND latest report status = "RevisionRequested"
9. After successful submission: visit.Status changes to "Completed"; report status = "PendingReview"
10. Idempotency: same key + different data → 409 `IDEMPOTENCY_KEY_REUSED`; same key + same data → returns prior result
- **Route**: `~/api/representative/visits/active` (absolute path `~/`)
- **Role**: Representative
- **Headers**: `Authorization: Bearer <accessToken>`
- **Query parameters**: None
- **Successful response (200)** — when active visit exists:
  ```json
  {
    "visitId": 42,
    "taskId": 1,
    "status": "InProgress",
    "scheduledDate": "2024-01-15",
    "checkInLatitude": 30.123456,
    "checkInLongitude": 31.123456,
    "checkInAccuracyMeters": 5.25,
    "customer": {
      "id": 1,
      "name": "Test Clinic",
      "address": "123 Main St",
      "phone": "555-1234",
      "latitude": 30.123456,
      "longitude": 31.123456
    },
    "medicines": [
      {
        "medicineId": 101,
        "medicineName": "Paracetamol",
        "strength": "500mg",
        "dosageForm": "Tablet",
        "description": "Pain relief tablet"
- **Successful response (200)** — when no active visit:
  ```json
  null
  ```
  (returns `JsonResult` with `StatusCode = 200` and `null` body; **not** an empty object `{}`)
```
      }
    ]
  }
  ```
- **Successful response (200)** — when no active visit:
  ```json
  {}
  ```
  (returns `JsonResult` with `StatusCode = 200` and null body)
- **Error responses**:
  - 401: Unauthenticated
  - 403: `{\"code\":\"INACTIVE_REPRESENTATIVE\",\"message\":\"The representative account is inactive.\"}`
- **Route**: `~/api/representative/tasks/{taskId}/visits/start` (note `~/` prefix)
- **Role**: Representative
- **Headers**: 
  - `Authorization: Bearer <accessToken>`
  - `Idempotency-Key: <UUID>` (required)
- **Route parameters**:
  - `taskId` (positive integer, required)
- **Request JSON** (`StartVisitRequest`):
  ```json
  {
    "latitude": 30.123456,
    "longitude": 31.123456,
    "accuracyMeters": 5.25
  }
  ```
- **Successful response (201)**:
  ```json
  {
    "visitId": 42,
    "taskId": 1,
    "status": "InProgress",
    "startedAtUtc": "2024-01-15T10:30:15Z",
    "checkInLatitude": 30.123456,
    "checkInLongitude": 31.123456,
    "checkInAccuracyMeters": 5.25,
    "customer": {
      "id": 1,
      "name": "Test Clinic",
      "address": "123 Main St",
      "phone": "555-1234"
    }
  }
  ```
- **Error responses**:
  - 400:
    - `{\"code\":\"INVALID_CHECK_IN_LOCATION\",\"message\":\"Latitude, longitude, and accuracy in meters are required.\"}` (missing fields)
    - `{\"code\":\"INVALID_CHECK_IN_LOCATION\",\"message\":\"Latitude or longitude is outside its valid range.\"}` (lat outside [-90,90] or lng outside [-180,180])
    - `{\"code\":\"INVALID_CHECK_IN_LOCATION\",\"message\":\"Accuracy must be greater than zero.\"}` (accuracyMeters ≤ 0)
    - `{\"code\":\"GPS_ACCURACY_EXCEEDED\",\"message\":\"GPS accuracy must be 100 meters or better.\"}` (accuracyMeters > 100)
- 422: `{\"code\":\"GPS_ACCURACY_EXCEEDED\",\"message\":\"GPS accuracy must be 100 meters or better.\"}` (accuracyMeters > 100)
  - 409: `{\"code\":\"TASK_NOT_ELIGIBLE\",\"message\":\"Only a Scheduled task can be started.\"}` (task.Status ≠ "Scheduled")
    - `{\"code\":\"INVALID_TASK_ID\",\"message\":\"Task ID must be a positive integer.\"}` (taskId ≤ 0)
  - 401: Unauthenticated
  - 403: `{\"code\":\"INACTIVE_REPRESENTATIVE\",\"message\":\"The representative account is inactive.\"}`
  - 404: `{\"code\":\"TASK_NOT_FOUND\",\"message\":\"Task was not found.\"}` (task not belonging to user's company)
  - 409: `{\"code\":\"TASK_VISIT_ALREADY_EXISTS\",\"message\":\"A visit already exists for this task.\"}`

  - 422: `{\"code\":\"TASK_NOT_ELIGIBLE\",\"message\":\"Only a Scheduled task can be started.\"}` (task.Status ≠ "Scheduled")
  - 500: Transaction/DB error

**Business rules**:
1. GPS accuracy must be ≤ 100 meters; else 422 error
2. Latitude in [-90, 90], longitude in [-180, 180]; else 400 error
3. Accuracy must be > 0; else 400 error
4. Task must exist and belong to representative's company
5. Task status must be "Scheduled"; else 409
6. No existing visit for this task; else 409
7. Idempotency-Key: same key + same data → returns prior result; same key + different data → 409 `IDEMPOTENCY_KEY_REUSED`
8. Longitude/latitude rounded to 6 decimal places server-side
9. Representative and medicine locks acquired via FOR UPDATE SQL
- **Route**: `/api/representative/tasks/{taskId}` (taskId as integer in route)
- **Role**: Representative
- **Headers**: `Authorization: Bearer <accessToken>`
- **Route parameters**:
  - `taskId` (positive integer, required)
- **Request JSON**: None
- **Successful response (200)**:
  ```json
  {
    "id": 1,
    "scheduledDate": "2024-01-15",
    "status": "Scheduled",
    "customer": {
      "id": 1,
      "name": "Test Clinic",
      "address": "123 Main St",
      "phone": "555-1234",
      "latitude": 30.123456,
      "longitude": 31.123456
    },
    "medicines": [
      {
        "medicineId": 101,
        "name": "Paracetamol",
        "strength": "500mg",
        "dosageForm": "Tablet",
        "description": "Pain relief tablet"
      }
    ],
    "createdAtUtc": "2024-01-15T10:30:00Z",
    "updatedAtUtc": "2024-01-15T10:30:00Z"
  }
  ```
- **Error responses**:
  - 400: `{"code":"INVALID_TASK_ID","message":"Task ID must be a positive integer."}` (if taskId ≤ 0)
  - 401: Unauthenticated
  - 403: `{"code":"INACTIVE_REPRESENTATIVE","message":"The representative account is inactive."}`
  - 404: `{"code":"TASK_NOT_FOUND","message":"Task was not found."}` (task not found or not belonging to user's company)
- **Route**: `/api/representative/tasks`
- **Role**: Representative
- **Headers**: `Authorization: Bearer <accessToken>`
- **Query parameters**:
  - `date` (optional, string, yyyy-MM-dd): If omitted, server uses company TimeZoneId + current UTC
- **Successful response (200)**:
  ```json
  [
    {
      "id": 1,
      "scheduledDate": "2024-01-15",
      "status": "Scheduled",
      "customer": {
        "id": 1,
        "name": "Test Clinic",
        "address": "123 Main St",
        "phone": "555-1234"
      }
    }
  ]
  ```
- **Error responses**:
  - 400: `{"code":"INVALID_DATE","message":"Date must use YYYY-MM-DD."}` (if date format invalid)
  - 401: Unauthenticated
  - 403: `{"code":"INACTIVE_REPRESENTATIVE","message":"The representative account is inactive."}`

**Business rule**: Tasks returned are those where `task.CompanyId == representative.CompanyId`, `task.RepresentativeId == representative.UserId`, `task.ScheduledDate == scheduledDate`, `task.Status == "Scheduled"`, with joined customer data.
