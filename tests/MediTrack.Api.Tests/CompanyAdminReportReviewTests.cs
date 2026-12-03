using System.Collections.Concurrent;
using System.Data.Common;
using System.Runtime.ExceptionServices;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Contracts.Representative;
using MediTrack.Api.Controllers;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;
using Task = System.Threading.Tasks.Task;

namespace MediTrack.Api.Tests;

public sealed class CompanyAdminReportReviewTests
{
    [Fact]
    public async Task ActiveAdminListsOnlyCompanyPendingReportsOldestFirstWithReviewContext()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await scenario.SetCustomerAddressAsync("10 Example Street");
        var anchor = new DateTime(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);

        var newestVisitId = await scenario.CreateCompletedVisitAsync();
        var newestReportId = await scenario.CreateReviewReportAsync(
            newestVisitId,
            1,
            "PendingReview",
            anchor.AddHours(2));

        var nonPendingVisitId = await scenario.CreateCompletedVisitAsync(
            representativeId: scenario.SecondaryRepresentativeId);
        var nonPendingReportId = await scenario.CreateReviewReportAsync(
            nonPendingVisitId,
            1,
            "RevisionRequested",
            anchor.AddHours(-2),
            "This older report is not pending.");

        var tieReportIds = await scenario.ReserveReviewReportIdsAsync(2);
        var higherTieVisitId = await scenario.CreateCompletedVisitAsync();
        var higherTieReportId = await scenario.CreateReviewReportAsync(
            higherTieVisitId,
            1,
            "PendingReview",
            anchor,
            reportId: tieReportIds[1]);
        var lowerTieVisitId = await scenario.CreateCompletedVisitAsync(
            representativeId: scenario.SecondaryRepresentativeId);
        var lowerTieReportId = await scenario.CreateReviewReportAsync(
            lowerTieVisitId,
            1,
            "PendingReview",
            anchor,
            reportId: tieReportIds[0]);

        var oldestVisitId = await scenario.CreateCompletedVisitAsync();
        var oldestReportId = await scenario.CreateReviewReportAsync(
            oldestVisitId,
            1,
            "PendingReview",
            anchor.AddHours(-1));
        var foreignReportId = await scenario.CreateForeignCompanyPendingReportAsync();

        var result = Assert.IsType<OkObjectResult>(await scenario.GetPendingReportsAsync());
        var reports = Assert.IsAssignableFrom<IReadOnlyList<PendingReportItem>>(result.Value);

