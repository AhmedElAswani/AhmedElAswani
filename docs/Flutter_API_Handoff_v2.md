# MediTrack Flutter API Handoff v2

Source-based developer handoff for the current repository implementation. This document was inspected from the current ASP.NET Core source; it was not rewritten from the previous handoff. Runtime behavior has not been independently tested.

## 1. Introduction and scope

This document covers the API available to:

1. A Representative Flutter app.
2. A CompanyAdmin Flutter app.
3. Optional initial-provisioning use of the SystemAdmin API.

The API base route convention is `/api/...`. Do not send or place a `CompanyId` in Flutter requests. The server derives tenant identity from the authenticated JWT and database user record.

Confirmed application routes:

- Shared authentication: `POST /api/auth/login`, `GET /api/me`
- Representative: tasks and visit operations under `/api/representative/...`
- CompanyAdmin: representatives, clients, medicines, tasks, and reports under `/api/company-admin/...`
- SystemAdmin: company provisioning under `/api/system-admin/companies`
- `GET /WeatherForecast` (`WeatherForecastController.Get`) is a repository route, but it is irrelevant to both the Representative and CompanyAdmin Flutter apps.

The repository has no refresh-token endpoint or refresh-token code. JWT access tokens expire 15 minutes after issuance.

### Implemented endpoint count

| Application area | Endpoint count |
|---|---:|
| Shared authentication | 2 |
| Representative | 6 |
| CompanyAdmin | 22 |
| Optional SystemAdmin | 1 |

### Not implemented as list endpoints

Source inspection found no implemented endpoints for:

- listing all representatives;
- listing all clients.

The Flutter apps must not call invented routes for those operations. Available representative/client operations are the create, update, deactivate, and representative-medicine operations documented below.

## 2. Shared authentication and API conventions

### Base URL and HTTPS

The app calls the API through its chosen deployed base URL, for example `https://host.example`. Configure Flutter to append the exact routes below. Do not append `~/`; `~/` is only a route attribute implementation detail in some controllers and is not part of the public URL.

The server enables HTTPS redirection, but the final production/development base URL is not configured by this repository and is **UNVERIFIED**.

### Common headers

Unauthenticated endpoint:

```http
Content-Type: application/json
Accept: application/json
```

Protected endpoint:

```http
Authorization: Bearer <accessToken>
Content-Type: application/json
Accept: application/json
```

The JWT issuer is `MediTrack.Api`, audience is `MediTrack.Mobile`, HMAC SHA-256 is used, and clock skew is zero. Send the header as `Bearer ` followed immediately by the token returned as `accessToken`.

### JSON conventions

- ASP.NET Core web JSON serialization is used; no custom naming policy or null-handling configuration is present.
- DTO and property names serialize as camelCase by the default web JSON convention, e.g. `accessToken`, `latitude`, `medicineIds`.
- Date-only values are JSON strings in `YYYY-MM-DD`.
- UTC `DateTime` values are JSON strings; source code sets and compares UTC values. The exact ISO-8601 serialization/time-zone suffix is **UNVERIFIED** as a runtime test result, but values originate from `DateTime.UtcNow`.
- `decimal` values should be serialized as JSON numbers, not strings.
- Coordinates are represented with six decimal places when created or checked in. Accuracy is represented with two decimal places.
- Integer IDs are JSON numbers.
- Nullable fields are not suppressed by custom configuration. Whether a particular runtime null is emitted is implementation/serializer dependent; every DTO shape below identifies nullable fields explicitly.
- There is no custom exception middleware. Manual controller branches return the JSON shapes documented below.
- `[ApiController]` model-binding failures can produce framework `ValidationProblemDetails`. That runtime shape is **UNVERIFIED** beyond the login action's declared `400` response shape; it is not an `ApiErrorResponse`.

### Tenant and role authorization

Supported role policies:

- `Representative`
- `CompanyAdmin`
- `SystemAdmin`

A missing or invalid bearer token receives:

```json
{"code":"UNAUTHENTICATED","message":"Authentication is required."}
```

Status: `401 Unauthorized`.

If a valid token has the wrong role, the JWT/authorization middleware may return a role-specific `403` before the controller executes:

- Representative endpoint: `{"code":"FORBIDDEN","message":"A representative account is required."}`
- CompanyAdmin endpoint: `{"code":"FORBIDDEN","message":"A CompanyAdmin account is required."}`
- SystemAdmin endpoint: `{"code":"FORBIDDEN","message":"A SystemAdmin account is required."}`

Status: `403 Forbidden`.

The controllers also verify the database user, role, active status, and company state. Before processing the six Representative operations in section 3, the backend checks that the authenticated Representative's company exists and is active. An inactive or missing company is rejected with `403 INACTIVE_COMPANY`. CompanyAdmin controllers derive `CompanyId` from the authenticated user's database record.

### Shared error shape

Controller-specific business errors use:

```json
{
  "code": "ERROR_CODE",
  "message": "Human-readable message."
}
```

This is `{"code":"...","message":"..."}` in compact form.

### Shared authentication endpoints

#### POST /api/auth/login

Purpose: authenticate an active, confirmed user and issue a 15-minute JWT.

- Authentication: no
- Required role: none
- Header: `Content-Type: application/json`
- Body:

```json
{
  "email": "representative@example.com",
  "password": "initial-password"
}
```

DTO fields:

| Field | Type | Required | Validation |
|---|---|---:|---|
| `email` | string | yes | No email format or manual length validation is visible in the Login DTO/controller. |
| `password` | string | yes | No login password-length or complexity check is visible in the Login DTO/controller. |

Success `200 OK`:

```json
{
  "accessToken": "<jwt>",
  "tokenType": "Bearer",
  "expiresIn": 900
}
```

The JWT expiration is 15 minutes and `expiresIn` is 900 seconds.

Login behavior:

- Unknown email: `401`
- Inactive account: `401`
- Unconfirmed email: `401`
- Locked-out account: `401`
- Wrong password: `401`

All four account/password failure branches return the same body:

```json
{"message":"Invalid email or password."}
```

A wrong password increments failed-access count through ASP.NET Identity. The source config allows five failed attempts, with a 15-minute lockout. After a valid login, failed count is reset.

`400 Bad Request`: malformed or model-binding-invalid body. The action declares `ValidationProblemDetails`; an exact runtime problem-details shape was not source-verified.

`401 Unauthorized`: login credentials/account state as above.

No refresh-token endpoint exists. Flutter must log in again after the 15-minute token expires.

#### GET /api/me

Purpose: load the authenticated profile.

- Authentication: bearer JWT required
- Required role: no policy role; controller validates the JWT subject and database user
- Header: `Authorization: Bearer <accessToken>`

Success `200 OK`:

