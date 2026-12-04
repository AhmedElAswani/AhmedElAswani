using System.Data;
using System.Globalization;
using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MediTrack.Api.Controllers;

[ApiController]
[Route("api/company-admin/reports")]
[Authorize(Policy = "CompanyAdmin")]
public sealed class CompanyAdminReportsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<CompanyAdminReportsController> _logger;

    public CompanyAdminReportsController(
        ApplicationDbContext context,
        ILogger<CompanyAdminReportsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet("pending")]
    [Microsoft.AspNetCore.Http.EndpointSummary("List pending visit reports for the company")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(IReadOnlyList<PendingReportItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPendingReports()
    {
        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var reports = await (
            from report in _context.VisitReports.AsNoTracking()
            join visit in _context.Visits.AsNoTracking()
                on new { report.CompanyId, VisitId = report.VisitId }
                equals new { visit.CompanyId, VisitId = visit.Id }
            join customer in _context.Customers.AsNoTracking()
                on new { visit.CompanyId, CustomerId = visit.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.Id }
            join representativeProfile in _context.Representatives.AsNoTracking()
                on new { visit.CompanyId, UserId = visit.RepresentativeId }
                equals new { representativeProfile.CompanyId, representativeProfile.UserId }
            join representative in _context.Users.AsNoTracking()
                on representativeProfile.UserId equals representative.Id
            join task in _context.Tasks.AsNoTracking()
                on new { visit.CompanyId, TaskId = visit.TaskId }
                equals new { task.CompanyId, TaskId = task.Id }
                into taskJoin
            from task in taskJoin.DefaultIfEmpty()
            where report.CompanyId == admin.CompanyId
                && representative.CompanyId == admin.CompanyId
                && representative.Role == "Representative"
                && representativeProfile.Role == "Representative"
                && report.SubmittedByUserId == visit.RepresentativeId
                && report.Status == "PendingReview"
            orderby report.SubmittedAtUtc, report.Id
            select new PendingReportItem(
                report.Id,
                report.VersionNumber,
                report.Status,
                report.SubmittedAtUtc,
                visit.Id,
                task == null ? null : (DateOnly?)task.ScheduledDate,
                report.Summary,
                report.Notes,
                report.NextStep,
                new PendingReportCustomer(
                    customer.Id,
                    customer.Name,
                    customer.Address),
                new PendingReportRepresentative(
                    representative.FullName)))
            .ToListAsync();

        return Ok(reports);
    }

    [HttpGet]
    [Microsoft.AspNetCore.Http.EndpointSummary("List submitted visit reports for the company")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetReports()
    {
        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var reports = await (
            from report in _context.VisitReports.AsNoTracking()
            join visit in _context.Visits.AsNoTracking()
                on new { report.CompanyId, VisitId = report.VisitId }
                equals new { visit.CompanyId, VisitId = visit.Id }
            join customer in _context.Customers.AsNoTracking()
                on new { visit.CompanyId, CustomerId = visit.CustomerId }
                equals new { customer.CompanyId, CustomerId = customer.Id }
            join representativeProfile in _context.Representatives.AsNoTracking()
                on new { visit.CompanyId, UserId = visit.RepresentativeId }
                equals new { representativeProfile.CompanyId, representativeProfile.UserId }
            join representative in _context.Users.AsNoTracking()
                on representativeProfile.UserId equals representative.Id
            join task in _context.Tasks.AsNoTracking()
                on new { visit.CompanyId, TaskId = visit.TaskId }
                equals new { task.CompanyId, TaskId = task.Id }
                into taskJoin
            from task in taskJoin.DefaultIfEmpty()
            where report.CompanyId == admin.CompanyId
                && visit.CompanyId == admin.CompanyId
                && customer.CompanyId == admin.CompanyId
                && representative.CompanyId == admin.CompanyId
                && representative.Role == "Representative"
                && representativeProfile.Role == "Representative"
                && report.SubmittedByUserId == visit.RepresentativeId
            orderby report.SubmittedAtUtc descending, report.Id descending
            select new
            {
                Report = report,
                Visit = visit,
                ScheduledDate = task == null ? null : (DateOnly?)task.ScheduledDate,
                CustomerName = customer.Name,
                CustomerAddress = customer.Address,
                RepresentativeName = representative.FullName
            })
            .ToListAsync();

        var visitIds = reports.Select(item => item.Visit.Id).Distinct().ToArray();
        var medicines = await _context.VisitMedicines
            .AsNoTracking()
            .Where(item =>
                item.CompanyId == admin.CompanyId
                && visitIds.Contains(item.VisitId))
            .OrderBy(item => item.VisitId)
            .ThenBy(item => item.MedicineId)
            .Select(item => new
            {
                item.VisitId,
                item.MedicineId,
                item.MedicineName,
                item.Strength,
                item.DosageForm,
                item.Description
            })
            .ToListAsync();
        var evaluations = await _context.Evaluations
            .AsNoTracking()
            .Where(item =>
                item.CompanyId == admin.CompanyId
                && visitIds.Contains(item.VisitId))
            .ToDictionaryAsync(item => item.VisitId);

        return Ok(reports.Select(item =>
        {
            evaluations.TryGetValue(item.Visit.Id, out var evaluation);
            return new
            {
                reportId = item.Report.Id,
                versionNumber = item.Report.VersionNumber,
                status = item.Report.Status,
                submittedAtUtc = item.Report.SubmittedAtUtc,
                visitId = item.Visit.Id,
                visitStartedAtUtc = item.Visit.StartedAtUtc,
                scheduledDate = item.ScheduledDate?.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture),
                summary = item.Report.Summary,
                notes = item.Report.Notes,
                nextStep = item.Report.NextStep,
                reviewedAtUtc = item.Report.ReviewedAtUtc,
                reviewComment = item.Report.ReviewComment,
                evaluationId = evaluation?.Id,
                evaluationScore = evaluation?.Score,
                evaluationComment = evaluation?.Comment,
                customer = new
                {
                    name = item.CustomerName,
                    address = item.CustomerAddress
                },
                representative = new { fullName = item.RepresentativeName },
                medicines = medicines
                    .Where(medicine => medicine.VisitId == item.Visit.Id)
                    .Select(medicine => new
                    {
                        medicineId = medicine.MedicineId,
                        name = medicine.MedicineName,
                        strength = medicine.Strength,
                        dosageForm = medicine.DosageForm,
                        description = medicine.Description
                    })
            };
        }));
    }

    [HttpPost("{reportId:int}/approve")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminReportReviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ApproveReport(
        int reportId,
        [FromBody] ApproveVisitReportRequest? request)
    {
        if (reportId <= 0)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REPORT_ID",
                "Report ID must be a positive integer."));
        }

        if (request == null || request.Score < 1 || request.Score > 5)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_EVALUATION_SCORE",
                "Evaluation score must be between 1 and 5."));
        }

        var comment = NormalizeOptionalText(request.Comment);
        if (comment?.Length > 1000)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_EVALUATION_COMMENT",
                "Evaluation comment must be at most 1000 characters."));
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        return await ReviewReportAsync(
            reportId,
            admin,
            "Approved",
            reviewComment: null,
            score: (byte)request.Score,
            evaluationComment: comment);
    }

    [HttpPost("{reportId:int}/request-revision")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminReportReviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RequestRevision(
        int reportId,
        [FromBody] RequestVisitReportRevisionRequest? request)
    {
        if (reportId <= 0)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REPORT_ID",
                "Report ID must be a positive integer."));
        }

        var reason = request?.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
        {
            return BadRequest(new ApiErrorResponse(
                "INVALID_REVISION_REASON",
                "A non-empty revision reason of at most 1000 characters is required."));
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        return await ReviewReportAsync(
            reportId,
            admin,
            "RevisionRequested",
            reviewComment: reason,
            score: null,
            evaluationComment: null);
    }

    private async Task<IActionResult> ReviewReportAsync(
        int reportId,
        CompanyAdminIdentity admin,
        string status,
        string? reviewComment,
        byte? score,
        string? evaluationComment)
    {
        var visitId = await _context.VisitReports
            .AsNoTracking()
            .Where(report =>
                report.Id == reportId
                && report.CompanyId == admin.CompanyId)
            .Select(report => (int?)report.VisitId)
            .SingleOrDefaultAsync();
        if (!visitId.HasValue)
        {
            return ReportNotFound();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted);
        try
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                SELECT 1
                FROM "Visits"
                WHERE "Id" = {visitId.Value}
                  AND "CompanyId" = {admin.CompanyId}
                FOR UPDATE
                """);

            var visit = await _context.Visits.SingleOrDefaultAsync(candidate =>
                candidate.Id == visitId.Value
                && candidate.CompanyId == admin.CompanyId);
            if (visit == null)
            {
                return ReportNotFound();
            }

            var latestReport = await _context.VisitReports
                .Where(candidate =>
                    candidate.CompanyId == admin.CompanyId
                    && candidate.VisitId == visit.Id)
                .OrderByDescending(candidate => candidate.VersionNumber)
                .FirstOrDefaultAsync();

            if (latestReport == null || latestReport.Id != reportId)
            {
                return ReportNotReviewable();
            }

            if (visit.Status != "Completed" || latestReport.Status != "PendingReview")
            {
                return ReportNotReviewable();
            }

            var reviewedAtUtc = DateTime.UtcNow;
            latestReport.Status = status;
            latestReport.ReviewedByUserId = admin.UserId;
            latestReport.ReviewedAtUtc = reviewedAtUtc;
            latestReport.ReviewComment = reviewComment;

            Evaluation? evaluation = null;
            if (score.HasValue)
            {
                evaluation = new Evaluation
                {
                    CompanyId = admin.CompanyId,
                    VisitId = visit.Id,
                    EvaluatorUserId = admin.UserId,
                    Score = score.Value,
                    Comment = evaluationComment,
                    CreatedAtUtc = reviewedAtUtc
                };
                _context.Evaluations.Add(evaluation);
            }

            _context.AuditLogs.Add(new AuditLog
            {
                CompanyId = admin.CompanyId,
                ActorUserId = admin.UserId,
                Action = status == "Approved"
                    ? "VisitReportApproved"
                    : "VisitReportRevisionRequested",
                EntityType = "VisitReport",
                EntityId = latestReport.Id.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                Details = CreateAuditDetails(
                    visit.Id,
                    latestReport.VersionNumber,
                    status,
                    score,
                    evaluationComment,
                    reviewComment),
                OccurredAtUtc = reviewedAtUtc
            });

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new CompanyAdminReportReviewResponse(
                latestReport.Id,
                visit.Id,
                latestReport.VersionNumber,
                latestReport.Status,
                reviewedAtUtc,
                latestReport.ReviewComment,
                evaluation?.Id,
                evaluation?.Score,
                evaluation?.Comment));
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return ReportStateConflict();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            var postgresException = FindPostgresException(exception);
            _context.ChangeTracker.Clear();

            if (postgresException?.SqlState == PostgresErrorCodes.UniqueViolation
                && (postgresException.ConstraintName
                    == "IX_Evaluations_CompanyId_VisitId"
                    || postgresException.ConstraintName
                    == "IX_VisitReports_CompanyId_VisitId_Approved"))
            {
                return ReportStateConflict();
            }

            _logger.LogError(
                exception,
                "Failed to review report {ReportId}.",
                reportId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new ApiErrorResponse(
                    "REPORT_REVIEW_FAILED",
                    "The report review could not be completed."));
        }
    }

    private async Task<ActionResult<CompanyAdminIdentity>> GetCompanyAdminAsync()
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
        if (user == null)
        {
            return Unauthorized(new ApiErrorResponse(
                "UNAUTHENTICATED",
                "Authentication is required."));
        }

        if (!user.IsActive)
        {
            return Unauthorized(new ApiErrorResponse(
                "INACTIVE_USER",
                "The authenticated user is inactive."));
        }

        if (user.Role != "CompanyAdmin")
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiErrorResponse(
                    "FORBIDDEN",
                    "A CompanyAdmin account is required."));
        }

        if (!user.CompanyId.HasValue)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiErrorResponse(
                    "COMPANY_ADMIN_COMPANY_REQUIRED",
                    "The CompanyAdmin must belong to a company."));
        }

        var company = await _context.Companies
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == user.CompanyId.Value);
        if (company == null || !company.IsActive)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new ApiErrorResponse(
                    "INACTIVE_COMPANY",
                    "The CompanyAdmin company is not active."));
        }

        return new CompanyAdminIdentity(user.Id, company.Id);
    }

    private static string CreateAuditDetails(
        int visitId,
        int versionNumber,
        string status,
        byte? score,
        string? evaluationComment,
        string? reviewComment) =>
        status == "Approved"
            ? $"VisitId={visitId};Version={versionNumber};Score={score};Comment={evaluationComment}"
            : $"VisitId={visitId};Version={versionNumber};Reason={reviewComment}";

    private static string? NormalizeOptionalText(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is PostgresException postgresException)
            {
                return postgresException;
            }
        }

        return null;
    }

    private static NotFoundObjectResult ReportNotFound() =>
        new(new ApiErrorResponse(
            "REPORT_NOT_FOUND",
            "Report was not found."));

    private static ConflictObjectResult ReportNotReviewable() =>
        new(new ApiErrorResponse(
            "REPORT_NOT_REVIEWABLE",
            "Only the latest PendingReview report for a completed visit can be reviewed."));

    private static ConflictObjectResult ReportStateConflict() =>
        new(new ApiErrorResponse(
            "REPORT_STATE_CONFLICT",
            "The report state changed or an evaluation already exists."));

    private sealed record CompanyAdminIdentity(string UserId, int CompanyId);
}