        Assert.Equal(
            new[] { oldestReportId, lowerTieReportId, higherTieReportId, newestReportId },
            reports.Select(report => report.ReportId));
        Assert.Equal(
            new[] { oldestVisitId, lowerTieVisitId, higherTieVisitId, newestVisitId },
            reports.Select(report => report.VisitId));
        Assert.Equal(
            new[] { anchor.AddHours(-1), anchor, anchor, anchor.AddHours(2) },
            reports.Select(report => report.SubmittedAtUtc));
        Assert.True(lowerTieReportId < higherTieReportId);
        Assert.All(reports, report =>
        {
            Assert.Equal(1, report.VersionNumber);
            Assert.Equal("PendingReview", report.Status);
            Assert.Equal("Review test report version 1", report.Summary);
            Assert.Equal("Review test notes", report.Notes);
            Assert.Equal(scenario.CustomerId, report.Customer.Id);
            Assert.Equal("10 Example Street", report.Customer.Address);
            Assert.Equal("Visit start test user", report.Representative.FullName);
            Assert.Equal(scenario.ScheduledDate, report.ScheduledDate);
        });
        Assert.DoesNotContain(reports, report => report.ReportId == nonPendingReportId);
        Assert.DoesNotContain(reports, report => report.ReportId == foreignReportId);
    }

    [Fact]
    public async Task InactiveAdminIsRejected()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await scenario.SetUserActiveAsync(scenario.CreatorId, false);

        var result = await scenario.GetPendingReportsAsync();

        AssertUnauthorized(result, "INACTIVE_USER");
    }

    [Fact]
    public async Task InactiveCompanyIsRejected()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await scenario.SetCompanyActiveAsync(false);

        var result = await scenario.GetPendingReportsAsync();

        AssertForbidden(result, "INACTIVE_COMPANY");
    }

    [Fact]
    public async Task RepresentativeCannotUseCompanyAdminReviewOperations()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var result = await scenario.GetPendingReportsAsync(
            scenario.RepresentativeId,
            "Representative");

        AssertForbidden(result, "FORBIDDEN");
    }

    [Fact]
    public async Task ForeignCompanyReportIsNotAccessibleForReview()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var foreignReportId = await scenario.CreateForeignCompanyPendingReportAsync();

        var result = await scenario.ApproveVisitReportAsync(
            foreignReportId,
            new ApproveVisitReportRequest(4, null));

        AssertNotFound(result, "REPORT_NOT_FOUND");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task ApprovalRejectsScoresOutsideOneThroughFive(int score)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, _) = await CreatePendingReportAsync(scenario);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(score, null));

        AssertBadRequest(result, "INVALID_EVALUATION_SCORE");
    }

    [Fact]
    public async Task ApprovalRejectsOverlengthComment()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, _) = await CreatePendingReportAsync(scenario);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(5, new string('c', 1001)));

        AssertBadRequest(result, "INVALID_EVALUATION_COMMENT");
    }

    [Fact]
    public async Task ApprovalCreatesEvaluationAuditAndFinalReportAtomically()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, visitId) = await CreatePendingReportAsync(scenario);
        var completedAtUtc = await scenario.GetVisitCompletedAtUtcAsync(visitId);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(5, "  Excellent follow-up.  "));

        var response = AssertReviewOk(result);
        Assert.Equal(reportId, response.ReportId);
        Assert.Equal(visitId, response.VisitId);
        Assert.Equal(1, response.VersionNumber);
        Assert.Equal("Approved", response.Status);
        Assert.Null(response.ReviewComment);
        Assert.Equal((byte)5, response.EvaluationScore);
        Assert.Equal("Excellent follow-up.", response.EvaluationComment);
        Assert.NotNull(response.EvaluationId);

        await using var db = scenario.CreateDbContext();
        var report = await db.VisitReports.SingleAsync(candidate => candidate.Id == reportId);
        var evaluation = await db.Evaluations.SingleAsync(candidate => candidate.VisitId == visitId);
        var audit = await db.AuditLogs.SingleAsync(candidate =>
            candidate.EntityType == "VisitReport"
            && candidate.EntityId == reportId.ToString());
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == visitId);

        Assert.Equal("Approved", report.Status);
        Assert.Equal(scenario.CreatorId, report.ReviewedByUserId);
        PostgreSqlTestAssertions.EqualTimestamp(response.ReviewedAtUtc, report.ReviewedAtUtc!.Value);
        Assert.Equal(scenario.CompanyId, evaluation.CompanyId);
        Assert.Equal(scenario.CreatorId, evaluation.EvaluatorUserId);
        Assert.Equal((byte)5, evaluation.Score);
        Assert.Equal("Excellent follow-up.", evaluation.Comment);
        Assert.Equal(response.EvaluationId, evaluation.Id);
        Assert.Equal(scenario.CompanyId, audit.CompanyId);
        Assert.Equal(scenario.CreatorId, audit.ActorUserId);
        Assert.Equal("VisitReportApproved", audit.Action);
        Assert.Contains("Version=1", audit.Details);
        Assert.Contains("Score=5", audit.Details);
        Assert.Contains("Excellent follow-up.", audit.Details);
        Assert.Equal("Completed", visit.Status);
        Assert.Equal(completedAtUtc, visit.CompletedAtUtc);
    }

    [Fact]
    public async Task BlankApprovalCommentIsStoredAsNull()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, visitId) = await CreatePendingReportAsync(scenario);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(3, " \t "));

        var response = AssertReviewOk(result);
        Assert.Null(response.EvaluationComment);
        await using var db = scenario.CreateDbContext();
        Assert.Null((await db.Evaluations.SingleAsync(
            candidate => candidate.VisitId == visitId)).Comment);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t ")]
    public async Task RevisionRejectsMissingOrBlankReason(string? reason)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, _) = await CreatePendingReportAsync(scenario);

        var result = await scenario.RequestVisitReportRevisionAsync(
            reportId,
            new RequestVisitReportRevisionRequest(reason));

        AssertBadRequest(result, "INVALID_REVISION_REASON");
    }

    [Fact]
    public async Task RevisionRejectsOverlengthReason()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, _) = await CreatePendingReportAsync(scenario);

        var result = await scenario.RequestVisitReportRevisionAsync(
            reportId,
            new RequestVisitReportRevisionRequest(new string('r', 1001)));

        AssertBadRequest(result, "INVALID_REVISION_REASON");
    }

    [Fact]
    public async Task RevisionRequestStoresReasonAndAuditWithoutEvaluation()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, visitId) = await CreatePendingReportAsync(scenario);
        var completedAtUtc = await scenario.GetVisitCompletedAtUtcAsync(visitId);

        var result = await scenario.RequestVisitReportRevisionAsync(
            reportId,
            new RequestVisitReportRevisionRequest("  Add the customer response.  "));

        var response = AssertReviewOk(result);
        Assert.Equal("RevisionRequested", response.Status);
        Assert.Equal("Add the customer response.", response.ReviewComment);
        Assert.Null(response.EvaluationId);
        Assert.Null(response.EvaluationScore);

        await using var db = scenario.CreateDbContext();
        var report = await db.VisitReports.SingleAsync(candidate => candidate.Id == reportId);
        var audit = await db.AuditLogs.SingleAsync(candidate =>
            candidate.EntityType == "VisitReport"
            && candidate.EntityId == reportId.ToString());
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == visitId);

        Assert.Equal("RevisionRequested", report.Status);
        Assert.Equal(scenario.CreatorId, report.ReviewedByUserId);
        PostgreSqlTestAssertions.EqualTimestamp(response.ReviewedAtUtc, report.ReviewedAtUtc!.Value);
        Assert.Equal("Add the customer response.", report.ReviewComment);
        Assert.Empty(await db.Evaluations.Where(candidate => candidate.VisitId == visitId).ToListAsync());
        Assert.Equal(scenario.CompanyId, audit.CompanyId);
        Assert.Equal(scenario.CreatorId, audit.ActorUserId);
        Assert.Equal("VisitReportRevisionRequested", audit.Action);
        Assert.Contains("Version=1", audit.Details);
        Assert.Contains("Add the customer response.", audit.Details);
        Assert.Equal("Completed", visit.Status);
        Assert.Equal(completedAtUtc, visit.CompletedAtUtc);
    }

    [Fact]
    public async Task OnlyLatestPendingReportCanBeReviewed()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var visitId = await scenario.CreateCompletedVisitAsync();
        var oldReportId = await scenario.CreateReviewReportAsync(
            visitId,
            1,
            "RevisionRequested",
            DateTime.UtcNow.AddHours(-2),
            "Please revise.");
        var latestReportId = await scenario.CreateReviewReportAsync(
            visitId,
            2,
            "PendingReview",
            DateTime.UtcNow.AddHours(-1));

        var oldResult = await scenario.ApproveVisitReportAsync(
            oldReportId,
            new ApproveVisitReportRequest(4, null));
        var latestResult = await scenario.RequestVisitReportRevisionAsync(
            latestReportId,
            new RequestVisitReportRevisionRequest("One more detail."));

        AssertConflict(oldResult, "REPORT_NOT_REVIEWABLE");
        Assert.Equal("RevisionRequested", AssertReviewOk(latestResult).Status);
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("RevisionRequested")]
    public async Task NonPendingLatestReportCannotBeReviewedAgain(string status)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var visitId = await scenario.CreateCompletedVisitAsync();
        var reportId = await scenario.CreateReviewReportAsync(
            visitId,
            1,
            status,
            DateTime.UtcNow.AddHours(-1),
            status == "RevisionRequested" ? "Needs revision." : null);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(4, null));

        AssertConflict(result, "REPORT_NOT_REVIEWABLE");
        await using var db = scenario.CreateDbContext();
        Assert.Empty(await db.Evaluations.Where(candidate => candidate.VisitId == visitId).ToListAsync());
    }

    [Fact]
    public async Task AuditSaveFailureRollsBackReportAndEvaluation()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, visitId) = await CreatePendingReportAsync(scenario);

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(5, "No partial write."),
            new FailAuditSaveInterceptor());

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status500InternalServerError, error.StatusCode);
        await using var db = scenario.CreateDbContext();
        var report = await db.VisitReports.SingleAsync(candidate => candidate.Id == reportId);
        Assert.Equal("PendingReview", report.Status);
        Assert.Null(report.ReviewedByUserId);
        Assert.Null(report.ReviewedAtUtc);
        Assert.Empty(await db.Evaluations.Where(candidate => candidate.VisitId == visitId).ToListAsync());
        Assert.Empty(await db.AuditLogs.Where(candidate =>
            candidate.EntityType == "VisitReport"
            && candidate.EntityId == reportId.ToString()).ToListAsync());
    }

    [Fact]
    public async Task ConcurrentApprovalAndRepresentativeSubmissionSerializeOnVisit()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var (reportId, visitId) = await CreatePendingReportAsync(scenario);
        var lockBarrier = new VisitLockBarrierInterceptor();
        var approvalTask = scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(5, null),
            lockBarrier);
        Task<IActionResult>? submissionTask = null;
        Exception? synchronizationFailure = null;
        Exception? operationFailure = null;

        try
        {
            using var synchronizationTimeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(10));
            var reviewerBackendPid = await lockBarrier.FirstVisitLockAcquired.Task
                .WaitAsync(synchronizationTimeout.Token);
            submissionTask = scenario.SubmitVisitReportAsync(
                visitId,
                new SubmitVisitReportRequest("Concurrent resubmission", null, null),
                "review-concurrent-submit",
                lockBarrier);
            var submitBackendPid = await lockBarrier.SecondVisitLockAttempted.Task
                .WaitAsync(synchronizationTimeout.Token);
            await scenario.WaitUntilBackendBlockedByAsync(
                submitBackendPid,
                reviewerBackendPid);
        }
        catch (Exception exception)
        {
            synchronizationFailure = exception;
        }
        finally
        {
            lockBarrier.ReleaseFirstVisitLock();

            var operations = submissionTask == null
                ? Task.WhenAll(approvalTask)
                : Task.WhenAll(approvalTask, submissionTask);
            try
            {
                await operations;
            }
            catch (Exception exception)
            {
                operationFailure = operations.Exception?.Flatten() ?? exception;
            }
        }

        var failures = new[]
            {
                synchronizationFailure,
                operationFailure
            }
            .Where(failure => failure != null)
            .Cast<Exception>()
            .ToArray();
        if (failures.Length == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }
        else if (failures.Length > 1)
        {
            throw new AggregateException(
                "The concurrency test failed and cleanup also reported errors.",
                failures);
        }

        var submissionResult = await submissionTask!;
        Assert.Equal("Approved", AssertReviewOk(await approvalTask).Status);
        AssertConflict(submissionResult, "REPORT_APPROVED_FINAL");
        await using var db = scenario.CreateDbContext();
        Assert.Equal(1, await db.VisitReports.CountAsync(candidate => candidate.VisitId == visitId));
        Assert.Equal(1, await db.Evaluations.CountAsync(candidate => candidate.VisitId == visitId));
        Assert.Equal(1, await db.AuditLogs.CountAsync(candidate =>
            candidate.EntityType == "VisitReport"
            && candidate.EntityId == reportId.ToString()));
        Assert.Empty(await db.IdempotencyKeys.Where(candidate =>
            candidate.UserId == scenario.RepresentativeId
            && candidate.Operation == "ReportSubmit").ToListAsync());
    }

    [Fact]
    public async Task PendingReportOnNonCompletedVisitCannotBeReviewed()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var visitId = await scenario.CreateInProgressVisitAsync();
        var reportId = await scenario.CreateReviewReportAsync(
            visitId,
            1,
            "PendingReview",
            DateTime.UtcNow.AddMinutes(-5));

        var result = await scenario.ApproveVisitReportAsync(
            reportId,
            new ApproveVisitReportRequest(4, null));

        AssertConflict(result, "REPORT_NOT_REVIEWABLE");
        await using var db = scenario.CreateDbContext();
        Assert.Equal("InProgress",
            (await db.Visits.SingleAsync(candidate => candidate.Id == visitId)).Status);
        Assert.Equal("PendingReview",
            (await db.VisitReports.SingleAsync(candidate => candidate.Id == reportId)).Status);
        Assert.Empty(await db.Evaluations.Where(candidate => candidate.VisitId == visitId).ToListAsync());
        Assert.Empty(await db.AuditLogs.Where(candidate =>
            candidate.EntityType == "VisitReport"
            && candidate.EntityId == reportId.ToString()).ToListAsync());
    }

    private static async Task<(int ReportId, int VisitId)> CreatePendingReportAsync(
        VisitStartScenario scenario)
    {
        var visitId = await scenario.CreateCompletedVisitAsync();
        var reportId = await scenario.CreateReviewReportAsync(
            visitId,
            1,
            "PendingReview",
            DateTime.UtcNow.AddMinutes(-5));
        return (reportId, visitId);
    }

    private static CompanyAdminReportReviewResponse AssertReviewOk(IActionResult result)
    {
        var response = Assert.IsType<OkObjectResult>(result);
        return Assert.IsType<CompanyAdminReportReviewResponse>(response.Value);
    }

    private static void AssertUnauthorized(IActionResult result, string code)
    {
        var response = Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal(code, Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    private static void AssertForbidden(IActionResult result, string code)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, response.StatusCode);
        Assert.Equal(code, Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    private static void AssertNotFound(IActionResult result, string code)
    {
        var response = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal(code, Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    private static void AssertBadRequest(IActionResult result, string code)
    {
        var response = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(code, Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    private static void AssertConflict(IActionResult result, string code)
    {
        var response = Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(code, Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    private sealed class FailAuditSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<AuditLog>().Any() == true)
            {
                throw new DbUpdateException(
                    "Injected failure after review changes were saved but before commit.");
            }

            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class VisitLockBarrierInterceptor : DbCommandInterceptor
    {
        private readonly ConcurrentDictionary<DbCommand, int> _lockCommands = new();
        private readonly TaskCompletionSource<int> _firstLockAcquired =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<int> _secondLockAttempted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseFirstLock =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _attemptCount;
        private int _firstBackendProcessId;

        public TaskCompletionSource<int> FirstVisitLockAcquired => _firstLockAcquired;

        public TaskCompletionSource<int> SecondVisitLockAttempted => _secondLockAttempted;

        public void ReleaseFirstVisitLock() => _releaseFirstLock.TrySetResult(true);

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (IsVisitLock(command.CommandText))
            {
                var attempt = Interlocked.Increment(ref _attemptCount);
                _lockCommands[command] = attempt;
                if (eventData.Connection is not NpgsqlConnection connection)
                {
                    throw new InvalidOperationException(
                        "Visit-lock test interception expected an Npgsql connection.");
                }

                if (attempt == 1)
                {
                    _firstBackendProcessId = connection.ProcessID;
                }
                else if (attempt == 2)
                {
                    _secondLockAttempted.TrySetResult(connection.ProcessID);
                }
            }

            return base.NonQueryExecutingAsync(
                command,
                eventData,
                result,
                cancellationToken);
        }

        public override async ValueTask<int> NonQueryExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            if (_lockCommands.TryGetValue(command, out var attempt) && attempt == 1)
            {
                _firstLockAcquired.TrySetResult(_firstBackendProcessId);
                await _releaseFirstLock.Task.WaitAsync(cancellationToken);
            }

            return await base.NonQueryExecutedAsync(
                command,
                eventData,
                result,
                cancellationToken);
        }

        private static bool IsVisitLock(string commandText) =>
            commandText.Contains("\"Visits\"", StringComparison.Ordinal)
            && commandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
    }
}
