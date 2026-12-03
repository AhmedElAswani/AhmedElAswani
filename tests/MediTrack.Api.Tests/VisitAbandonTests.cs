using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.Representative;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Task = System.Threading.Tasks.Task;
using Xunit;

namespace MediTrack.Api.Tests;

public sealed class VisitAbandonTests
{
    private sealed record VisitSnapshot(
        int Id,
        int CompanyId,
        int TaskId,
        string RepresentativeId,
        int CustomerId,
        decimal CustomerLatitude,
        decimal CustomerLongitude,
        DateTime StartedAtUtc,
        decimal CheckInLatitude,
        decimal CheckInLongitude,
        decimal CheckInAccuracyMeters);

    private sealed record VisitMedicineSnapshot(
        int CompanyId,
        int VisitId,
        int MedicineId,
        string MedicineName,
        string? Strength,
        string? DosageForm,
        string? Description);

    [Fact]
    public async Task AbandonVisitSavesActorUtcTimeAndTrimmedReason()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync("abandon-success");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);

        await using (var setupDb = scenario.CreateDbContext())
        {
            var medicine = new Medicine
            {
                CompanyId = scenario.CompanyId,
                Name = "Visit test medicine",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            setupDb.Medicines.Add(medicine);
            await setupDb.SaveChangesAsync();

            setupDb.VisitMedicines.Add(new VisitMedicine
            {
                CompanyId = scenario.CompanyId,
                VisitId = started.VisitId,
                MedicineId = medicine.Id,
                MedicineName = "Snapshot medicine name",
                Strength = "25 mg",
                DosageForm = "Tablet",
                Description = "Snapshot medicine description"
            });
            await setupDb.SaveChangesAsync();
        }

        var (visitSnapshotBefore, medicineSnapshotsBefore) =
            await ReadVisitSnapshotsAsync(scenario, started.VisitId);

        var result = await scenario.AbandonVisitAsync(
            started.VisitId,
            "  Customer unavailable.  ");

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<AbandonVisitResponse>(okResult.Value);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        Assert.Equal(started.VisitId, response.VisitId);
        Assert.Equal("Abandoned", response.Status);
        Assert.Equal("Customer unavailable.", response.AbandonReason);
        Assert.Equal(DateTimeKind.Utc, response.AbandonedAtUtc.Kind);
        Assert.True(response.AbandonedAtUtc >= started.StartedAtUtc);

        await using var db = scenario.CreateDbContext();
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == started.VisitId);
        var (visitSnapshotAfter, medicineSnapshotsAfter) =
            await ReadVisitSnapshotsAsync(scenario, started.VisitId);
        Assert.Equal("Abandoned", visit.Status);
        Assert.Equal(scenario.RepresentativeId, visit.AbandonedByUserId);
        PostgreSqlTestAssertions.EqualTimestamp(
            response.AbandonedAtUtc,
            visit.AbandonedAtUtc!.Value);
        Assert.Equal("Customer unavailable.", visit.AbandonReason);
        Assert.Null(visit.CompletedAtUtc);
        Assert.Equal(started.CheckInLatitude, visit.CheckInLatitude);
        Assert.Equal(started.CheckInLongitude, visit.CheckInLongitude);
        Assert.Equal(started.CheckInAccuracyMeters, visit.CheckInAccuracyMeters);
        Assert.Equal(visitSnapshotBefore, visitSnapshotAfter);
        Assert.Equal(medicineSnapshotsBefore, medicineSnapshotsAfter);
    }

    [Fact]
    public async Task MissingAndForeignVisitsReturnTheSameNotFoundResponse()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var foreignVisitId = await scenario.CreateForeignVisitAsync();

        var missingResult = await scenario.AbandonVisitAsync(999999, "Missing visit.");
        var foreignResult = await scenario.AbandonVisitAsync(foreignVisitId, "Foreign visit.");

        var missingError = Assert.IsType<ApiErrorResponse>(
            Assert.IsType<NotFoundObjectResult>(missingResult).Value);
        var foreignError = Assert.IsType<ApiErrorResponse>(
            Assert.IsType<NotFoundObjectResult>(foreignResult).Value);
        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<NotFoundObjectResult>(missingResult).StatusCode);
        Assert.Equal(missingError, foreignError);
        Assert.Equal("VISIT_NOT_FOUND", missingError.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyAbandonReasonReturnsBadRequest(string? reason)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var result = await scenario.AbandonVisitAsync(1, reason);

        var response = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        Assert.Equal(
            "INVALID_ABANDON_REASON",
            Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    [Fact]
    public async Task AbandonReasonLongerThan500CharactersReturnsBadRequest()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var result = await scenario.AbandonVisitAsync(1, new string('x', 501));

        var response = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(
            "INVALID_ABANDON_REASON",
            Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("Abandoned")]
    public async Task VisitNotInProgressReturnsConflictWhenAbandoned(string status)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync($"abandon-{status}");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);
        await scenario.SetVisitStatusAsync(status);

        var result = await scenario.AbandonVisitAsync(started.VisitId, "Reason.");

        var response = Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal(
            "VISIT_NOT_IN_PROGRESS",
            Assert.IsType<ApiErrorResponse>(response.Value).Code);
    }

    [Fact]
    public async Task ConcurrentAbandonRequestsAllowOnlyOneTransition()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync("concurrent-abandon");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);

        var results = await Task.WhenAll(
            scenario.AbandonVisitAsync(started.VisitId, "First reason."),
            scenario.AbandonVisitAsync(started.VisitId, "Second reason."));

        Assert.Single(results, result =>
            result is ObjectResult objectResult
            && objectResult.StatusCode == StatusCodes.Status200OK);
        var conflict = Assert.Single(results.OfType<ConflictObjectResult>());
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);

        await using var db = scenario.CreateDbContext();
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == started.VisitId);
        Assert.Equal("Abandoned", visit.Status);
        Assert.Contains(visit.AbandonReason, new[] { "First reason.", "Second reason." });
    }

    [Fact]
    public async Task StaleXminDuringAbandonReturnsConflict()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync("abandon-stale-xmin");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);
        var interceptor = new CompleteVisitBeforeAbandonSaveInterceptor(
            scenario,
            started.VisitId);

        var result = await scenario.AbandonVisitAsync(
            started.VisitId,
            "Abandon after concurrent completion.",
            interceptor);

        var response = Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal(
            "VISIT_STATE_CONFLICT",
            Assert.IsType<ApiErrorResponse>(response.Value).Code);

        await using var db = scenario.CreateDbContext();
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == started.VisitId);
        Assert.Equal("Completed", visit.Status);
        Assert.NotNull(visit.CompletedAtUtc);
        Assert.Null(visit.AbandonedAtUtc);
        Assert.Null(visit.AbandonedByUserId);
        Assert.Null(visit.AbandonReason);
    }

    private static async Task<(VisitSnapshot Visit, IReadOnlyList<VisitMedicineSnapshot> Medicines)>
        ReadVisitSnapshotsAsync(
        VisitStartScenario scenario,
        int visitId)
    {
        await using var db = scenario.CreateDbContext();
        var visit = await db.Visits
            .AsNoTracking()
            .Where(candidate => candidate.Id == visitId)
            .Select(candidate => new VisitSnapshot(
                candidate.Id,
                candidate.CompanyId,
                candidate.TaskId,
                candidate.RepresentativeId,
                candidate.CustomerId,
                candidate.CustomerLatitude,
                candidate.CustomerLongitude,
                candidate.StartedAtUtc,
                candidate.CheckInLatitude,
                candidate.CheckInLongitude,
                candidate.CheckInAccuracyMeters))
            .SingleAsync();
        var medicines = await db.VisitMedicines
            .AsNoTracking()
            .Where(candidate =>
                candidate.CompanyId == scenario.CompanyId
                && candidate.VisitId == visitId)
            .OrderBy(candidate => candidate.MedicineId)
            .Select(candidate => new VisitMedicineSnapshot(
                candidate.CompanyId,
                candidate.VisitId,
                candidate.MedicineId,
                candidate.MedicineName,
                candidate.Strength,
                candidate.DosageForm,
                candidate.Description))
            .ToListAsync();

        return (visit, medicines);
    }

    private sealed class CompleteVisitBeforeAbandonSaveInterceptor(
        VisitStartScenario scenario,
        int visitId) : SaveChangesInterceptor
    {
        private int _completed;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _completed, 1) == 0)
            {
                await using var db = scenario.CreateDbContext();
                var completedAtUtc = DateTime.UtcNow;
                var updated = await db.Visits
                    .Where(candidate =>
                        candidate.Id == visitId
                        && candidate.Status == "InProgress")
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(candidate => candidate.Status, "Completed")
                            .SetProperty(candidate => candidate.CompletedAtUtc, completedAtUtc),
                        cancellationToken);

                if (updated != 1)
                {
                    throw new InvalidOperationException(
                        "The test could not apply the concurrent visit completion.");
                }
            }

            return result;
        }
    }
}
