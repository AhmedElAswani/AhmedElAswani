# Representative report history and performance

These endpoints require a valid JWT for an active `Representative` account in an active company. The server derives the representative and company from the authenticated user record; clients cannot choose an identity in the request.

## `GET /api/representative/reports`

Returns report versions submitted by the authenticated representative for visits assigned to that representative. Reports are ordered by `submittedAtUtc` descending, then `reportId` descending.

Query parameters:

- `page`: 1-based page number; defaults to `1`.
- `pageSize`: number of items from `1` to `100`; defaults to `20`.
- `status`: optional `PendingReview`, `Approved`, or `RevisionRequested`.
- `period`: optional `thisMonth`, calculated using the company's configured time zone.

The response contains `items`, `page`, `pageSize`, and `totalCount`. An empty result has an empty `items` array and `totalCount: 0`.

## `GET /api/representative/reports/{reportId}`

Returns details for a report only if it was submitted by the authenticated representative and its visit belongs to that representative. A missing or foreign report returns the same `404 REPORT_NOT_FOUND` response.

## `GET /api/representative/performance`

Query parameters `from` and `to` are optional together. If omitted, the range is the current company-local month to date. If supplied, both must be ISO `YYYY-MM-DD` dates; the interval is inclusive and may not exceed 366 calendar days.

Metrics are calculated from persisted records and scoped to the authenticated representative and company:

- `completedVisitCount`: visits whose status is `Completed` and whose `CompletedAtUtc` falls in the interval.
- `abandonedVisitCount`: visits whose status is `Abandoned` and whose `AbandonedAtUtc` falls in the interval.
- `submittedReportVersionCount`: submitted report versions in the interval, associated with visits assigned to the representative.
- `averageEvaluationScore`: arithmetic mean of recorded evaluation scores for the representative's visits, using the evaluation creation timestamp. It is `null` when no scores exist.
- `completedVisitRate`: completed visits divided by completed plus abandoned visits, as a percentage. It is `null` when there are no terminal visits in the interval.

Local calendar-day boundaries are converted to UTC with the company's configured time zone. In-progress visits and cancelled tasks are not treated as completed work.