```json
{
  "id": "string-user-id",
  "email": "user@example.com",
  "fullName": "Example User",
  "role": "Representative",
  "companyId": 123,
  "isActive": true
}
```

Nullable response fields:

| Field | Nullable |
|---|---:|
| `id` | no |
| `email` | yes |
| `fullName` | no |
| `role` | no |
| `companyId` | yes |
| `isActive` | no |

Error shapes:

```json
{"code":"UNAUTHENTICATED","message":"Authentication is required."}
```

- `401` when the JWT has no subject, the user cannot be found, or the database user is inactive.
- `404`:

```json
{"code":"CURRENT_USER_NOT_FOUND","message":"The authenticated user could not be found."}
```

In addition to these controller branches, missing/invalid bearer authentication uses the JWT challenge `UNAUTHENTICATED` shape.

## 3. Representative API — complete contracts

Required role/policy: `Representative`.

### 3.1 Get tasks by date

`GET /api/representative/tasks`

- Authentication: bearer JWT
- Query:
  - `date` optional string `YYYY-MM-DD`
  - omitted: use the representative company's configured time zone and its current local date
- Route parameters: none
- Returns only tasks owned by the authenticated representative, in the authenticated company, with status `Scheduled`.

Success `200 OK`:

```json
[
  {
    "id": 42,
    "scheduledDate": "2026-11-28",
    "status": "Scheduled",
    "customer": {
      "id": 7,
      "name": "Client Name",
      "address": "Optional address",
      "phone": "Optional phone"
    }
  }
]
```

Customer `address` and `phone` are nullable.

Errors:

```json
{"code":"INVALID_DATE","message":"Date must use YYYY-MM-DD."}
```

- `400 INVALID_DATE`
- `401 UNAUTHENTICATED`, `INACTIVE_USER`, `INACTIVE_REPRESENTATIVE`, or `COMPANY_NOT_FOUND`
- `403 INACTIVE_COMPANY`

Possible inactive-company response (`403 Forbidden`):

```json
{"code":"INACTIVE_COMPANY","message":"The Representative company is not active."}
```

- `403 FORBIDDEN`
- `404 REPRESENTATIVE_NOT_FOUND`
- `500 INVALID_COMPANY_TIME_ZONE`

The company time-zone code supports any ID accepted by `TimeZoneInfo.FindSystemTimeZoneById`, for Windows/IANA-dependent runtime timezone data. The repository description calls this IANA/Windows. The exact cross-platform mapping is **UNVERIFIED**.

### 3.2 Get task details

`GET /api/representative/tasks/{taskId}`

- Authentication: bearer JWT
- Route parameter: `taskId`, integer; must be positive
- Tenant ownership: missing or inaccessible tasks return the same not-found response

Success `200 OK`:

```json
{
  "id": 42,
  "scheduledDate": "2026-11-28",
  "status": "Scheduled",
  "customer": {
    "id": 7,
    "name": "Client Name",
    "address": "Optional address",
    "phone": "Optional phone",
    "latitude": 30.044400,
    "longitude": 31.235700
  },
  "medicines": [
    {
      "medicineId": 5,
      "name": "Medicine Name",
      "strength": "500 mg",
      "dosageForm": "Tablet",
      "description": "Optional description"
    }
  ],
  "createdAtUtc": "2026-11-27T12:00:00Z",
  "updatedAtUtc": "2026-11-27T12:30:00Z"
}
```

Nullable fields: customer `address`, `phone`; medicine `strength`, `dosageForm`, `description`.

Errors:

- `400 INVALID_TASK_ID`
- `401 UNAUTHENTICATED`, `INACTIVE_USER`, `INACTIVE_REPRESENTATIVE`
- `403 INACTIVE_COMPANY`

Possible inactive-company response (`403 Forbidden`):

```json
{"code":"INACTIVE_COMPANY","message":"The Representative company is not active."}
```

- `403 FORBIDDEN`
- `404 TASK_NOT_FOUND` or `REPRESENTATIVE_NOT_FOUND`

### 3.3 Start visit

`POST /api/representative/tasks/{taskId}/visits/start`

- Authentication: bearer JWT
- Header: `Authorization: Bearer <accessToken>`
- Header: `Idempotency-Key: <persisted-client-key>` required, trimmed, 1–100 characters
- Route: `taskId`, positive integer
- Body:

```json
{
  "latitude": 30.044400,
  "longitude": 31.235700,
  "accuracyMeters": 12.50
}
```

DTO fields:

| Field | Type | Required | Rules |
|---|---|---:|---|
| `latitude` | decimal nullable | yes | -90 to 90, rounded to six decimal places |
| `longitude` | decimal nullable | yes | -180 to 180, rounded to six decimal places |
| `accuracyMeters` | decimal nullable | yes | > 0; the raw value is checked against <= 100 before rounding, then rounded to two decimal places |

The raw `accuracyMeters` value is validated against the 100-meter limit before rounding. A value greater than 100 meters is rejected with `422 GPS_ACCURACY_EXCEEDED` even if it would round to `100.00`.

Success `201 Created`:

```json
{
  "visitId": 90,
  "taskId": 42,
  "status": "InProgress",
  "startedAtUtc": "2026-11-28T08:15:00Z",
  "checkInLatitude": 30.044400,
  "checkInLongitude": 31.235700,
  "checkInAccuracyMeters": 12.50
}
```

Eligibility:

- task belongs to the authenticated representative and company;
- task status is `Scheduled`;
- no existing visit for the task;
- company, representative, and client are active;
- scheduled date equals the company's local date now;
- GPS accuracy > 0; the raw value must be <= 100 meters before rounding;
- Haversine distance from the stored client coordinates is <= 100 meters;
- representative has no other `InProgress` visit.

Idempotency:

- key namespace: authenticated user + operation `VisitStart`;
- key lifetime: application logic sets `ExpiresAtUtc = nowUtc.AddDays(7)` for successful start operations;
- the database key configuration checks that `ExpiresAtUtc > CreatedAtUtc`, but it does not itself enforce a seven-day duration;
- expired records are not automatically deleted by a database cleanup job or expiration policy in the inspected source;
- a replay with the same key and same `taskId`, rounded latitude, rounded longitude, and rounded accuracy returns `201` with the prior visit result;
- reuse with changed request values returns `409 IDEMPOTENCY_KEY_REUSED`;
- concurrency reuse may replay if a live key exists.
- replay returns the original start response shape with `status = "InProgress"` hardcoded by the replay helper, even if the visit has since become `Completed` or `Abandoned`. Flutter should call `GET /api/representative/visits/active` or reload the relevant resource when it needs the current state.

Errors:

| Status | Code | Meaning |
|---|---|---|
| 400 | INVALID_TASK_ID | taskId is not positive |
| 400 | INVALID_IDEMPOTENCY_KEY | missing/blank or >100 characters |
| 400 | INVALID_CHECK_IN_LOCATION | required coordinates/accuracy missing, ranges invalid, or accuracy <=0 |
| 401 | INACTIVE_REPRESENTATIVE / INACTIVE_USER | inactive account |
| 403 | INACTIVE_COMPANY | The Representative company is not active. |
| 403 | FORBIDDEN | wrong role |
| 404 | REPRESENTATIVE_NOT_FOUND | no matching representative profile |
| 404 | TASK_NOT_FOUND | task/client/company not found or inaccessible |
| 409 | TASK_VISIT_ALREADY_EXISTS | a visit was already created for task |
| 409 | TASK_NOT_ELIGIBLE | status not Scheduled or not the scheduled date |
| 409 | CLIENT_INACTIVE | client is inactive |
| 409 | ACTIVE_VISIT_EXISTS | representative already has an active visit |
| 409 | IDEMPOTENCY_CONFLICT | key concurrently used by another request |
| 422 | GPS_ACCURACY_EXCEEDED | accuracy >100 |
| 422 | CUSTOMER_DISTANCE_EXCEEDED | client distance >100 meters |
| 500 | INVALID_COMPANY_TIME_ZONE | company timezone cannot be resolved |
| 500 | VISIT_START_FAILED | database operation failed |
| 500 | IDEMPOTENCY_RESULT_INVALID | prior key result could not be loaded |

### 3.4 Get active visit

`GET /api/representative/visits/active`

- Authentication: bearer JWT
- Query/route/body: none

Success with active visit `200 OK`:

```json
{
  "visitId": 90,
  "taskId": 42,
  "status": "InProgress",
  "startedAtUtc": "2026-11-28T08:15:00Z",
  "scheduledDate": "2026-11-28",
  "checkInLatitude": 30.044400,
  "checkInLongitude": 31.235700,
  "checkInAccuracyMeters": 12.50,
  "customer": {
    "id": 7,
    "name": "Client Name",
    "address": "Optional address",
    "phone": "Optional phone",
    "latitude": 30.044400,
    "longitude": 31.235700
  },
  "medicines": [
    {
      "medicineId": 5,
      "name": "Medicine Name",
      "strength": "500 mg",
      "dosageForm": "Tablet",
      "description": "Optional description"
    }
  ]
}
```

Success with no active visit: `200 OK` with JSON `null`. There is no special empty array or object shape.

Errors:

- `401 UNAUTHENTICATED`, `INACTIVE_USER`, `INACTIVE_REPRESENTATIVE`
- `403 INACTIVE_COMPANY`

Possible inactive-company response (`403 Forbidden`):

```json
{"code":"INACTIVE_COMPANY","message":"The Representative company is not active."}
```

- `403 FORBIDDEN`
- `404 REPRESENTATIVE_NOT_FOUND`

### 3.5 Submit visit report

`POST /api/representative/visits/{visitId}/reports`

- Authentication: bearer JWT
- Header: `Idempotency-Key: <persisted-client-key>` required, trimmed, 1–100 characters
- Route: `visitId`, positive integer
- Body:

```json
{
  "summary": "Required visit summary",
  "notes": "Optional notes",
  "nextStep": "Optional next step"
}
```

Fields:

| Field | Type | Required | Rules |
|---|---|---:|---|
| `summary` | string nullable | yes | trimmed, non-empty, max 2000 |
| `notes` | string nullable | no | trimmed optional text; max 4000; whitespace becomes null |
| `nextStep` | string nullable | no | trimmed optional text; max 1000; whitespace becomes null |

Do not send `evaluation`, `score`, or `comment`; those fields are not in the DTO and are not accepted as report fields.

Success `201 Created`:

```json
{
  "reportId": 123,
  "visitId": 90,
  "versionNumber": 1,
  "summary": "Required visit summary",
  "notes": "Optional notes",
  "nextStep": "Optional next step",
  "status": "PendingReview",
  "submittedAtUtc": "2026-11-28T09:00:00Z"
}
```

Behavior:

- first report for `InProgress` visit completes the visit and sets it `Completed`;
- report status is `PendingReview`;
- resubmission after `RevisionRequested` creates a new immutable version;
- a pending report cannot be replaced;
- an approved report is final;
- abandoned visits cannot receive reports;
- report idempotency key lifetime is application-set to 7 days with `ExpiresAtUtc = nowUtc.AddDays(7)`;
- the database key configuration only checks that `ExpiresAtUtc > CreatedAtUtc`; it does not enforce a seven-day duration;
- expired records are not automatically deleted by a database cleanup job or expiration policy in the inspected source.

Idempotency replay must match `visitId`, summary, notes, and next step exactly after server trimming/normalization. Replay returns `201` with the prior report. Key reuse with changed request values returns `409 IDEMPOTENCY_KEY_REUSED`.
Replay returns the original submission response shape with `status = "PendingReview"` hardcoded by the replay helper, even if the report has since become `Approved` or `RevisionRequested`. Flutter should reload the report/review state through the available pending-report screen flow or a relevant resource; it must not treat replay status as current state.

Errors:

| Status | Code | Meaning |
|---|---|---|
| 400 | INVALID_VISIT_ID | visitId not positive |
| 400 | INVALID_IDEMPOTENCY_KEY | missing/blank or >100 chars |
| 400 | INVALID_REPORT_SUMMARY | missing/blank or >2000 |
| 400 | INVALID_REPORT_NOTES | >4000 |
| 400 | INVALID_REPORT_NEXT_STEP | >1000 |
| 401 | INACTIVE_REPRESENTATIVE / INACTIVE_USER | inactive account |
| 403 | INACTIVE_COMPANY | The Representative company is not active. |
| 403 | FORBIDDEN | wrong role |
| 404 | REPRESENTATIVE_NOT_FOUND | no matching representative profile |
| 404 | VISIT_NOT_FOUND | visit not found or not owned |
| 409 | REPORT_APPROVED_FINAL | approved report cannot be revised |
| 409 | VISIT_ABANDONED | abandoned visit |
| 409 | REPORT_PENDING_REVIEW | pending review already exists |
| 409 | REPORT_VERSION_LIMIT | version number is at int maximum |
| 409 | REPORT_NOT_ACCEPTED | visit state/latest report is not submit-able |
| 409 | REPORT_STATE_CONFLICT | concurrent state conflict |
| 409 | REPORT_VERSION_CONFLICT | concurrent report version conflict |
| 409 | IDEMPOTENCY_CONFLICT | concurrent key reuse |
| 409 | IDEMPOTENCY_KEY_REUSED | key reused with changed request |
| 500 | VISIT_REPORT_SUBMISSION_FAILED | database operation failed |
| 500 | IDEMPOTENCY_RESULT_INVALID | prior report could not be loaded |

