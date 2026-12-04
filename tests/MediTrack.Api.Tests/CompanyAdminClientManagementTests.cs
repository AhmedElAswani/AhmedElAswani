using System.Collections.Concurrent;
using System.Data.Common;
using System.Runtime.ExceptionServices;
using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Controllers;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using Task = System.Threading.Tasks.Task;
using TaskEntity = MediTrack.Api.Models.Task;

namespace MediTrack.Api.Tests;

public sealed class CompanyAdminClientManagementTests
{
    [Fact]
    public async Task ListReturnsActiveAndInactiveClientsOnlyFromTheAdminsCompany()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var admin = CreateController(db, scenario.CreatorId);

        var existingClient = await db.Customers.SingleAsync(
            client => client.Id == scenario.CustomerId);
        existingClient.IsActive = false;

        var now = DateTime.UtcNow;
        var foreignCompany = new Company
        {
            Name = $"Foreign client list test {Guid.NewGuid():N}",
            TimeZoneId = "UTC",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Companies.Add(foreignCompany);
        await db.SaveChangesAsync();

        db.Customers.Add(new Customer
        {
            CompanyId = foreignCompany.Id,
            Name = "Foreign client",
            IsActive = true,
            Latitude = VisitStartScenario.CustomerLatitude,
            Longitude = VisitStartScenario.CustomerLongitude,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var result = await admin.ListClients();

        var response = Assert.IsType<OkObjectResult>(result);
        var clients = Assert.IsAssignableFrom<IEnumerable<CompanyAdminClientResponse>>(
            response.Value);
        var client = Assert.Single(clients);
        Assert.Equal(scenario.CustomerId, client.Id);
        Assert.False(client.IsActive);
    }

    [Fact]
    public async Task AddCreatesActiveClientAndAllowsDuplicateNames()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.CreatorId);

        var firstResult = await controller.AddClient(new AddClientRequest(
            "  Same Name  ",
            "  Main Street  ",
            " 555-0101 ",
            VisitStartScenario.CustomerLatitude,
            VisitStartScenario.CustomerLongitude));
        var first = Assert.IsType<CompanyAdminClientResponse>(
            Assert.IsType<ObjectResult>(firstResult).Value);
        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(firstResult).StatusCode);
        Assert.Equal("Same Name", first.Name);
        Assert.Equal("Main Street", first.Address);
        Assert.Equal("555-0101", first.Phone);
        Assert.True(first.IsActive);
        Assert.Equal(first.CreatedAtUtc, first.UpdatedAtUtc);

