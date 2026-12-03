using System.Net;
using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Contracts.Representative;
using MediTrack.Api.Controllers;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Task = System.Threading.Tasks.Task;
using TaskEntity = MediTrack.Api.Models.Task;
using Xunit;

namespace MediTrack.Api.Tests;

public sealed class VisitStartRuleTests
{
    [Fact]
    public async Task FirstStartCreatesTheTaskVisit()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var result = await scenario.StartVisitAsync("first-start");

        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, response.StatusCode);
        Assert.IsType<StartVisitResponse>(response.Value);

        await using var db = scenario.CreateDbContext();
        Assert.Equal(1, await db.Visits.CountAsync(visit => visit.TaskId == scenario.TaskId));
    }

    [Fact]
    public async Task ActiveVisitReturnsVisitAndMedicineSnapshots()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync("active-visit");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);

        await using (var db = scenario.CreateDbContext())
        {
            var customer = await db.Customers.SingleAsync(
                candidate => candidate.Id == scenario.CustomerId);
            customer.Name = "Current customer name";
            customer.Address = "Current customer address";
            customer.Phone = "555-0100";
            customer.Latitude = 48.000000m;
            customer.Longitude = -122.000000m;

            var medicine = new Medicine
            {
                CompanyId = scenario.CompanyId,
                Name = "Current medicine name",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            db.Medicines.Add(medicine);
            await db.SaveChangesAsync();

            db.VisitMedicines.Add(new VisitMedicine
            {
                CompanyId = scenario.CompanyId,
                VisitId = started.VisitId,
                MedicineId = medicine.Id,
                MedicineName = "Visit-time medicine name",
                Strength = "10 mg",
                DosageForm = "Tablet",
                Description = "Visit-time description"
            });
            await db.SaveChangesAsync();
        }

        var result = await scenario.GetActiveVisitAsync();
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ActiveVisitResponse>(
            okResult.Value);

        Assert.Equal(started.VisitId, response.VisitId);
        Assert.Equal(scenario.TaskId, response.TaskId);
        Assert.Equal("InProgress", response.Status);
        PostgreSqlTestAssertions.EqualTimestamp(started.StartedAtUtc, response.StartedAtUtc);
        Assert.Equal(scenario.ScheduledDate, response.ScheduledDate);
        Assert.Equal(started.CheckInLatitude, response.CheckInLatitude);
        Assert.Equal(started.CheckInLongitude, response.CheckInLongitude);
        Assert.Equal(started.CheckInAccuracyMeters, response.CheckInAccuracyMeters);
        Assert.Equal(scenario.CustomerId, response.Customer.Id);
        Assert.Equal("Current customer name", response.Customer.Name);
        Assert.Equal("Current customer address", response.Customer.Address);
        Assert.Equal("555-0100", response.Customer.Phone);
        Assert.Equal(VisitStartScenario.CustomerLatitude, response.Customer.Latitude);
        Assert.Equal(VisitStartScenario.CustomerLongitude, response.Customer.Longitude);

        var medicineSnapshot = Assert.Single(response.Medicines);
        Assert.Equal("Visit-time medicine name", medicineSnapshot.Name);
        Assert.Equal("10 mg", medicineSnapshot.Strength);
        Assert.Equal("Tablet", medicineSnapshot.DosageForm);
        Assert.Equal("Visit-time description", medicineSnapshot.Description);
    }

    [Fact]
    public async Task ActiveVisitReturnsJsonNullWhenNoVisitExists()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var result = Assert.IsType<JsonResult>(
            await scenario.GetActiveVisitAsync());

        Assert.Equal((int?)StatusCodes.Status200OK, result.StatusCode);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task InactiveCompanyRejectsAllRepresentativeOperations()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        var startResult = await scenario.StartVisitAsync("inactive-company-setup");
        var started = Assert.IsType<StartVisitResponse>(
            Assert.IsType<ObjectResult>(startResult).Value);
        await scenario.SetCompanyActiveAsync(false);

        var results = new[]
        {
            await scenario.GetTasksAsync(),
            await scenario.GetTaskAsync(),
            await scenario.StartVisitAsync("inactive-company-start"),
            await scenario.GetActiveVisitAsync(),
            await scenario.AbandonVisitAsync(started.VisitId, "No longer available."),
            await scenario.SubmitVisitReportAsync(
                started.VisitId,
                new SubmitVisitReportRequest("Visit summary", null, null),
                "inactive-company-report")
        };

        foreach (var result in results)
        {
            var response = Assert.IsAssignableFrom<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status403Forbidden, response.StatusCode);
            Assert.Equal(
                new ApiErrorResponse(
                    "INACTIVE_COMPANY",
                    "The Representative company is not active."),
                Assert.IsType<ApiErrorResponse>(response.Value));
        }
    }

    [Fact]
    public async Task ActiveCompanyAllowsRepresentativeTaskAndVisitReportWorkflow()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var tasksResult = Assert.IsType<OkObjectResult>(await scenario.GetTasksAsync());
        Assert.Contains(
            Assert.IsAssignableFrom<IEnumerable<RepresentativeTaskListItem>>(tasksResult.Value!),
            task => task.Id == scenario.TaskId);

        var taskResult = Assert.IsType<OkObjectResult>(
            await scenario.GetTaskAsync());
        Assert.Equal(
            scenario.TaskId,
            Assert.IsType<RepresentativeTaskDetail>(taskResult.Value).Id);

        var startResult = Assert.IsType<ObjectResult>(
            await scenario.StartVisitAsync("active-company-workflow"));
        Assert.Equal(StatusCodes.Status201Created, startResult.StatusCode);
        var started = Assert.IsType<StartVisitResponse>(startResult.Value);

        var activeVisitResult = Assert.IsType<OkObjectResult>(
            await scenario.GetActiveVisitAsync());
        Assert.Equal(StatusCodes.Status200OK, activeVisitResult.StatusCode);
        Assert.Equal(
            started.VisitId,
            Assert.IsType<ActiveVisitResponse>(activeVisitResult.Value).VisitId);

        var reportResult = Assert.IsType<ObjectResult>(
            await scenario.SubmitVisitReportAsync(
                started.VisitId,
                new SubmitVisitReportRequest("Visit summary", null, null),
                "active-company-report"));
        Assert.Equal(StatusCodes.Status201Created, reportResult.StatusCode);
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("Abandoned")]
    public async Task SecondStartIsRejectedAfterVisitLeavesInProgress(string finalStatus)
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var firstResult = await scenario.StartVisitAsync($"first-{finalStatus}");
        Assert.Equal(
            StatusCodes.Status201Created,
            Assert.IsType<ObjectResult>(firstResult).StatusCode);

        await scenario.SetVisitStatusAsync(finalStatus);
        var secondResult = await scenario.StartVisitAsync($"second-{finalStatus}");

        var response = Assert.IsAssignableFrom<ObjectResult>(secondResult);
        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal(
            "TASK_VISIT_ALREADY_EXISTS",
            Assert.IsType<ApiErrorResponse>(response.Value).Code);

        await using var db = scenario.CreateDbContext();
        Assert.Equal(1, await db.Visits.CountAsync(visit => visit.TaskId == scenario.TaskId));
    }

    [Fact]
    public async Task ConcurrentStartsCreateOnlyOneVisitAndDatabaseIndexRejectsDuplicates()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();

        var results = await Task.WhenAll(
            scenario.StartVisitAsync("concurrent-start-one"),
            scenario.StartVisitAsync("concurrent-start-two"));

        var successfulResults = results
            .OfType<ObjectResult>()
            .Where(result => result.StatusCode == StatusCodes.Status201Created)
            .ToList();
        var conflictResults = results
            .OfType<ObjectResult>()
            .Where(result => result.StatusCode == StatusCodes.Status409Conflict)
            .ToList();

        Assert.Single(successfulResults);
        var conflict = Assert.Single(conflictResults);
        Assert.Equal(
            "TASK_VISIT_ALREADY_EXISTS",
            Assert.IsType<ApiErrorResponse>(conflict.Value).Code);

        await using (var db = scenario.CreateDbContext())
        {
            Assert.Equal(1, await db.Visits.CountAsync(visit => visit.TaskId == scenario.TaskId));

            db.Visits.Add(new Visit
            {
                CompanyId = scenario.CompanyId,
                TaskId = scenario.TaskId,
                RepresentativeId = scenario.SecondaryRepresentativeId,
                CustomerId = scenario.CustomerId,
                CustomerLatitude = VisitStartScenario.CustomerLatitude,
                CustomerLongitude = VisitStartScenario.CustomerLongitude,
                StartedAtUtc = DateTime.UtcNow,
                CheckInLatitude = VisitStartScenario.CustomerLatitude,
                CheckInLongitude = VisitStartScenario.CustomerLongitude,
                CheckInAccuracyMeters = 5m,
                Status = "Completed",
                CompletedAtUtc = DateTime.UtcNow
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());
            var postgresException = FindPostgresException(exception);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException?.SqlState);
            Assert.Equal("IX_Visits_CompanyId_TaskId", postgresException?.ConstraintName);
        }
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
}

