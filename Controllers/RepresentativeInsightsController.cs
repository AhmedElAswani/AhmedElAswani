using System.Globalization;
using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.Representative;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Controllers;

[ApiController]
[Route("api/representative")]
[Authorize(Policy = "Representative")]
public sealed class RepresentativeInsightsController : ControllerBase
{
    private const int DefaultPageSize = 20;
    private const int MaximumPageSize = 100;
    private readonly ApplicationDbContext _context;

    public RepresentativeInsightsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("reports")]
    [Microsoft.AspNetCore.Http.EndpointSummary("List the authenticated representative's submitted reports")]
    [Microsoft.AspNetCore.Http.EndpointDescription("Returns only reports submitted by the authenticated Representative for visits assigned to that Representative. Results are ordered newest first and paged. The optional period=thisMonth filter uses the company's configured time zone.")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(RepresentativeReportPageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReports(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] string? status = null,
        [FromQuery] string? period = null)
    {
        if (page < 1
            || pageSize < 1
            || pageSize > MaximumPageSize
            || page - 1 > int.MaxValue / pageSize)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_PAGINATION",
                $"Page must be positive with an addressable offset, and pageSize must be between 1 and {MaximumPageSize}."));
        }

        if (status is not null
            && status is not ("PendingReview" or "Approved" or "RevisionRequested"))
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REPORT_STATUS",
                "Status must be PendingReview, Approved, or RevisionRequested."));
        }

        if (period is not null && period != "thisMonth")
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REPORT_PERIOD",
                "Period must be thisMonth when supplied."));
        }

        var scopeResult = await GetRepresentativeScopeAsync();
        if (scopeResult.Value is not RepresentativeScope scope)
        {
            return scopeResult.Result!;
        }

        DateTime? periodStartUtc = null;
        DateTime? periodEndUtc = null;
        if (period == "thisMonth")
        {
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                scope.TimeZone);
            var localStart = new DateTime(
                localNow.Year,
                localNow.Month,
                1,
                0,
                0,
                0,
                DateTimeKind.Unspecified);
            var localEnd = localStart.AddMonths(1);
            periodStartUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, scope.TimeZone);
            periodEndUtc = TimeZoneInfo.ConvertTimeToUtc(localEnd, scope.TimeZone);
        }

        var reports = _context.VisitReports
            .AsNoTracking()
            .Join(
                _context.Visits.AsNoTracking(),
                report => new { report.CompanyId, VisitId = report.VisitId },
                visit => new { visit.CompanyId, VisitId = visit.Id },
                (report, visit) => new { Report = report, Visit = visit })
            .Join(
                _context.Customers.AsNoTracking(),
                item => new { item.Visit.CompanyId, CustomerId = item.Visit.CustomerId },
                customer => new { customer.CompanyId, CustomerId = customer.Id },
                (item, customer) => new
                {
                    item.Report,
                    item.Visit,
                    Customer = customer
                })
            .Where(item =>
                item.Report.CompanyId == scope.Representative.CompanyId
                && item.Report.SubmittedByUserId == scope.Representative.UserId
                && item.Visit.CompanyId == scope.Representative.CompanyId
                && item.Visit.RepresentativeId == scope.Representative.UserId);

        if (status is not null)
        {
            reports = reports.Where(item => item.Report.Status == status);
        }
        if (periodStartUtc.HasValue && periodEndUtc.HasValue)
        {
            reports = reports.Where(item =>
                item.Report.SubmittedAtUtc >= periodStartUtc.Value
                && item.Report.SubmittedAtUtc < periodEndUtc.Value);
        }

        var totalCount = await reports.CountAsync();
        var items = await reports
            .OrderByDescending(item => item.Report.SubmittedAtUtc)
            .ThenByDescending(item => item.Report.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new RepresentativeReportResponse(
                item.Report.Id,
                item.Visit.Id,
                item.Report.VersionNumber,
                item.Report.Summary,
                item.Report.Notes,
                item.Report.NextStep,
                item.Report.Status,
                item.Report.SubmittedAtUtc,
                item.Report.ReviewedAtUtc,
                item.Report.ReviewComment,
                item.Customer.Name,
                item.Visit.StartedAtUtc,
                item.Visit.CompletedAtUtc))
            .ToListAsync();

        return Ok(new RepresentativeReportPageResponse(
            items,
            page,
            pageSize,
            totalCount));
    }

    [HttpGet("reports/{reportId:int}")]
    [Microsoft.AspNetCore.Http.EndpointSummary("Get an authenticated representative's submitted report")]
    [Microsoft.AspNetCore.Http.EndpointDescription("Returns a report only when it was submitted by the authenticated Representative and belongs to one of that Representative's visits.")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(RepresentativeReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReport(int reportId)
    {
        if (reportId <= 0)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REPORT_ID",
                "Report ID must be a positive integer."));
        }

        var scopeResult = await GetRepresentativeScopeAsync();
        if (scopeResult.Value is not RepresentativeScope scope)
        {
            return scopeResult.Result!;
        }

        var report = await (
            from visitReport in _context.VisitReports.AsNoTracking()
            join visit in _context.Visits.AsNoTracking()
                on new { visitReport.CompanyId, VisitId = visitReport.VisitId }
                equals new { visit.CompanyId, VisitId = visit.Id }
            join customer in _context.Customers.AsNoTracking()
                on new { visit.CompanyId, CustomerId = visit.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.Id }
            where visitReport.Id == reportId
                && visitReport.CompanyId == scope.Representative.CompanyId
                && visitReport.SubmittedByUserId == scope.Representative.UserId
                && visit.CompanyId == scope.Representative.CompanyId
                && visit.RepresentativeId == scope.Representative.UserId
            select new RepresentativeReportResponse(
                visitReport.Id,
                visit.Id,
                visitReport.VersionNumber,
                visitReport.Summary,
                visitReport.Notes,
                visitReport.NextStep,
                visitReport.Status,
                visitReport.SubmittedAtUtc,
                visitReport.ReviewedAtUtc,
                visitReport.ReviewComment,
                customer.Name,
                visit.StartedAtUtc,
                visit.CompletedAtUtc))
            .SingleOrDefaultAsync();

        return report is null
            ? NotFound(new ApiErrorResponse(
                "REPORT_NOT_FOUND",
                "Report was not found."))
            : Ok(report);
    }

    [HttpGet("performance")]
    [Microsoft.AspNetCore.Http.EndpointSummary("Get persisted performance metrics for the authenticated representative")]
    [Microsoft.AspNetCore.Http.EndpointDescription("Date ranges are inclusive company-local calendar dates and must use YYYY-MM-DD. With no dates, returns the current company-local month to date. Completed and abandoned visits are counted by their respective terminal timestamps; report count includes submitted report versions; average evaluation score uses evaluations recorded in the interval; completed visit rate is completed divided by completed plus abandoned and is null when that denominator is zero.")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(RepresentativePerformanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPerformance(
        [FromQuery] string? from = null,
        [FromQuery] string? to = null)
    {
        var scopeResult = await GetRepresentativeScopeAsync();
        if (scopeResult.Value is not RepresentativeScope scope)
        {
            return scopeResult.Result!;
        }

        if ((from is null) != (to is null))
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_PERFORMANCE_RANGE",
                "Supply both from and to dates, or omit both."));
        }

        DateOnly fromDate;
        DateOnly toDate;
        if (from is null)
        {
            var localToday = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, scope.TimeZone));
            fromDate = new DateOnly(localToday.Year, localToday.Month, 1);
            toDate = localToday;
        }
        else if (!DateOnly.TryParseExact(
                     from,
                     "yyyy-MM-dd",
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.None,
                     out fromDate)
                 || !DateOnly.TryParseExact(
                     to,
                     "yyyy-MM-dd",
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.None,
                     out toDate))
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_PERFORMANCE_DATE",
                "Performance dates must use YYYY-MM-DD."));
        }

        var inclusiveDays = toDate.DayNumber - fromDate.DayNumber + 1;
        if (inclusiveDays < 1 || inclusiveDays > 366)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_PERFORMANCE_RANGE",
                "The date range must be ordered and no longer than 366 days."));
        }

        var localStart = DateTime.SpecifyKind(
            fromDate.ToDateTime(TimeOnly.MinValue),
            DateTimeKind.Unspecified);
        var localEnd = DateTime.SpecifyKind(
            toDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
            DateTimeKind.Unspecified);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, scope.TimeZone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(localEnd, scope.TimeZone);
        var companyId = scope.Representative.CompanyId;
        var representativeId = scope.Representative.UserId;

        var completedVisitCount = await _context.Visits
            .AsNoTracking()
            .CountAsync(visit =>
                visit.CompanyId == companyId
                && visit.RepresentativeId == representativeId
                && visit.Status == "Completed"
                && visit.CompletedAtUtc >= startUtc
                && visit.CompletedAtUtc < endUtc);

        var abandonedVisitCount = await _context.Visits
            .AsNoTracking()
            .CountAsync(visit =>
                visit.CompanyId == companyId
                && visit.RepresentativeId == representativeId
                && visit.Status == "Abandoned"
                && visit.AbandonedAtUtc >= startUtc
                && visit.AbandonedAtUtc < endUtc);

        var submittedReportVersionCount = await _context.VisitReports
            .AsNoTracking()
            .Where(report =>
                report.CompanyId == companyId
                && report.SubmittedByUserId == representativeId
                && report.SubmittedAtUtc >= startUtc
                && report.SubmittedAtUtc < endUtc)
            .Join(
                _context.Visits.AsNoTracking(),
                report => new { report.CompanyId, VisitId = report.VisitId },
                visit => new { visit.CompanyId, VisitId = visit.Id },
                (report, visit) => new { report, visit })
            .CountAsync(item => item.visit.RepresentativeId == representativeId);

        var evaluationScores = await _context.Evaluations
            .AsNoTracking()
            .Where(evaluation =>
                evaluation.CompanyId == companyId
                && evaluation.CreatedAtUtc >= startUtc
                && evaluation.CreatedAtUtc < endUtc)
            .Join(
                _context.Visits.AsNoTracking(),
                evaluation => new { evaluation.CompanyId, evaluation.VisitId },
                visit => new { visit.CompanyId, VisitId = visit.Id },
                (evaluation, visit) => new { Evaluation = evaluation, Visit = visit })
            .Where(item => item.Visit.RepresentativeId == representativeId)
            .Select(item => (int)item.Evaluation.Score)
            .ToListAsync();

        var completedAndAbandonedCount = completedVisitCount + abandonedVisitCount;
        var response = new RepresentativePerformanceResponse(
            fromDate,
            toDate,
            scope.TimeZone.Id,
            completedVisitCount,
            abandonedVisitCount,
            submittedReportVersionCount,
            evaluationScores.Count == 0
                ? null
                : Math.Round((decimal)evaluationScores.Average(), 2),
            completedAndAbandonedCount == 0
                ? null
                : Math.Round(
                    (decimal)completedVisitCount / completedAndAbandonedCount * 100,
                    2));

        return Ok(response);
    }

    private async Task<ActionResult<RepresentativeScope>> GetRepresentativeScopeAsync()
    {
        var userId = User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ApiErrorResponse(
                "UNAUTHENTICATED",
                "Authentication is required."));
        }

        var user = await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == userId);
        if (user is null || !user.IsActive)
        {
            return Unauthorized(new ApiErrorResponse(
                "INACTIVE_USER",
                "The authenticated user is inactive."));
        }
        if (user.Role != "Representative" || !user.CompanyId.HasValue)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new ApiErrorResponse(
                    "FORBIDDEN",
                    "A representative account is required."));
        }

        var company = await _context.Companies
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == user.CompanyId.Value);
        if (company is null || !company.IsActive)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new ApiErrorResponse(
                    "INACTIVE_COMPANY",
                    "The Representative company is not active."));
        }

        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(company.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(
                    "INVALID_COMPANY_TIME_ZONE",
                    "The representative company time zone is not configured correctly."));
        }
        catch (InvalidTimeZoneException)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(
                    "INVALID_COMPANY_TIME_ZONE",
                    "The representative company time zone is not configured correctly."));
        }

        var representative = await _context.Representatives
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate =>
                candidate.UserId == user.Id
                && candidate.CompanyId == user.CompanyId.Value
                && candidate.Role == "Representative");
        if (representative is null)
        {
            return NotFound(new ApiErrorResponse(
                "REPRESENTATIVE_NOT_FOUND",
                "Representative profile was not found."));
        }

        return new RepresentativeScope(representative, timeZone);
    }

    private sealed record RepresentativeScope(
        Representative Representative,
        TimeZoneInfo TimeZone);
}
