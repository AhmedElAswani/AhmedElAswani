using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Controllers;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Task = System.Threading.Tasks.Task;

namespace MediTrack.Api.Tests;

public sealed class CompanyAdminMedicineManagementTests
{
    [Fact]
    public async Task AddAndUpdateMedicineTrimAndPersistConfiguredFields()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.CreatorId);

        var addResult = await controller.AddMedicine(new AddMedicineRequest(
            "  Product  ",
            "  10 mg ",
            " Tablet ",
            "  Description  "));
        var added = Assert.IsType<CompanyAdminMedicineResponse>(
            Assert.IsType<ObjectResult>(addResult).Value);
        Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(addResult).StatusCode);
        Assert.Equal("Product", added.Name);
        Assert.Equal("10 mg", added.Strength);
        Assert.Equal("Tablet", added.DosageForm);
        Assert.Equal("Description", added.Description);
        Assert.True(added.IsActive);
        Assert.Equal(added.CreatedAtUtc, added.UpdatedAtUtc);

        var updateResult = await controller.UpdateMedicine(
            added.Id,
            new UpdateMedicineRequest(" Updated ", " 20 mg ", " Capsule ", " Updated details "));
        var updated = Assert.IsType<CompanyAdminMedicineResponse>(
            Assert.IsType<OkObjectResult>(updateResult).Value);
        Assert.Equal("Updated", updated.Name);
        Assert.Equal("20 mg", updated.Strength);
        Assert.Equal("Capsule", updated.DosageForm);
        Assert.Equal("Updated details", updated.Description);
        Assert.True(updated.UpdatedAtUtc > added.UpdatedAtUtc);

        db.ChangeTracker.Clear();
        var stored = await db.Medicines.SingleAsync(medicine => medicine.Id == added.Id);
        Assert.Equal(scenario.CompanyId, stored.CompanyId);
        PostgreSqlTestAssertions.EqualTimestamp(added.CreatedAtUtc, stored.CreatedAtUtc);
        Assert.True(stored.IsActive);
    }

    [Fact]
    public async Task AddAndUpdateRejectFieldsOutsideMedicineConfiguration()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.CreatorId);
        var addRequests = new[]
        {
            (new AddMedicineRequest(" ", null, null, null), "INVALID_MEDICINE_NAME"),
            (new AddMedicineRequest(new string('n', 201), null, null, null), "INVALID_MEDICINE_NAME"),
            (new AddMedicineRequest("Name", new string('s', 101), null, null), "INVALID_MEDICINE_STRENGTH"),
            (new AddMedicineRequest("Name", null, new string('f', 51), null), "INVALID_MEDICINE_DOSAGE_FORM"),
            (new AddMedicineRequest("Name", null, null, new string('d', 1001)), "INVALID_MEDICINE_DESCRIPTION")
        };
        foreach (var (request, code) in addRequests)
        {
            AssertBadRequest(await controller.AddMedicine(request), code);
        }

        var updateRequests = new[]
        {
            (new UpdateMedicineRequest(null, null, null, null), "INVALID_MEDICINE_NAME"),
            (new UpdateMedicineRequest("Name", new string('s', 101), null, null), "INVALID_MEDICINE_STRENGTH"),
            (new UpdateMedicineRequest("Name", null, new string('f', 51), null), "INVALID_MEDICINE_DOSAGE_FORM"),
            (new UpdateMedicineRequest("Name", null, null, new string('d', 1001)), "INVALID_MEDICINE_DESCRIPTION")
        };
        foreach (var (request, code) in updateRequests)
        {
            AssertBadRequest(
                await controller.UpdateMedicine(scenario.TaskId, request),
                code);
        }
    }

    [Fact]
    public async Task ListAndMutationsAreCompanyScopedAndDeactivationPreservesTaskLinks()
    {
        await using var scenario = await VisitStartScenario.CreateAsync();
        await using var db = scenario.CreateDbContext();
        var controller = CreateController(db, scenario.CreatorId);
        var addResult = await controller.AddMedicine(new AddMedicineRequest(
            "Company medicine",
            null,
            null,
            null));
        var ownMedicine = Assert.IsType<CompanyAdminMedicineResponse>(
            Assert.IsType<ObjectResult>(addResult).Value);
        db.TaskMedicines.Add(new TaskMedicine
        {
            CompanyId = scenario.CompanyId,
            TaskId = scenario.TaskId,
            MedicineId = ownMedicine.Id
        });

        var now = DateTime.UtcNow;
        var foreignCompany = new Company
        {
            Name = $"Foreign medicine test {Guid.NewGuid():N}",
            TimeZoneId = "UTC",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Companies.Add(foreignCompany);
        await db.SaveChangesAsync();
        var foreignMedicine = new Medicine
        {
            CompanyId = foreignCompany.Id,
            Name = "Foreign medicine",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Medicines.Add(foreignMedicine);
        await db.SaveChangesAsync();

        var listResult = Assert.IsType<OkObjectResult>(
            await controller.ListMedicines());
        var listedMedicines = Assert.IsAssignableFrom<IEnumerable<CompanyAdminMedicineResponse>>(
            listResult.Value);
        Assert.Contains(listedMedicines, medicine => medicine.Id == ownMedicine.Id);
        Assert.DoesNotContain(listedMedicines, medicine => medicine.Id == foreignMedicine.Id);

        AssertNotFound(
            await controller.UpdateMedicine(
                foreignMedicine.Id,
                new UpdateMedicineRequest("Changed", null, null, null)));
        AssertNotFound(await controller.DeactivateMedicine(foreignMedicine.Id));

        Assert.IsType<NoContentResult>(
            await controller.DeactivateMedicine(ownMedicine.Id));
        db.ChangeTracker.Clear();
        var storedMedicine = await db.Medicines.SingleAsync(
            medicine => medicine.Id == ownMedicine.Id);
        Assert.False(storedMedicine.IsActive);
        Assert.True(storedMedicine.UpdatedAtUtc >= ownMedicine.UpdatedAtUtc);
        Assert.True(await db.TaskMedicines.AnyAsync(link =>
            link.CompanyId == scenario.CompanyId
            && link.TaskId == scenario.TaskId
            && link.MedicineId == ownMedicine.Id));

        var afterDeactivation = Assert.IsType<OkObjectResult>(
            await controller.ListMedicines());
        var finalList = Assert.IsAssignableFrom<IEnumerable<CompanyAdminMedicineResponse>>(
            afterDeactivation.Value);
        Assert.Contains(finalList, medicine =>
            medicine.Id == ownMedicine.Id && !medicine.IsActive);
    }

    private static CompanyAdminMedicinesController CreateController(
        ApplicationDbContext db,
        string userId)
    {
        var controller = new CompanyAdminMedicinesController(
            db,
            NullLogger<CompanyAdminMedicinesController>.Instance);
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

    private static void AssertBadRequest(IActionResult result, string expectedCode)
    {
        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(
            expectedCode,
            Assert.IsType<ApiErrorResponse>(badRequest.Value).Code);
    }

    private static void AssertNotFound(IActionResult result)
    {
        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal(
            "MEDICINE_NOT_FOUND",
            Assert.IsType<ApiErrorResponse>(notFound.Value).Code);
    }
}