internal sealed class VisitStartScenario : IAsyncDisposable
{
    public const decimal CustomerLatitude = 47.620500m;
    public const decimal CustomerLongitude = -122.349300m;

    private readonly DbContextOptions<ApplicationDbContext> _options;

    private VisitStartScenario(
        DbContextOptions<ApplicationDbContext> options,
        string representativeId,
        string secondaryRepresentativeId,
        string creatorId,
        int companyId,
        int customerId,
        int taskId,
        DateOnly scheduledDate)
    {
        _options = options;
        RepresentativeId = representativeId;
        SecondaryRepresentativeId = secondaryRepresentativeId;
        CreatorId = creatorId;
        CompanyId = companyId;
        CustomerId = customerId;
        TaskId = taskId;
        ScheduledDate = scheduledDate;
    }

    public string RepresentativeId { get; }

    public string SecondaryRepresentativeId { get; }

    public string CreatorId { get; }

    public int CompanyId { get; }

    public int CustomerId { get; }

    public int TaskId { get; }

    public DateOnly ScheduledDate { get; }

    public static async Task<VisitStartScenario> CreateAsync()
    {
        var connectionString = GetDisposableLocalConnectionString();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        var now = DateTime.UtcNow;
        var company = new Company
        {
            Name = $"Visit start test {Guid.NewGuid():N}",
            TimeZoneId = "UTC",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await using var db = new ApplicationDbContext(options);
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var creator = NewUser("CompanyAdmin", company.Id);
        var representativeUser = NewUser("Representative", company.Id);
        var secondaryRepresentativeUser = NewUser("Representative", company.Id);
        db.Users.AddRange(creator, representativeUser, secondaryRepresentativeUser);
        await db.SaveChangesAsync();

        db.Representatives.AddRange(
            NewRepresentative(representativeUser.Id, company.Id, now),
            NewRepresentative(secondaryRepresentativeUser.Id, company.Id, now));
        var customer = new Customer
        {
            CompanyId = company.Id,
            Name = $"Visit test customer {Guid.NewGuid():N}",
            Latitude = CustomerLatitude,
            Longitude = CustomerLongitude,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var task = new TaskEntity
        {
            CompanyId = company.Id,
            RepresentativeId = representativeUser.Id,
            CustomerId = customer.Id,
            ScheduledDate = DateOnly.FromDateTime(now),
            Status = "Scheduled",
            CreatedByUserId = creator.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        return new VisitStartScenario(
            options,
            representativeUser.Id,
            secondaryRepresentativeUser.Id,
            creator.Id,
            company.Id,
            customer.Id,
            task.Id,
            task.ScheduledDate);
    }

    public ApplicationDbContext CreateDbContext() => new(_options);

    public ApplicationDbContext CreateDbContext(IInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(GetDisposableLocalConnectionString())
            .AddInterceptors(interceptor)
            .Options;
        return new ApplicationDbContext(options);
    }

    public async Task<IActionResult> GetTasksAsync()
    {
        await using var db = CreateDbContext();
        return await CreateController(db).GetTasks(null);
    }

    public async Task<IActionResult> GetTaskAsync()
    {
        await using var db = CreateDbContext();
        return await CreateController(db).GetTask(TaskId);
    }

    public async Task<IActionResult> StartVisitAsync(
        string idempotencyKey,
        IInterceptor? interceptor = null)
    {
        await using var db = interceptor == null
            ? CreateDbContext()
            : CreateDbContext(interceptor);
        var controller = CreateController(db);

        return await controller.StartVisit(
            TaskId,
            new StartVisitRequest(
                CustomerLatitude,
                CustomerLongitude,
                5m),
            idempotencyKey);
    }

    public async Task<IActionResult> GetActiveVisitAsync()
    {
        await using var db = CreateDbContext();
        return await CreateController(db).GetActiveVisit();
    }

    public async Task<IActionResult> AbandonVisitAsync(
        int visitId,
        string? reason,
        SaveChangesInterceptor? interceptor = null)
    {
        await using var db = interceptor == null
            ? CreateDbContext()
            : CreateDbContext(interceptor);
        return await CreateController(db).AbandonVisit(
            visitId,
            new AbandonVisitRequest(reason));
    }

    public async Task<IActionResult> SubmitVisitReportAsync(
        int visitId,
        SubmitVisitReportRequest? request,
        string? idempotencyKey,
        IInterceptor? interceptor = null)
    {
        await using var db = interceptor == null
            ? CreateDbContext()
            : CreateDbContext(interceptor);
        return await CreateController(db).SubmitVisitReport(
            visitId,
            request,
            idempotencyKey);
    }

    public async Task<IActionResult> GetPendingReportsAsync(
        string? adminUserId = null,
        string? roleClaim = null)
    {
        await using var db = CreateDbContext();
        return await CreateCompanyAdminController(db, adminUserId, roleClaim)
            .GetPendingReports();
    }

    public async Task<IActionResult> ApproveVisitReportAsync(
        int reportId,
        ApproveVisitReportRequest? request,
        IInterceptor? interceptor = null,
        string? adminUserId = null,
        string? roleClaim = null)
    {
        await using var db = interceptor == null
            ? CreateDbContext()
            : CreateDbContext(interceptor);
        return await CreateCompanyAdminController(db, adminUserId, roleClaim)
            .ApproveReport(reportId, request);
    }

    public async Task<IActionResult> RequestVisitReportRevisionAsync(
        int reportId,
        RequestVisitReportRevisionRequest? request,
        string? adminUserId = null,
        string? roleClaim = null)
    {
        await using var db = CreateDbContext();
        return await CreateCompanyAdminController(db, adminUserId, roleClaim)
            .RequestRevision(reportId, request);
    }

    public async Task SetUserActiveAsync(string userId, bool isActive)
    {
        await using var db = CreateDbContext();
        var user = await db.Users.SingleAsync(candidate => candidate.Id == userId);
        user.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    public async Task SetCompanyActiveAsync(bool isActive)
    {
        await using var db = CreateDbContext();
        var company = await db.Companies.SingleAsync(candidate => candidate.Id == CompanyId);
        company.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    public async Task SetCustomerAddressAsync(string? address)
    {
        await using var db = CreateDbContext();
        var customer = await db.Customers.SingleAsync(candidate => candidate.Id == CustomerId);
        customer.Address = address;
        await db.SaveChangesAsync();
    }

    public async Task<int> CreateCompletedVisitAsync(
        string? representativeId = null,
        DateOnly? scheduledDate = null)
    {
        await using var db = CreateDbContext();
        var now = DateTime.UtcNow;
        var task = new TaskEntity
        {
            CompanyId = CompanyId,
            RepresentativeId = representativeId ?? RepresentativeId,
            CustomerId = CustomerId,
            ScheduledDate = scheduledDate ?? ScheduledDate,
            Status = "Scheduled",
            CreatedByUserId = CreatorId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var visit = new Visit
        {
            CompanyId = CompanyId,
            TaskId = task.Id,
            RepresentativeId = task.RepresentativeId,
            CustomerId = CustomerId,
            CustomerLatitude = CustomerLatitude,
            CustomerLongitude = CustomerLongitude,
            StartedAtUtc = now.AddHours(-1),
            CheckInLatitude = CustomerLatitude,
            CheckInLongitude = CustomerLongitude,
            CheckInAccuracyMeters = 5m,
            Status = "Completed",
            CompletedAtUtc = now
        };
        db.Visits.Add(visit);
        await db.SaveChangesAsync();
        return visit.Id;
    }

    public async Task<int> CreateInProgressVisitAsync()
    {
        var visitId = await CreateCompletedVisitAsync();
        await using var db = CreateDbContext();
        var visit = await db.Visits.SingleAsync(candidate => candidate.Id == visitId);
        visit.Status = "InProgress";
        visit.CompletedAtUtc = null;
        await db.SaveChangesAsync();
        return visitId;
    }

    public async Task<int> CreateReviewReportAsync(
        int visitId,
        int versionNumber,
        string status,
        DateTime submittedAtUtc,
        string? reviewComment = null,
        int? reportId = null)
    {
        await using var db = CreateDbContext();
        var report = new VisitReport
        {
            Id = reportId ?? 0,
            CompanyId = CompanyId,
            VisitId = visitId,
            VersionNumber = versionNumber,
            Summary = $"Review test report version {versionNumber}",
            Notes = "Review test notes",
            NextStep = null,
            SubmittedByUserId = RepresentativeId,
            SubmittedAtUtc = submittedAtUtc,
            Status = status,
            ReviewedByUserId = status == "PendingReview" ? null : CreatorId,
            ReviewedAtUtc = status == "PendingReview" ? null : submittedAtUtc.AddMinutes(1),
            ReviewComment = reviewComment
        };
        db.VisitReports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    public async Task<int[]> ReserveReviewReportIdsAsync(int count)
    {
        await using var connection = new NpgsqlConnection(GetDisposableLocalConnectionString());
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
            """SELECT nextval(pg_get_serial_sequence('"VisitReports"', 'Id'))""";
        var ids = new int[count];
        for (var index = 0; index < count; index++)
        {
            ids[index] = Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        return ids;
    }

    public async Task WaitUntilBackendBlockedByAsync(
        int backendProcessId,
        int expectedBlockerProcessId)
    {
        await using var connection = new NpgsqlConnection(GetDisposableLocalConnectionString());
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT @blockerProcessId = ANY(pg_blocking_pids(@processId))";
        command.Parameters.AddWithValue("processId", backendProcessId);
        command.Parameters.AddWithValue("blockerProcessId", expectedBlockerProcessId);

        var timeout = TimeSpan.FromSeconds(10);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed < timeout)
        {
            if (Convert.ToBoolean(await command.ExecuteScalarAsync()))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        throw new TimeoutException(
            $"PostgreSQL backend {backendProcessId} was not observed waiting on backend {expectedBlockerProcessId}.");
    }

    public async Task<int> CreateForeignCompanyPendingReportAsync()
    {
        await using var db = CreateDbContext();
        var now = DateTime.UtcNow;
        var company = new Company
        {
            Name = $"Foreign review test {Guid.NewGuid():N}",
            TimeZoneId = "UTC",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Companies.Add(company);
        await db.SaveChangesAsync();

        var admin = NewUser("CompanyAdmin", company.Id);
        var representativeUser = NewUser("Representative", company.Id);
        db.Users.AddRange(admin, representativeUser);
        await db.SaveChangesAsync();

        db.Representatives.Add(NewRepresentative(representativeUser.Id, company.Id, now));
        var customer = new Customer
        {
            CompanyId = company.Id,
            Name = "Foreign review customer",
            Address = "Foreign test address",
            Latitude = CustomerLatitude,
            Longitude = CustomerLongitude,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var task = new TaskEntity
        {
            CompanyId = company.Id,
            RepresentativeId = representativeUser.Id,
            CustomerId = customer.Id,
            ScheduledDate = DateOnly.FromDateTime(now),
            Status = "Scheduled",
            CreatedByUserId = admin.Id,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var visit = new Visit
        {
            CompanyId = company.Id,
            TaskId = task.Id,
            RepresentativeId = representativeUser.Id,
            CustomerId = customer.Id,
            CustomerLatitude = CustomerLatitude,
            CustomerLongitude = CustomerLongitude,
            StartedAtUtc = now.AddHours(-1),
            CheckInLatitude = CustomerLatitude,
            CheckInLongitude = CustomerLongitude,
            CheckInAccuracyMeters = 5m,
            Status = "Completed",
            CompletedAtUtc = now
        };
        db.Visits.Add(visit);
        await db.SaveChangesAsync();

        var report = new VisitReport
        {
            CompanyId = company.Id,
            VisitId = visit.Id,
            VersionNumber = 1,
            Summary = "Foreign company report",
            SubmittedByUserId = representativeUser.Id,
            SubmittedAtUtc = now,
            Status = "PendingReview"
        };
        db.VisitReports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    public async Task SetLatestReportStatusAsync(int visitId, string status)
    {
        if (status != "Approved" && status != "RevisionRequested")
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        await using var db = CreateDbContext();
        var report = await db.VisitReports
            .Where(candidate => candidate.CompanyId == CompanyId
                && candidate.VisitId == visitId)
            .OrderByDescending(candidate => candidate.VersionNumber)
            .FirstAsync();
        report.Status = status;
        report.ReviewedByUserId = CreatorId;
        report.ReviewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task<DateTime?> GetVisitCompletedAtUtcAsync(int visitId)
    {
        await using var db = CreateDbContext();
        return await db.Visits
            .Where(candidate => candidate.CompanyId == CompanyId
                && candidate.Id == visitId)
            .Select(candidate => candidate.CompletedAtUtc)
            .SingleAsync();
    }

    public async Task<int> CreateForeignVisitAsync()
    {
        await using var db = CreateDbContext();
        var now = DateTime.UtcNow;
        var task = new TaskEntity
        {
            CompanyId = CompanyId,
            RepresentativeId = SecondaryRepresentativeId,
            CustomerId = CustomerId,
            ScheduledDate = ScheduledDate,
            Status = "Scheduled",
            CreatedByUserId = CreatorId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var visit = new Visit
        {
            CompanyId = CompanyId,
            TaskId = task.Id,
            RepresentativeId = SecondaryRepresentativeId,
            CustomerId = CustomerId,
            CustomerLatitude = CustomerLatitude,
            CustomerLongitude = CustomerLongitude,
            StartedAtUtc = now,
            CheckInLatitude = CustomerLatitude,
            CheckInLongitude = CustomerLongitude,
            CheckInAccuracyMeters = 5m,
            Status = "InProgress"
        };
        db.Visits.Add(visit);
        await db.SaveChangesAsync();
        return visit.Id;
    }

    public async Task SetVisitStatusAsync(string status)
    {
        await using var db = CreateDbContext();
        var visit = await db.Visits.SingleAsync(candidate => candidate.TaskId == TaskId);
        if (status == "Completed")
        {
            visit.Status = "Completed";
            visit.CompletedAtUtc = DateTime.UtcNow;
        }
        else if (status == "Abandoned")
        {
            visit.Status = "Abandoned";
            visit.AbandonedAtUtc = DateTime.UtcNow;
            visit.AbandonedByUserId = CreatorId;
            visit.AbandonReason = "Test visit abandonment";
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        await db.SaveChangesAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string GetDisposableLocalConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "MEDITRACK_TEST_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set MEDITRACK_TEST_CONNECTION_STRING to a disposable local PostgreSQL database.");
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        if (!IPAddress.TryParse(parsed.Host, out var address)
            || !IPAddress.IsLoopback(address)
            || parsed.Port != 55433
            || !string.Equals(
                parsed.Database,
                "meditrack_isolated_test",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Visit start integration tests only run against meditrack_isolated_test on loopback port 55433.");
        }

        return connectionString;
    }

    private RepresentativeTasksController CreateController(ApplicationDbContext db) =>
        new(db, NullLogger<RepresentativeTasksController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim("sub", RepresentativeId),
                        new Claim(ClaimTypes.Role, "Representative")
                    ],
                    "test"))
                }
            }
        };

    private CompanyAdminReportsController CreateCompanyAdminController(
        ApplicationDbContext db,
        string? adminUserId = null,
        string? roleClaim = null) =>
        new(db, NullLogger<CompanyAdminReportsController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim("sub", adminUserId ?? CreatorId),
                        new Claim(
                            ClaimTypes.Role,
                            roleClaim ?? "CompanyAdmin")
                    ],
                    "test"))
                }
            }
        };

    private static ApplicationUser NewUser(string role, int companyId)
    {
        var now = DateTime.UtcNow;
        var email = $"visit-test-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Visit start test user",
            CompanyId = companyId,
            Role = role,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    private static Representative NewRepresentative(
        string userId,
        int companyId,
        DateTime now) =>
        new()
        {
            UserId = userId,
            CompanyId = companyId,
            Role = "Representative",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
}