        var secondResult = await controller.AddClient(new AddClientRequest(
            "Same Name",
            null,
            null,
            VisitStartScenario.CustomerLatitude,
            VisitStartScenario.CustomerLongitude));
        var second = Assert.IsType<CompanyAdminClientResponse>(
            Assert.IsType<ObjectResult>(secondResult).Value);
        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(secondResult).StatusCode);
        Assert.NotEqual(first.Id, second.Id);

        db.ChangeTracker.Clear();
        var stored = await db.Customers.SingleAsync(client => client.Id == first.Id);
        Assert.Equal(scenario.CompanyId, stored.CompanyId);
        Assert.True(stored.IsActive);
        Assert.Equal(VisitStartScenario.CustomerLatitude, stored.Latitude);
        Assert.Equal(VisitStartScenario.CustomerLongitude, stored.Longitude);
    }

    [Fact]
    public async Task UpdateChangesOnlyNameAddressAndPhone()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var original = await db.Customers.SingleAsync(client => client.Id == scenario.CustomerId);
        original.Name = "Original";
        original.Address = "Old address";
        original.Phone = "555-0000";
        original.UpdatedAtUtc = DateTime.UtcNow.AddDays(-1);
        var createdAt = original.CreatedAtUtc;
        var latitude = original.Latitude;
        var longitude = original.Longitude;
        await db.SaveChangesAsync();

        var result = await CreateController(db, scenario.CreatorId).UpdateClient(
            scenario.CustomerId,
            new UpdateClientRequest("  Updated  ", "  New address  ", " 555-0102 "));
        var response = Assert.IsType<CompanyAdminClientResponse>(
            Assert.IsType<OkObjectResult>(result).Value);

        Assert.Equal("Updated", response.Name);
        Assert.Equal("New address", response.Address);
        Assert.Equal("555-0102", response.Phone);
        Assert.Equal(latitude, response.Latitude);
        Assert.Equal(longitude, response.Longitude);
        Assert.Equal(createdAt, response.CreatedAtUtc);
        Assert.True(response.UpdatedAtUtc > DateTime.UtcNow.AddHours(-1));

        db.ChangeTracker.Clear();
        var stored = await db.Customers.SingleAsync(client => client.Id == scenario.CustomerId);
        Assert.Equal(scenario.CompanyId, stored.CompanyId);
        Assert.Equal(createdAt, stored.CreatedAtUtc);
        Assert.True(stored.IsActive);
        Assert.Equal(latitude, stored.Latitude);
        Assert.Equal(longitude, stored.Longitude);
    }

    [Fact]
    public async Task UpdateLocationChangesBothCoordinatesAndTimestamp()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var client = await db.Customers.SingleAsync(candidate => candidate.Id == scenario.CustomerId);
        client.UpdatedAtUtc = DateTime.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();

        var result = await CreateController(db, scenario.CreatorId).UpdateClientLocation(
            scenario.CustomerId,
            new UpdateClientLocationRequest(47.6205004m, -122.3493004m));
        var response = Assert.IsType<CompanyAdminClientResponse>(
            Assert.IsType<OkObjectResult>(result).Value);

        Assert.Equal(47.620500m, response.Latitude);
        Assert.Equal(-122.349300m, response.Longitude);
        Assert.True(response.UpdatedAtUtc > DateTime.UtcNow.AddHours(-1));
    }

    [Fact]
    public async Task AddAndUpdateRejectInvalidClientFieldsAndLocations()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.CreatorId);

        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                " ", null, null, 0m, 0m)),
            "INVALID_CLIENT_NAME");
        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                new string('n', 201), null, null, 0m, 0m)),
            "INVALID_CLIENT_NAME");
        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                "Name", new string('a', 301), null, 0m, 0m)),
            "INVALID_CLIENT_ADDRESS");
        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                "Name", null, new string('1', 31), 0m, 0m)),
            "INVALID_CLIENT_PHONE");
        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                "Name", null, null, null, 0m)),
            "INVALID_CLIENT_LOCATION");
        AssertBadRequest(
            await controller.AddClient(new AddClientRequest(
                "Name", null, null, 90.000001m, 0m)),
            "INVALID_CLIENT_LOCATION");
        AssertBadRequest(
            await controller.UpdateClientLocation(
                scenario.CustomerId,
                new UpdateClientLocationRequest(0m, -180.000001m)),
            "INVALID_CLIENT_LOCATION");
        AssertBadRequest(
            await controller.UpdateClientLocation(
                scenario.CustomerId,
                new UpdateClientLocationRequest(null, 0m)),
            "INVALID_CLIENT_LOCATION");
        AssertBadRequest(
            await controller.UpdateClient(
                scenario.CustomerId,
                new UpdateClientRequest(" ", null, null)),
            "INVALID_CLIENT_NAME");
        AssertBadRequest(
            await controller.UpdateClient(
                scenario.CustomerId,
                new UpdateClientRequest("Name", new string('a', 301), null)),
            "INVALID_CLIENT_ADDRESS");
        AssertBadRequest(
            await controller.UpdateClient(
                scenario.CustomerId,
                new UpdateClientRequest("Name", null, new string('1', 31))),
            "INVALID_CLIENT_PHONE");
    }

    [Fact]
    public async Task UpdatesAndDeactivationReturnSameNotFoundForMissingAndForeignClients()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var otherCompany = new Company
        {
            Name = $"Foreign client test {Guid.NewGuid():N}",
            TimeZoneId = "UTC",
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.Companies.Add(otherCompany);
        await db.SaveChangesAsync();

        var foreignClient = new Customer
        {
            CompanyId = otherCompany.Id,
            Name = "Foreign",
            Latitude = 0m,
            Longitude = 0m,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.Customers.Add(foreignClient);
        await db.SaveChangesAsync();

        var controller = CreateController(db, scenario.CreatorId);
        var requests = new Func<int, Task<IActionResult>>[]
        {
            id => controller.UpdateClient(id, new UpdateClientRequest("Updated", null, null)),
            id => controller.UpdateClientLocation(id, new UpdateClientLocationRequest(0m, 0m)),
            controller.DeactivateClient
        };

        foreach (var request in requests)
        {
            var foreignResult = await request(foreignClient.Id);
            var missingResult = await request(int.MaxValue);
            var foreignError = Assert.IsType<ApiErrorResponse>(
                Assert.IsType<NotFoundObjectResult>(foreignResult).Value);
            var missingError = Assert.IsType<ApiErrorResponse>(
                Assert.IsType<NotFoundObjectResult>(missingResult).Value);
            Assert.Equal("CLIENT_NOT_FOUND", foreignError.Code);
            Assert.Equal(foreignError, missingError);
        }
    }

    [Fact]
    public async Task DeactivationAllowsInProgressVisitAndPreservesTasksVisitsAndReports()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var client = await db.Customers.SingleAsync(
            candidate => candidate.Id == scenario.CustomerId);
        client.UpdatedAtUtc = DateTime.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var inProgressTask = NewTask(scenario, now);
        var historyTask = NewTask(scenario, now);
        db.Tasks.AddRange(inProgressTask, historyTask);
        await db.SaveChangesAsync();

        var inProgressVisit = NewVisit(scenario, inProgressTask, now, "InProgress");
        var completedVisit = NewVisit(scenario, historyTask, now, "Completed");
        completedVisit.CompletedAtUtc = now;
        db.Visits.AddRange(inProgressVisit, completedVisit);
        await db.SaveChangesAsync();

        var report = new VisitReport
        {
            CompanyId = scenario.CompanyId,
            VisitId = completedVisit.Id,
            VersionNumber = 1,
            Summary = "Historical report",
            SubmittedByUserId = scenario.RepresentativeId,
            SubmittedAtUtc = now,
            Status = "PendingReview"
        };
        db.VisitReports.Add(report);
        await db.SaveChangesAsync();

        var scheduledTaskId = scenario.TaskId;
        var inProgressVisitId = inProgressVisit.Id;
        var completedVisitId = completedVisit.Id;
        var reportId = report.Id;
        var result = await CreateController(db, scenario.CreatorId)
            .DeactivateClient(scenario.CustomerId);

        Assert.IsType<NoContentResult>(result);
        db.ChangeTracker.Clear();
        var storedClient = await db.Customers.SingleAsync(
            client => client.Id == scenario.CustomerId);
        Assert.False(storedClient.IsActive);
        Assert.True(storedClient.UpdatedAtUtc > DateTime.UtcNow.AddHours(-1));

        Assert.Equal("Scheduled", (await db.Tasks.SingleAsync(
            task => task.Id == scheduledTaskId)).Status);
        Assert.Equal("InProgress", (await db.Visits.SingleAsync(
            visit => visit.Id == inProgressVisitId)).Status);
        var historicalVisit = await db.Visits.SingleAsync(
            visit => visit.Id == completedVisitId);
        Assert.Equal("Completed", historicalVisit.Status);
        Assert.Equal(VisitStartScenario.CustomerLatitude, historicalVisit.CustomerLatitude);
        Assert.Equal(VisitStartScenario.CustomerLongitude, historicalVisit.CustomerLongitude);
        Assert.Equal("PendingReview", (await db.VisitReports.SingleAsync(
            candidate => candidate.Id == reportId)).Status);
    }

    [Fact]
    public async Task StartVisitRejectsInactiveClientWithoutCreatingVisit()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using (var db = scenario.CreateDbContext())
        {
            var client = await db.Customers.SingleAsync(
                candidate => candidate.Id == scenario.CustomerId);
            client.IsActive = false;
            await db.SaveChangesAsync();
        }

        var result = await scenario.StartVisitAsync("inactive-client");
        var conflict = Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(
            "CLIENT_INACTIVE",
            Assert.IsType<ApiErrorResponse>(conflict.Value).Code);

        await using var verify = scenario.CreateDbContext();
        Assert.Empty(await verify.Visits.Where(visit =>
            visit.CompanyId == scenario.CompanyId
            && visit.TaskId == scenario.TaskId).ToListAsync());
    }

    [Fact]
    public async Task ClientDeactivationSerializesWithVisitStartOnCustomerRow()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var barrier = new CustomerLockBarrierInterceptor();
        await using var db = scenario.CreateDbContext(barrier);
        var controller = CreateController(db, scenario.CreatorId);
        var deactivationTask = controller.DeactivateClient(scenario.CustomerId);
        Task<IActionResult>? startTask = null;
        IActionResult? deactivationResult = null;
        IActionResult? startResult = null;
        Exception? synchronizationFailure = null;
        Exception? operationFailure = null;
        Task<IActionResult[]>? operations = null;

        try
        {
            var deactivationBackendId = await barrier.FirstLockAcquired.Task
                .WaitAsync(TimeSpan.FromSeconds(10));
            startTask = scenario.StartVisitAsync("client-deactivation-race", barrier);
            var startBackendId = await barrier.SecondLockAttempted.Task
                .WaitAsync(TimeSpan.FromSeconds(10));
            await scenario.WaitUntilBackendBlockedByAsync(
                startBackendId,
                deactivationBackendId);
        }
        catch (Exception exception)
        {
            synchronizationFailure = exception;
        }
        finally
        {
            barrier.ReleaseFirstLock();
            try
            {
                operations = startTask == null
                    ? Task.WhenAll(deactivationTask)
                    : Task.WhenAll(deactivationTask, startTask);
                var results = await operations;
                deactivationResult = results[0];
                if (startTask != null)
                {
                    startResult = results[1];
                }
            }
            catch (Exception exception)
            {
                operationFailure = operations?.Exception?.Flatten() ?? exception;
            }
        }

        if (synchronizationFailure != null && operationFailure != null)
        {
            throw new AggregateException(
                "The lock synchronization and one or more operations failed.",
                synchronizationFailure,
                operationFailure);
        }

        if (synchronizationFailure != null)
        {
            ExceptionDispatchInfo.Capture(synchronizationFailure).Throw();
        }

        if (operationFailure != null)
        {
            ExceptionDispatchInfo.Capture(operationFailure).Throw();
        }

        Assert.IsType<NoContentResult>(deactivationResult);
        var conflict = Assert.IsType<ConflictObjectResult>(startResult);
        Assert.Equal(
            "CLIENT_INACTIVE",
            Assert.IsType<ApiErrorResponse>(conflict.Value).Code);

        db.ChangeTracker.Clear();
        Assert.False((await db.Customers.SingleAsync(
            client => client.Id == scenario.CustomerId)).IsActive);
        Assert.Empty(await db.Visits.Where(visit =>
            visit.CompanyId == scenario.CompanyId
            && visit.TaskId == scenario.TaskId).ToListAsync());
    }

    private static CompanyAdminClientsController CreateController(
        ApplicationDbContext db,
        string userId)
    {
        var controller = new CompanyAdminClientsController(
            db,
            NullLogger<CompanyAdminClientsController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("sub", userId),
                    new Claim(ClaimTypes.Role, "CompanyAdmin")
                ], "test"))
            }
        };
        return controller;
    }

    private static TaskEntity NewTask(VisitStartScenario scenario, DateTime now) =>
        new()
        {
            CompanyId = scenario.CompanyId,
            RepresentativeId = scenario.RepresentativeId,
            CustomerId = scenario.CustomerId,
            ScheduledDate = scenario.ScheduledDate,
            Status = "Scheduled",
            CreatedByUserId = scenario.CreatorId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

    private static Visit NewVisit(
        VisitStartScenario scenario,
        TaskEntity task,
        DateTime now,
        string status) =>
        new()
        {
            CompanyId = scenario.CompanyId,
            TaskId = task.Id,
            RepresentativeId = scenario.RepresentativeId,
            CustomerId = scenario.CustomerId,
            CustomerLatitude = VisitStartScenario.CustomerLatitude,
            CustomerLongitude = VisitStartScenario.CustomerLongitude,
            StartedAtUtc = now,
            CheckInLatitude = VisitStartScenario.CustomerLatitude,
            CheckInLongitude = VisitStartScenario.CustomerLongitude,
            CheckInAccuracyMeters = 5m,
            Status = status
        };

    private static void AssertBadRequest(IActionResult result, string expectedCode)
    {
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(
            expectedCode,
            Assert.IsType<ApiErrorResponse>(badRequest.Value).Code);
    }

    private sealed class CustomerLockBarrierInterceptor : DbCommandInterceptor
    {
        private readonly ConcurrentDictionary<DbCommand, int> _lockCommands = new();
        private readonly TaskCompletionSource<int> _firstLockAcquired =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<int> _secondLockAttempted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseFirstLock =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _attemptCount;
        private int _firstBackendId;

        public TaskCompletionSource<int> FirstLockAcquired => _firstLockAcquired;

        public TaskCompletionSource<int> SecondLockAttempted => _secondLockAttempted;

        public void ReleaseFirstLock() => _releaseFirstLock.TrySetResult(true);

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (IsCustomerLock(command.CommandText))
            {
                var attempt = Interlocked.Increment(ref _attemptCount);
                _lockCommands[command] = attempt;
                if (eventData.Connection is not NpgsqlConnection connection)
                {
                    throw new InvalidOperationException(
                        "Client-lock test interception expected an Npgsql connection.");
                }

                if (attempt == 1)
                {
                    _firstBackendId = connection.ProcessID;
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
                _firstLockAcquired.TrySetResult(_firstBackendId);
                await _releaseFirstLock.Task.WaitAsync(cancellationToken);
            }

            return await base.NonQueryExecutedAsync(
                command,
                eventData,
                result,
                cancellationToken);
        }

        private static bool IsCustomerLock(string commandText) =>
            commandText.Contains("\"Customers\"", StringComparison.Ordinal)
            && commandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase);
    }
}
