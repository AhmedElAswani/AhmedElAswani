using System.Security.Claims;
using MediTrack.Api.Contracts.Representative;
using MediTrack.Api.Controllers;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Task = System.Threading.Tasks.Task;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Tests;

public sealed class RepresentativeInsightsTests
{
    [Fact]
    public async Task ReportHistoryAndDetailsAreScopedToTheAuthenticatedRepresentative()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        int ownReportId;
        int otherReportId;
        await using (var db = scenario.CreateDbContext())
        {
            var now = DateTime.UtcNow;
            var ownVisit = await AddVisitAsync(
                db,
                scenario,
                scenario.RepresentativeId,
                scenario.TaskId,
                "Completed",
                now,
                now);
            ownReportId = await AddReportAsync(
                db,
                scenario,
                ownVisit,
                scenario.RepresentativeId,
                now);

            var otherTaskId = await AddTaskAsync(
                db,
                scenario,
                scenario.SecondaryRepresentativeId);
            var otherVisit = await AddVisitAsync(
                db,
                scenario,
                scenario.SecondaryRepresentativeId,
                otherTaskId,
                "Completed",
                now,
                now);
            otherReportId = await AddReportAsync(
                db,
                scenario,
                otherVisit,
                scenario.SecondaryRepresentativeId,
                now);
        }

        await using var queryDb = scenario.CreateDbContext();
        var controller = CreateController(queryDb, scenario.RepresentativeId);
        var page = Assert.IsType<OkObjectResult>(
            await controller.GetReports()).Value;
        var response = Assert.IsType<RepresentativeReportPageResponse>(page);

        var item = Assert.Single(response.Items);
        Assert.Equal(ownReportId, item.ReportId);
        Assert.Equal(1, response.TotalCount);
        Assert.IsType<NotFoundObjectResult>(
            await controller.GetReport(otherReportId));

