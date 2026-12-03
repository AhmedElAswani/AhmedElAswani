using System.Security.Claims;
using MediTrack.Api.Contracts;
using MediTrack.Api.Contracts.CompanyAdmin;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MediTrack.Api.Controllers;

[ApiController]
[Route("api/company-admin/medicines")]
[Authorize(Policy = "CompanyAdmin")]
public sealed class CompanyAdminMedicinesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<CompanyAdminMedicinesController> _logger;

    public CompanyAdminMedicinesController(
        ApplicationDbContext context,
        ILogger<CompanyAdminMedicinesController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    [Produces("application/json")]
    [ProducesResponseType(typeof(IReadOnlyList<CompanyAdminMedicineResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListMedicines()
    {
        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var medicines = await _context.Medicines
            .AsNoTracking()
            .Where(medicine => medicine.CompanyId == admin.CompanyId)
            .OrderBy(medicine => medicine.Id)
            .ToListAsync();

        return Ok(medicines.Select(ToResponse).ToList());
    }

    [HttpPost]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminMedicineResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> AddMedicine([FromBody] AddMedicineRequest? request)
    {
        var validationError = ValidateMedicineFields(
            request?.Name,
            request?.Strength,
            request?.DosageForm,
            request?.Description);
        if (validationError != null)
        {
            return validationError;
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var now = DateTime.UtcNow;
        var medicine = new Medicine
        {
            CompanyId = admin.CompanyId,
            Name = request!.Name!.Trim(),
            Strength = NormalizeOptionalText(request.Strength),
            DosageForm = NormalizeOptionalText(request.DosageForm),
            Description = NormalizeOptionalText(request.Description),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        try
        {
            _context.Medicines.Add(medicine);
            await _context.SaveChangesAsync();
            return StatusCode(
                StatusCodes.Status201Created,
                ToResponse(medicine));
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to create a Medicine for company {CompanyId}.",
                admin.CompanyId);
            return OperationFailed();
        }
    }

    [HttpPut("{medicineId:int}")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminMedicineResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateMedicine(
        int medicineId,
        [FromBody] UpdateMedicineRequest? request)
    {
        if (medicineId <= 0)
        {
            return InvalidMedicineId();
        }

        var validationError = ValidateMedicineFields(
            request?.Name,
            request?.Strength,
            request?.DosageForm,
            request?.Description);
        if (validationError != null)
        {
            return validationError;
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var medicine = await FindMedicineAsync(medicineId, admin.CompanyId);
        if (medicine == null)
        {
            return MedicineNotFound();
        }

        medicine.Name = request!.Name!.Trim();
        medicine.Strength = NormalizeOptionalText(request.Strength);
        medicine.DosageForm = NormalizeOptionalText(request.DosageForm);
        medicine.Description = NormalizeOptionalText(request.Description);
        medicine.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            return Ok(ToResponse(medicine));
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to update Medicine {MedicineId}.",
                medicineId);
            return OperationFailed();
        }
    }

    [HttpPost("{medicineId:int}/deactivate")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeactivateMedicine(int medicineId)
    {
        if (medicineId <= 0)
        {
            return InvalidMedicineId();
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var medicine = await FindMedicineAsync(medicineId, admin.CompanyId);
        if (medicine == null)
        {
            return MedicineNotFound();
        }

        medicine.IsActive = false;
        medicine.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to deactivate Medicine {MedicineId}.",
                medicineId);
            return OperationFailed();
        }
    }

    private async Task<Medicine?> FindMedicineAsync(int medicineId, int companyId) =>
        await _context.Medicines.SingleOrDefaultAsync(medicine =>
            medicine.Id == medicineId
            && medicine.CompanyId == companyId);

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

    private static IActionResult? ValidateMedicineFields(
        string? name,
        string? strength,
        string? dosageForm,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_MEDICINE_NAME",
                "A non-empty Medicine name of at most 200 characters is required."));
        }

        if (strength?.Trim().Length > 100)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_MEDICINE_STRENGTH",
                "Medicine strength must be at most 100 characters."));
        }

        if (dosageForm?.Trim().Length > 50)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_MEDICINE_DOSAGE_FORM",
                "Medicine dosage form must be at most 50 characters."));
        }

        if (description?.Trim().Length > 1000)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_MEDICINE_DESCRIPTION",
                "Medicine description must be at most 1000 characters."));
        }

        return null;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static CompanyAdminMedicineResponse ToResponse(Medicine medicine) =>
        new(
            medicine.Id,
            medicine.Name,
            medicine.Strength,
            medicine.DosageForm,
            medicine.Description,
            medicine.IsActive,
            medicine.CreatedAtUtc,
            medicine.UpdatedAtUtc);

    private static BadRequestObjectResult InvalidMedicineId() =>
        new(new ApiErrorResponse(
            "INVALID_MEDICINE_ID",
            "Medicine ID must be a positive integer."));

    private static NotFoundObjectResult MedicineNotFound() =>
        new(new ApiErrorResponse(
            "MEDICINE_NOT_FOUND",
            "Medicine was not found."));

    private IActionResult OperationFailed() =>
        StatusCode(
            StatusCodes.Status500InternalServerError,
            new ApiErrorResponse(
                "MEDICINE_OPERATION_FAILED",
                "The Medicine operation could not be completed."));

    private sealed record CompanyAdminIdentity(string UserId, int CompanyId);
}