### 3.6 Abandon visit

`POST /api/representative/visits/{visitId}/abandon`

- Authentication: bearer JWT
- Route: `visitId`, positive integer
- Body:

```json
{
  "reason": "Client was unavailable"
}
```

`reason`: nullable in DTO, but the controller requires trimmed non-empty text at most 500 characters.

Success `200 OK`:

```json
{
  "visitId": 90,
  "status": "Abandoned",
  "abandonedAtUtc": "2026-11-28T10:00:00Z",
  "abandonReason": "Client was unavailable"
}
```

Only an owned `InProgress` visit can be abandoned.

Errors:

- `400 INVALID_VISIT_ID`
- `400 INVALID_ABANDON_REASON`
- `401 UNAUTHENTICATED`, `INACTIVE_USER`, `INACTIVE_REPRESENTATIVE`
- `403 INACTIVE_COMPANY`

Possible inactive-company response (`403 Forbidden`):

```json
{"code":"INACTIVE_COMPANY","message":"The Representative company is not active."}
```

- `403 FORBIDDEN`
- `404 REPRESENTATIVE_NOT_FOUND`
- `404 VISIT_NOT_FOUND`
- `409 VISIT_NOT_IN_PROGRESS`
- `409 VISIT_STATE_CONFLICT`

## 4. CompanyAdmin API — complete contracts

Required role/policy: `CompanyAdmin`.

Every CompanyAdmin operation derives company ID from the authenticated database user and rejects users with no company or an inactive company. The server does not accept `CompanyId` fields in Flutter JSON.

Common CompanyAdmin errors:

```json
{"code":"UNAUTHENTICATED","message":"Authentication is required."}
```

```json
{"code":"INACTIVE_USER","message":"The authenticated user is inactive."}
```

```json
{"code":"COMPANY_ADMIN_COMPANY_REQUIRED","message":"The CompanyAdmin must belong to a company."}
```

```json
{"code":"INACTIVE_COMPANY","message":"The CompanyAdmin company is not active."}
```

Status: 401 or 403 as described by each controller/action.

### 4.1 Representatives

#### Create representative

`POST /api/company-admin/representatives`

Body:

```json
{
  "email": "rep@example.com",
  "fullName": "Example Representative",
  "initialPassword": "TenCharsMin",
  "phoneNumber": "+201000000000",
  "employeeCode": "EMP-001"
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `email` | yes | trimmed, non-empty, max 256 |
| `fullName` | yes | trimmed, non-empty, max 150 |
| `initialPassword` | yes | ASP.NET Identity password validation; configured min length 10 |
| `phoneNumber` | no | optional, whitespace becomes null; no explicit controller max |
| `employeeCode` | no | optional, whitespace becomes null; max 50; unique within company |

Success `201 Created`:

```json
{
  "userId": "identity-user-id",
  "email": "rep@example.com",
  "fullName": "Example Representative",
  "phoneNumber": "+201000000000",
  "employeeCode": "EMP-001",
  "isActive": true
}
```

`email` and `phoneNumber`/`employeeCode` can be nullable in the DTO, but `email` is manually required for add and `fullName` is required.

Errors include `400 INVALID_REPRESENTATIVE`, `INVALID_EMAIL`, `INVALID_FULL_NAME`, `INVALID_INITIAL_PASSWORD`, `INVALID_EMPLOYEE_CODE`, `IDENTITY_VALIDATION_FAILED`; `409 EMAIL_ALREADY_EXISTS`, `EMPLOYEE_CODE_ALREADY_EXISTS`; `500 REPRESENTATIVE_OPERATION_FAILED`.

Identity password behavior: configured minimum 10 characters, no digit/uppercase/lowercase/nonalphanumeric requirements. Exact Identity description text is framework-generated and **UNVERIFIED** at runtime.

#### Update representative

`PUT /api/company-admin/representatives/{userId}`

Body:

```json
{
  "fullName": "Updated Representative",
  "phoneNumber": "+201000000001",
  "employeeCode": "EMP-002"
}
```

Rules:

- `fullName`: required, trimmed, non-empty, max 150
- `phoneNumber`: optional, whitespace becomes null, no explicit max
- `employeeCode`: optional, whitespace becomes null, max 50, unique within company
- email and password cannot be changed through this endpoint

Success `200 OK`: `CompanyAdminRepresentativeResponse` shown above.

Errors include `400 INVALID_REPRESENTATIVE_ID`, `INVALID_REPRESENTATIVE`, `INVALID_FULL_NAME`, `INVALID_EMPLOYEE_CODE`, `IDENTITY_VALIDATION_FAILED`; `404 REPRESENTATIVE_NOT_FOUND`; `409 EMPLOYEE_CODE_ALREADY_EXISTS`; `500 REPRESENTATIVE_OPERATION_FAILED`.

#### Deactivate representative

`POST /api/company-admin/representatives/{userId}/deactivate`

- Route: identity string `userId`
- Body: none
- Success: `204 No Content`, no response body
- Soft-deactivates both ApplicationUser and Representative profile
- Rejected if the representative has an `InProgress` visit

Conflict `409`:

```json
{"code":"REPRESENTATIVE_HAS_ACTIVE_VISIT","message":"A Representative with an InProgress visit cannot be deactivated."}
```

Other errors: `400 INVALID_REPRESENTATIVE_ID`, `404 REPRESENTATIVE_NOT_FOUND`, `500 REPRESENTATIVE_OPERATION_FAILED`, plus common auth errors.

#### List assigned medicines

`GET /api/company-admin/representatives/{representativeId}/medicines`

Success `200 OK`:

```json
[
  {
    "medicineId": 5,
    "name": "Medicine Name",
    "strength": "500 mg",
    "dosageForm": "Tablet",
    "description": "Optional description",
    "isActive": true,
    "assignedAtUtc": "2026-11-27T12:00:00Z"
  }
]
```

Nullable medicine fields: `strength`, `dosageForm`, `description`.

Errors: `400 INVALID_REPRESENTATIVE_ID`, `404 REPRESENTATIVE_NOT_FOUND`, plus common auth errors.

#### Assign medicine

`POST /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`

- No request body
- both route IDs are required and tenant-checked
- success `201 Created` with the assignment response shape shown above
- representative and medicine must both be active
- duplicate assignment is conflict

Errors include `400 INVALID_REPRESENTATIVE_ID`, `INVALID_MEDICINE_ID`; `404 REPRESENTATIVE_NOT_FOUND`, `MEDICINE_NOT_FOUND`; `409 REPRESENTATIVE_INACTIVE`, `MEDICINE_INACTIVE`, `REPRESENTATIVE_MEDICINE_ALREADY_ASSIGNED`; `500 REPRESENTATIVE_OPERATION_FAILED`.

#### Remove medicine assignment

`DELETE /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`

- No request body
- success `204 No Content`
- removes assignment only; medicine master record/history is not deleted

Errors: `400 INVALID_REPRESENTATIVE_ID`, `INVALID_MEDICINE_ID`; `404 REPRESENTATIVE_NOT_FOUND`, `MEDICINE_NOT_FOUND`, `REPRESENTATIVE_MEDICINE_ASSIGNMENT_NOT_FOUND`; `500 REPRESENTATIVE_OPERATION_FAILED`.

### 4.2 Clients

#### Create client

`POST /api/company-admin/clients`

Body:

```json
{
  "name": "Client Name",
  "address": "Optional address",
  "phone": "+201000000000",
  "latitude": 30.044400,
  "longitude": 31.235700
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `name` | yes | trimmed, non-empty, max 200 |
| `address` | no | max 300, whitespace becomes null |
| `phone` | no | max 30, whitespace becomes null |
| `latitude` | yes | -90 to 90 |
| `longitude` | yes | -180 to 180 |

Coordinates are rounded to six decimal places.

Success `201 Created`:

```json
{
  "id": 7,
  "name": "Client Name",
  "address": "Optional address",
  "phone": "+201000000000",
  "latitude": 30.044400,
  "longitude": 31.235700,
  "isActive": true,
  "createdAtUtc": "2026-11-27T12:00:00Z",
  "updatedAtUtc": "2026-11-27T12:00:00Z"
}
```

Errors: `400 INVALID_CLIENT_NAME`, `INVALID_CLIENT_ADDRESS`, `INVALID_CLIENT_PHONE`, `INVALID_CLIENT_LOCATION`; `500 CLIENT_OPERATION_FAILED`; plus common auth.

#### Update client

`PUT /api/company-admin/clients/{clientId}`

Body:

```json
{
  "name": "Updated Client",
  "address": "Updated address",
  "phone": "+201000000001"
}
```

`name` required, max 200. `address` optional max 300. `phone` optional max 30.

Success `200 OK`: full `CompanyAdminClientResponse`.

Errors: `400 INVALID_CLIENT_ID/INVALID_CLIENT_NAME/INVALID_CLIENT_ADDRESS/INVALID_CLIENT_PHONE`; `404 CLIENT_NOT_FOUND`; `500 CLIENT_OPERATION_FAILED`; plus common auth.

#### Update client location

`PUT /api/company-admin/clients/{clientId}/location`

Body:

```json
{
  "latitude": 30.044400,
  "longitude": 31.235700
}
```

Both values are required, valid ranges apply, and result is rounded to six decimal places.

Success `200 OK`: full `CompanyAdminClientResponse`.

Errors: `400 INVALID_CLIENT_ID/INVALID_CLIENT_LOCATION`; `404 CLIENT_NOT_FOUND`; `500 CLIENT_OPERATION_FAILED`; plus common auth.

#### Deactivate client

`POST /api/company-admin/clients/{clientId}/deactivate`

- No body
- success `204 No Content`
- soft-deactivation sets `IsActive=false`
- source code found no separate restriction preventing deactivation based on existing tasks or visits

Errors: `400 INVALID_CLIENT_ID`; `404 CLIENT_NOT_FOUND`; `500 CLIENT_OPERATION_FAILED`; plus common auth.

No implemented client list endpoint is present.

### 4.3 Medicines

#### List medicines

`GET /api/company-admin/medicines`

Success `200 OK`:

```json
[
  {
    "id": 5,
    "name": "Medicine Name",
    "strength": "500 mg",
    "dosageForm": "Tablet",
    "description": "Optional description",
    "isActive": true,
    "createdAtUtc": "2026-11-27T12:00:00Z",
    "updatedAtUtc": "2026-11-27T12:30:00Z"
  }
]
```

Ordered by medicine ID and tenant-scoped. An empty tenant has `[]`.

#### Create medicine

`POST /api/company-admin/medicines`

Body:

```json
{
  "name": "Medicine Name",
  "strength": "500 mg",
  "dosageForm": "Tablet",
  "description": "Optional description"
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `name` | yes | trimmed, non-empty, max 200 |
| `strength` | no | max 100, whitespace becomes null |
| `dosageForm` | no | max 50, whitespace becomes null |
| `description` | no | max 1000, whitespace becomes null |

Success `201 Created`: `CompanyAdminMedicineResponse`.

Errors: `400 INVALID_MEDICINE_NAME/STRENGTH/DOSAGE_FORM/DESCRIPTION`; `500 MEDICINE_OPERATION_FAILED`; plus common auth.

#### Update medicine

`PUT /api/company-admin/medicines/{medicineId}`

Body uses the same fields/rules as create.

Success `200 OK`: `CompanyAdminMedicineResponse`.

Errors: `400 INVALID_MEDICINE_ID` or field validation code; `404 MEDICINE_NOT_FOUND`; `500 MEDICINE_OPERATION_FAILED`; plus common auth.

#### Deactivate medicine

`POST /api/company-admin/medicines/{medicineId}/deactivate`

- No body
- success `204 No Content`
- soft-deactivation only
- source code does not reject medicine deactivation based on assignments or task history

Errors: `400 INVALID_MEDICINE_ID`; `404 MEDICINE_NOT_FOUND`; `500 MEDICINE_OPERATION_FAILED`; plus common auth.

### 4.4 Tasks

#### List tasks

`GET /api/company-admin/tasks`

Success `200 OK`: array ordered by scheduled date descending, creation descending, ID descending.

```json
[
  {
    "id": 42,
    "representativeId": "identity-user-id",
    "representativeName": "Example Representative",
    "representativeIsActive": true,
    "clientId": 7,
    "clientName": "Client Name",
    "clientAddress": "Optional address",
    "clientPhone": "Optional phone",
    "clientIsActive": true,
    "scheduledDate": "2026-11-28",
    "status": "Scheduled",
    "visitId": null,
    "visitStatus": null,
    "visitStartedAtUtc": null,
    "visitCompletedAtUtc": null,
    "visitAbandonedAtUtc": null,
    "medicines": [],
    "createdByUserId": "company-admin-id",
    "createdAtUtc": "2026-11-27T12:00:00Z",
    "updatedAtUtc": "2026-11-27T12:00:00Z",
    "cancelledAtUtc": null,
    "cancelledByUserId": null,
    "cancelReason": null
  }
]
```

All nullable fields shown above may be null.

#### Get task details

`GET /api/company-admin/tasks/{taskId}`

- `taskId` positive integer
- success `200 OK`: `CompanyAdminTaskResponse`
- `400 INVALID_TASK_ID`
- `404 TASK_NOT_FOUND`

#### Create task

`POST /api/company-admin/tasks`

Body:

```json
{
  "representativeId": "identity-user-id",
  "clientId": 7,
  "scheduledDate": "2026-11-28",
  "medicineIds": [5, 8]
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `representativeId` | yes | non-empty, max 450 |
| `clientId` | yes | positive integer |
| `scheduledDate` | yes | exact `YYYY-MM-DD` |
| `medicineIds` | yes | array, may be `[]`; IDs positive and unique |

Representative, client, and every medicine must exist in the tenant, be active, and belong to the company.

Success `201 Created`: `CompanyAdminTaskResponse`.

Errors: `400` validation codes `INVALID_REPRESENTATIVE_ID`, `INVALID_CLIENT_ID`, `INVALID_TASK_DATE`, `INVALID_TASK_MEDICINES`, `INVALID_MEDICINE_ID`, `DUPLICATE_TASK_MEDICINE`; `404` representative/client/medicine not found; `409` inactive representative/client/medicine; `500 TASK_OPERATION_FAILED`.

#### Update task

`PUT /api/company-admin/tasks/{taskId}`

Body uses the same complete fields/rules as create.

Success `200 OK`: `CompanyAdminTaskResponse`.

Restrictions:

- cancelled tasks cannot change: `409 TASK_CANCELLED`
- task context and medicine list are frozen after any visit exists: `409 TASK_FROZEN_AFTER_VISIT`
- concurrent state change: `409 TASK_STATE_CONFLICT`

Representative/client/medicine validation and statuses are otherwise the same as create.

#### Cancel task

`POST /api/company-admin/tasks/{taskId}/cancel`

Body:

```json
{
  "reason": "Cancelled by customer"
}
```

`reason` is required, trimmed, non-empty, max 500.

Success `204 No Content`, no response body.

Restrictions:

- task with a visit cannot be cancelled: `409 TASK_HAS_VISIT`
- already cancelled: `409 TASK_CANCELLED`
- cancellation stores status, timestamp, actor ID, and reason while preserving task and medicine history

Other errors: `400 INVALID_TASK_CANCELLATION_REASON`, `404 TASK_NOT_FOUND`, `409 TASK_STATE_CONFLICT`, `500 TASK_OPERATION_FAILED`.

### 4.5 Reports

#### List reports awaiting review

`GET /api/company-admin/reports/pending`

Success `200 OK`:

```json
[
  {
    "reportId": 123,
    "versionNumber": 1,
    "status": "PendingReview",
    "submittedAtUtc": "2026-11-28T09:00:00Z",
    "visitId": 90,
    "scheduledDate": "2026-11-28",
    "summary": "Visit summary",
    "notes": "Optional notes",
    "nextStep": "Optional next step",
    "customer": {
      "id": 7,
      "name": "Client Name",
      "address": "Optional address"
    },
    "representative": {
      "fullName": "Example Representative"
    }
  }
]
```

Only reports for tenant and status `PendingReview` are returned, newest? They are ordered by submitted timestamp then report ID ascending.

`scheduledDate` is nullable in the response DTO because it can be null if no matching task row exists. It is normally present for a task visit.

#### Approve report

`POST /api/company-admin/reports/{reportId}/approve`

Body:

```json
{
  "score": 5,
  "comment": "Optional evaluation comment"
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `score` | yes | integer 1–5 |
| `comment` | no | optional, trimmed; max 1000 |

Success `200 OK`:

```json
{
  "reportId": 123,
  "visitId": 90,
  "versionNumber": 1,
  "status": "Approved",
  "reviewedAtUtc": "2026-11-28T10:00:00Z",
  "reviewComment": null,
  "evaluationId": 44,
  "evaluationScore": 5,
  "evaluationComment": "Optional evaluation comment"
}
```

The latest pending report for a completed visit is updated, an evaluation is created, and a `VisitReportApproved` audit entry is created in the same database transaction.

Errors: `400 INVALID_REPORT_ID`, `INVALID_EVALUATION_SCORE`, `INVALID_EVALUATION_COMMENT`; `404 REPORT_NOT_FOUND`; `409 REPORT_NOT_REVIEWABLE`, `REPORT_STATE_CONFLICT`; `500 REPORT_REVIEW_FAILED`.

#### Request report revision

`POST /api/company-admin/reports/{reportId}/request-revision`

Body:

```json
{
  "reason": "Please include the product outcome."
}
```

`reason` is required, trimmed, non-empty, max 1000.

No evaluation score/comment is sent or created for revision.

Success `200 OK`:

```json
{
  "reportId": 123,
  "visitId": 90,
  "versionNumber": 1,
  "status": "RevisionRequested",
  "reviewedAtUtc": "2026-11-28T10:00:00Z",
  "reviewComment": "Please include the product outcome.",
  "evaluationId": null,
  "evaluationScore": null,
  "evaluationComment": null
}
```

The latest report is changed to `RevisionRequested`, and a `VisitReportRevisionRequested` audit entry is created in the same transaction. A representative may submit a new immutable version.

Errors: `400 INVALID_REPORT_ID`, `INVALID_REVISION_REASON`; `404 REPORT_NOT_FOUND`; `409 REPORT_NOT_REVIEWABLE`, `REPORT_STATE_CONFLICT`; `500 REPORT_REVIEW_FAILED`.

## 5. Optional SystemAdmin provisioning API

This API is **not part of the CompanyAdmin Flutter application**.

### POST /api/system-admin/companies

Purpose: provision a company and initial CompanyAdmin user.

- Required role/policy: `SystemAdmin`
- Authentication: bearer JWT
- Body:

```json
{
  "companyName": "Example Company",
  "timeZoneId": "Egypt",
  "adminEmail": "admin@example.com",
  "adminFullName": "Example Admin",
  "adminInitialPassword": "initial-password"
}
```

Rules:

| Field | Required | Rule |
|---|---:|---|
| `companyName` | yes | trimmed, non-empty, max 200 |
| `timeZoneId` | yes | non-empty and resolvable by `TimeZoneInfo.FindSystemTimeZoneById` |
| `adminEmail` | yes | trimmed, max 256, valid `MailAddress` and equal to address |
| `adminFullName` | yes | trimmed, non-empty, max 150 |
| `adminInitialPassword` | yes | ASP.NET Identity password validation; minimum 10 configured |

Success `201 Created`:

```json
{
  "companyId": 123,
  "companyName": "Example Company",
  "timeZoneId": "Egypt",
  "adminUserId": "identity-user-id",
  "adminEmail": "admin@example.com",
  "adminFullName": "Example Admin"
}
```

The company and initial admin are provisioned transactionally.

Errors:

- `400 INVALID_REQUEST`
- `400 INVALID_COMPANY_NAME`
- `400 INVALID_TIME_ZONE_ID`
- `400 INVALID_ADMIN_EMAIL`
- `400 INVALID_ADMIN_FULL_NAME`
- `400 INVALID_ADMIN_PASSWORD`
- `400 IDENTITY_VALIDATION_FAILED`
- `401 UNAUTHENTICATED`
- `403 FORBIDDEN` or `INACTIVE_USER`
- `409 EMAIL_ALREADY_EXISTS`
- `500 COMPANY_CREATION_FAILED`

The exact Identity password description is framework-generated and **UNVERIFIED** at runtime.

## 6. Complete request/response JSON examples

The examples above are exact DTO shapes. Additional conventions:

- No `CompanyId` property exists in any Flutter request DTO.
- `[]` is the success shape for task lists, medicine lists, medicine assignments, pending reports, and representative task lists with no data.
- `null` is returned as the active-visit success value when no active visit exists.
- `204` endpoints return no response body:
  - deactivate representative
  - remove representative-medicine assignment
  - deactivate client
  - deactivate medicine
  - cancel task
- All `ApiErrorResponse` objects contain exactly `code` and `message`. It is not the same as login's invalid-credential `{ "message": ... }` shape.

## 7. Error handling and status-code reference

### Authentication challenge

```json
{"code":"UNAUTHENTICATED","message":"Authentication is required."}
```

Status `401`.

### Forbidden policies

Representative:

```json
{"code":"FORBIDDEN","message":"A representative account is required."}
```

CompanyAdmin:

```json
{"code":"FORBIDDEN","message":"A CompanyAdmin account is required."}
```

SystemAdmin:

```json
{"code":"FORBIDDEN","message":"A SystemAdmin account is required."}
```

Status `403`.

### Common CompanyAdmin database-user errors

- `401 INACTIVE_USER`
- `403 COMPANY_ADMIN_COMPANY_REQUIRED`
- `403 INACTIVE_COMPANY`
- `404` for missing tenant entity

### Status-code patterns

| Status | Meaning in this API |
|---|---|
| 200 | read or successful mutation response |
| 201 | created resource/report/visit |
| 204 | successful mutation with no body |
| 400 | manual or framework request validation |
| 401 | missing/invalid subject or inactive user/account |
| 403 | wrong role or missing/invalid CompanyAdmin tenant |
| 404 | owned entity not found or not accessible |
| 409 | state conflict, duplicate, or idempotency misuse |
| 422 | GPS accuracy/distance threshold rejection |
| 500 | database/operation failure or invalid server configuration |

Flutter should parse first as JSON object and read `code`, then fall back to framework `ValidationProblemDetails` only for model-binding errors. It should not assume every `400` is `ApiErrorResponse`.

## 8. Business rules and state transitions

### Authentication and tenancy

- JWT expires 15 minutes after issuance.
- No refresh token or refresh endpoint exists.
- Bearer token is formatted as `Authorization: Bearer <accessToken>`.
- Flutter must never send `CompanyId`.
- CompanyAdmin company is derived from the authenticated database user.
- Representative, client, medicine, task, visit, report, and evaluation queries are tenant-checked.
- Missing or cross-tenant entities generally return `404` rather than exposing another tenant.

### Representative task and visit workflow

- Task list uses exact local company date if `date` is omitted.
- An explicit task list date must be exact `YYYY-MM-DD`.
- Start is only for a task whose status is `Scheduled`, belongs to the representative, and whose local scheduled date equals the company local date.
- Latitude range: -90 to 90.
- Longitude range: -180 to 180.
- Accuracy must be greater than zero. The raw value must be no more than 100 meters before rounding.
- Distance to stored client coordinates must be no more than 100 meters.
- One task can have at most one visit.
- A representative can have at most one `InProgress` visit.
- Visit states:
  - `InProgress`
  - `Completed`
  - `Abandoned`
- Starting creates `InProgress`.
- Submitting the first report changes visit to `Completed`.
- Abandoning changes visit to `Abandoned`.
- A visit report can only be submitted while `InProgress` with no report, or after `RevisionRequested` for the completed visit.
- Abandoned and approved final states reject reports.

### Idempotency

- Start and submit-report operations require `Idempotency-Key`.
- Generate once per logical mutation and persist it with the app-local operation intent.
- Keys are scoped to user and operation. The application logic sets successful Start Visit and Submit Report keys to expire after seven days with `ExpiresAtUtc = nowUtc.AddDays(7)`.
- The database key configuration only checks `ExpiresAtUtc > CreatedAtUtc`; it does not enforce a seven-day duration or automatically delete expired records.
- Retry the same logical request with the same key after timeout/network failure.
- Do not replace the key for a retry. Preserve the original path/body values.
- Reuse of a key with different values returns `409 IDEMPOTENCY_KEY_REUSED`.
- Server replay can return `201` for the original successful start/report operation.
- Abandon and ordinary update/delete operations are not source-declared idempotent; do not retry blindly.

### Reports

- Representative submits `Summary`, optional `Notes`, optional `NextStep`.
- Representative does not submit evaluation data.
- Successful first submission completes the visit and creates `PendingReview`.
- Revision creates a higher immutable report version when the latest version is `RevisionRequested`.
- Previous report versions remain unchanged and no update endpoint exists for them.
- Approved reports are final.
- CompanyAdmin approval supplies score 1–5 and optional comment.
- Revision request supplies only the 1–1000-character reason.
- Approval/revision changes report metadata and creates the corresponding audit log entry in the same transaction.

### CompanyAdmin management

- Representative, client, and medicine deactivation is soft: `IsActive=false`, not deletion.
- Representative cannot deactivate with an `InProgress` visit.
- Assigning medicine requires active representative and active medicine.
- Removing assignment removes the assignment only.
- Medicine master data may remain deactivated and historical task/visit/assignment records remain.
- Task update is forbidden after a visit exists.
- Cancelled tasks cannot be changed.
- Task cancellation requires a reason and is forbidden if a visit exists.
- Cancellation preserves task history and medicine assignment records.
- No Flutter request accepts a CompanyId.

### Source inconsistencies

No endpoint or business mismatch was found between controller behavior and the endpoint inventory listed in this task. Potential mismatches requiring runtime verification:

- Login's exact `400 ValidationProblemDetails` JSON shape.
- Exact JWT claim serialization and UTC JSON suffix.
- Cross-platform timezone-ID resolution.
- Framework Identity validation descriptions.
- Actual base URL/HTTPS deployment.

## 9. Representative workflow

1. **Login**
   - `POST /api/auth/login`
   - save `accessToken`, `tokenType`, and app-calculated expiry.
   - use `expiresIn=900` for 15 minutes.
2. **Save token and load profile**
   - use `Authorization: Bearer <accessToken>`
   - `GET /api/me`
   - verify role `Representative` and `isActive=true`.
3. **Load today's tasks**
   - `GET /api/representative/tasks` with no date, or `?date=YYYY-MM-DD`.
   - show loading, empty `[]`, success, and failure states.
4. **Open task details**
   - `GET /api/representative/tasks/{taskId}`
   - display customer and assigned medicines.
5. **Generate and persist idempotency key**
   - generate once before the start mutation.
   - persist key and exact task/request data locally.
   - send `Idempotency-Key`.
6. **Start visit**
   - `POST /api/representative/tasks/{taskId}/visits/start`
   - send rounded six-decimal latitude/longitude and two-decimal accuracy.
   - handle `422 GPS_ACCURACY_EXCEEDED` as "move to a better GPS signal" and do not retry until accuracy improves.
   - handle `422 CUSTOMER_DISTANCE_EXCEEDED` as location mismatch; do not manufacture a distance.
   - if timed out or network fails, retry with the same key and original body.
   - handle `409 ACTIVE_VISIT_EXISTS` by loading the active visit.
   - handle `409 TASK_VISIT_ALREADY_EXISTS` by loading task/active visit and not creating a duplicate.
7. **Load active visit**
   - `GET /api/representative/visits/active`
   - JSON `null` means no active visit.
   - otherwise show frozen visit medicines and customer snapshot.
8. **Submit report or abandon**
   - report: generate/persist a separate idempotency key, then `POST /api/representative/visits/{visitId}/reports`
   - send summary/notes/nextStep only.
   - abandon: `POST /api/representative/visits/{visitId}/abandon` with reason.
9. **Handle revision**
   - after the admin requests revision, the existing report status becomes `RevisionRequested`.
   - submit a new report to the same visit with a new idempotency key.
   - the new version number will be previous version + 1.
10. **Handle expired JWT**
   - on `401 UNAUTHENTICATED`, remove/replace the saved token and send the user to login.
   - do not call a refresh endpoint; none exists.

## 10. CompanyAdmin workflow

1. **Login**
   - `POST /api/auth/login`
   - save token and verify role `CompanyAdmin`.
2. **Load profile**
   - `GET /api/me`
   - confirm `role=CompanyAdmin`, `isActive=true`, and a non-null company ID. The app may display company ID but must not send it.
3. **Manage representatives**
   - create: `POST /api/company-admin/representatives`
   - update: `PUT /api/company-admin/representatives/{userId}`
   - deactivate: `POST /api/company-admin/representatives/{userId}/deactivate`
   - cannot deactivate a representative with an active visit.
   - no representative list endpoint exists.
4. **Manage medicines**
   - list: `GET /api/company-admin/medicines`
   - create: `POST /api/company-admin/medicines`
   - update: `PUT /api/company-admin/medicines/{medicineId}`
   - deactivate: `POST /api/company-admin/medicines/{medicineId}/deactivate`
5. **Manage representative medicine assignments**
   - list: `GET /api/company-admin/representatives/{representativeId}/medicines`
   - assign: `POST /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`
   - remove: `DELETE /api/company-admin/representatives/{representativeId}/medicines/{medicineId}`
6. **Manage clients**
   - create: `POST /api/company-admin/clients`
   - update: `PUT /api/company-admin/clients/{clientId}`
   - update location: `PUT /api/company-admin/clients/{clientId}/location`
   - deactivate: `POST /api/company-admin/clients/{clientId}/deactivate`
   - no client list endpoint exists.
7. **Manage tasks**
   - list: `GET /api/company-admin/tasks`
   - detail: `GET /api/company-admin/tasks/{taskId}`
   - create: `POST /api/company-admin/tasks` with representative ID, client ID, scheduled date, medicine ID array
   - update: `PUT /api/company-admin/tasks/{taskId}` with the complete request fields
   - cancel: `POST /api/company-admin/tasks/{taskId}/cancel` with reason
8. **Review reports**
   - list: `GET /api/company-admin/reports/pending`
   - approve: `POST /api/company-admin/reports/{reportId}/approve` with score 1–5 and optional comment
   - revise: `POST /api/company-admin/reports/{reportId}/request-revision` with reason
   - only the latest pending report for a completed visit is reviewable.

## 11. Flutter implementation checklist

- Configure HTTPS base URL and 30-second/unverified timeout policy in `UNVERIFIED` deployment settings.
- Add `Authorization: Bearer <accessToken>` to protected calls.
- Store token and expiry locally; clear and re-login at 401.
- Treat login 401 as invalid credentials or blocked account; do not expose which account-state case occurred.
- Parse `ApiErrorResponse.code` and `message`.
- Parse login invalid credentials by `message`.
- Parse framework `400` as `ValidationProblemDetails` using a tolerant parser.
- Send JSON property names exactly as camelCase.
- Send DateOnly as `YYYY-MM-DD`.
- Send UTC timestamps only as returned/server-generated values.
- Use double/decimal safely: serialize JSON numbers; round client and GPS coordinates per server rules.
- Display loading, empty, success, and failure states:
  - list empty = `[]`
  - active visit empty = `null`
  - mutation 204 = no body
- For `422` GPS/distance errors, show the correct location/accuracy remediation rather than retrying unchanged.
- Persist idempotency keys per logical start/report submission and retry the same key after network uncertainty.
- Never retry a key with changed coordinates/body values.
- Never send CompanyId.
- Handle active-visit conflict before starting another visit.
- For revision, load the new report submission context and create a new key/version.
- Do not implement refresh tokens or rotation.

## 12. Known limitations and explicitly unverified behavior

### UNVERIFIED items

- Production/development public base URL and deployment certificate configuration.
- Exact runtime `ValidationProblemDetails` JSON shape for login/model binding.
- Exact runtime JSON rendering of null fields and UTC timestamp suffixes beyond default serializer conventions.
- Runtime Identity password description strings.
- Runtime behavior of timezone IDs across operating-system configurations.
- Runtime JWT claim type serialization and exact compact JWS string format beyond source-issued JWT configuration.
- Runtime 401 behavior for malformed/missing bearer tokens beyond the configured JWT challenge.

### Known source limitations

- No representative list endpoint.
- No client list endpoint.
- No refresh-token endpoint.
- No weather endpoint is relevant to Flutter despite `WeatherForecastController.cs` existing.
- The repository does not configure custom JSON null handling or custom exception middleware.
- The old handoff is not used as a source for this document.