        var details = Assert.IsType<OkObjectResult>(
            await controller.GetReport(ownReportId));
        Assert.Equal(
            ownReportId,
            Assert.IsType<RepresentativeReportResponse>(details.Value).ReportId);
    }

    [Fact]
    public async Task PerformanceUsesInclusiveCompanyLocalDatesAndExcludesOtherRepresentatives()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var dayStartUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var dayEndUtc = dayStartUtc.AddDays(1);
        await using (var db = scenario.CreateDbContext())
        {
            var includedCompleted = await AddVisitAsync(
                db,
                scenario,
                scenario.RepresentativeId,
                scenario.TaskId,
                "Completed",
                dayStartUtc.AddHours(-2),
                dayStartUtc);
            await AddReportAsync(
                db,
                scenario,
                includedCompleted,
                scenario.RepresentativeId,
                dayStartUtc);

            db.Evaluations.Add(new Evaluation
            {
                CompanyId = scenario.CompanyId,
                VisitId = includedCompleted.Id,
                EvaluatorUserId = scenario.CreatorId,
                Score = 4,
                CreatedAtUtc = dayStartUtc
            });

            var excludedCompletedTask = await AddTaskAsync(
                db,
                scenario,
                scenario.RepresentativeId);
            await AddVisitAsync(
                db,
                scenario,
                scenario.RepresentativeId,
                excludedCompletedTask,
                "Completed",
                dayEndUtc.AddHours(-1),
                dayEndUtc);

            var abandonedTask = await AddTaskAsync(
                db,
                scenario,
                scenario.RepresentativeId);
            await AddVisitAsync(
                db,
                scenario,
                scenario.RepresentativeId,
                abandonedTask,
                "Abandoned",
                dayStartUtc,
                dayStartUtc.AddHours(3));

            var otherTask = await AddTaskAsync(
                db,
                scenario,
                scenario.SecondaryRepresentativeId);
            await AddVisitAsync(
                db,
                scenario,
                scenario.SecondaryRepresentativeId,
                otherTask,
                "Completed",
                dayStartUtc,
                dayStartUtc.AddHours(4));

            await db.SaveChangesAsync();
        }

        await using var queryDb = scenario.CreateDbContext();
        var controller = CreateController(queryDb, scenario.RepresentativeId);
        var result = Assert.IsType<OkObjectResult>(
            await controller.GetPerformance("2025-01-01", "2025-01-01"));
        var response = Assert.IsType<RepresentativePerformanceResponse>(
            result.Value);

        Assert.Equal(1, response.CompletedVisitCount);
        Assert.Equal(1, response.AbandonedVisitCount);
        Assert.Equal(1, response.SubmittedReportVersionCount);
        Assert.Equal(4m, response.AverageEvaluationScore);
        Assert.Equal(50m, response.CompletedVisitRate);
        Assert.Equal("UTC", response.TimeZoneId);
    }

    [Fact]
    public async Task EmptyHistoryAndPerformanceReturnEmptyValues()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.RepresentativeId);

        var history = Assert.IsType<RepresentativeReportPageResponse>(
            Assert.IsType<OkObjectResult>(
                await controller.GetReports()).Value);
        Assert.Empty(history.Items);
        Assert.Equal(0, history.TotalCount);

        var performance = Assert.IsType<RepresentativePerformanceResponse>(
            Assert.IsType<OkObjectResult>(
                await controller.GetPerformance("2025-01-01", "2025-01-01"))
            .Value);
        Assert.Equal(0, performance.CompletedVisitCount);
        Assert.Equal(0, performance.AbandonedVisitCount);
        Assert.Equal(0, performance.SubmittedReportVersionCount);
        Assert.Null(performance.AverageEvaluationScore);
        Assert.Null(performance.CompletedVisitRate);
    }

    [Fact]
    public async Task PerformanceRejectsPartialOrInvalidDateRanges()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.RepresentativeId);

        Assert.IsType<BadRequestObjectResult>(
            await controller.GetPerformance("2025-01-01", null));
        Assert.IsType<BadRequestObjectResult>(
            await controller.GetPerformance("2025-02-01", "2025-01-01"));
        Assert.IsType<BadRequestObjectResult>(
            await controller.GetPerformance("not-a-date", "2025-01-01"));
    }

    private static async Task<int> AddTaskAsync(
        MediTrack.Api.Data.ApplicationDbContext db,
        VisitStartScenario scenario,
        string representativeId)
    {
        var now = DateTime.UtcNow;
        var task = new TaskEntity
        {
            CompanyId = scenario.CompanyId,
            RepresentativeId = representativeId,
            CustomerId = scenario.CustomerId,
            ScheduledDate = scenario.ScheduledDate,
            Status = "Scheduled",
            CreatedByUserId = scenario.CreatorId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        return task.Id;
    }

    private static async Task<Visit> AddVisitAsync(
        MediTrack.Api.Data.ApplicationDbContext db,
        VisitStartScenario scenario,
        string representativeId,
        int taskId,
        string status,
        DateTime startedAtUtc,
        DateTime terminalAtUtc)
    {
        var visit = new Visit
        {
            CompanyId = scenario.CompanyId,
            TaskId = taskId,
            RepresentativeId = representativeId,
            CustomerId = scenario.CustomerId,
            CustomerLatitude = VisitStartScenario.CustomerLatitude,
            CustomerLongitude = VisitStartScenario.CustomerLongitude,
            StartedAtUtc = startedAtUtc,
            CheckInLatitude = VisitStartScenario.CustomerLatitude,
            CheckInLongitude = VisitStartScenario.CustomerLongitude,
            CheckInAccuracyMeters = 5,
            Status = status,
            CompletedAtUtc = status == "Completed" ? terminalAtUtc : null,
            AbandonedAtUtc = status == "Abandoned" ? terminalAtUtc : null,
            AbandonedByUserId = status == "Abandoned"
                ? representativeId
                : null,
            AbandonReason = status == "Abandoned" ? "Test reason" : null
        };
        db.Visits.Add(visit);
        await db.SaveChangesAsync();
        return visit;
    }

    private static async Task<int> AddReportAsync(
        MediTrack.Api.Data.ApplicationDbContext db,
        VisitStartScenario scenario,
        Visit visit,
        string representativeId,
        DateTime submittedAtUtc)
    {
        var report = new VisitReport
        {
            CompanyId = scenario.CompanyId,
            VisitId = visit.Id,
            VersionNumber = 1,
            Summary = "Completed test report",
            SubmittedByUserId = representativeId,
            SubmittedAtUtc = submittedAtUtc,
            Status = "PendingReview"
        };
        db.VisitReports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    private static RepresentativeInsightsController CreateController(
        MediTrack.Api.Data.ApplicationDbContext db,
        string representativeId) =>
        new(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim("sub", representativeId),
                        new Claim(ClaimTypes.Role, "Representative")
                    ],
                    "test"))
                }
            }
        };
}
