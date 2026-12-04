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
[Route("api/company-admin/clients")]
[Authorize(Policy = "CompanyAdmin")]
public sealed class CompanyAdminClientsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<CompanyAdminClientsController> _logger;

    public CompanyAdminClientsController(
        ApplicationDbContext context,
        ILogger<CompanyAdminClientsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    [Produces("application/json")]
    [ProducesResponseType(typeof(IReadOnlyList<CompanyAdminClientResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListClients()
    {
        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var clients = await _context.Customers
            .AsNoTracking()
            .Where(client => client.CompanyId == admin.CompanyId)
            .OrderBy(client => client.Name)
            .ThenBy(client => client.Id)
            .ToListAsync();

        return Ok(clients.Select(ToResponse).ToArray());
    }

    [HttpPost]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminClientResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> AddClient([FromBody] AddClientRequest? request)
    {
        var validationError = ValidateClientFields(
            request?.Name,
            request?.Address,
            request?.Phone);
        if (validationError != null)
        {
            return validationError;
        }

        validationError = ValidateLocation(request?.Latitude, request?.Longitude);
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
        var client = new Customer
        {
            CompanyId = admin.CompanyId,
            Name = request!.Name!.Trim(),
            Address = NormalizeOptionalText(request.Address),
            Phone = NormalizeOptionalText(request.Phone),
            Latitude = RoundCoordinate(request.Latitude!.Value),
            Longitude = RoundCoordinate(request.Longitude!.Value),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        try
        {
            _context.Customers.Add(client);
            await _context.SaveChangesAsync();
            return StatusCode(
                StatusCodes.Status201Created,
                ToResponse(client));
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to create a Client for company {CompanyId}.",
                admin.CompanyId);
            return OperationFailed();
        }
    }

    [HttpPut("{clientId:int}")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminClientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateClient(
        int clientId,
        [FromBody] UpdateClientRequest? request)
    {
        if (clientId <= 0)
        {
            return InvalidClientId();
        }

        var validationError = ValidateClientFields(
            request?.Name,
            request?.Address,
            request?.Phone);
        if (validationError != null)
        {
            return validationError;
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var client = await FindClientAsync(clientId, admin.CompanyId);
        if (client == null)
        {
            return ClientNotFound();
        }

        client.Name = request!.Name!.Trim();
        client.Address = NormalizeOptionalText(request.Address);
        client.Phone = NormalizeOptionalText(request.Phone);
        client.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            return Ok(ToResponse(client));
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to update Client {ClientId}.",
                clientId);
            return OperationFailed();
        }
    }

    [HttpPut("{clientId:int}/location")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(CompanyAdminClientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateClientLocation(
        int clientId,
        [FromBody] UpdateClientLocationRequest? request)
    {
        if (clientId <= 0)
        {
            return InvalidClientId();
        }

        var validationError = ValidateLocation(
            request?.Latitude,
            request?.Longitude);
        if (validationError != null)
        {
            return validationError;
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        var client = await FindClientAsync(clientId, admin.CompanyId);
        if (client == null)
        {
            return ClientNotFound();
        }

        client.Latitude = RoundCoordinate(request!.Latitude!.Value);
        client.Longitude = RoundCoordinate(request.Longitude!.Value);
        client.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            return Ok(ToResponse(client));
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(
                exception,
                "Failed to update the location for Client {ClientId}.",
                clientId);
            return OperationFailed();
        }
    }

    [HttpPost("{clientId:int}/deactivate")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeactivateClient(int clientId)
    {
        if (clientId <= 0)
        {
            return InvalidClientId();
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                SELECT 1
                FROM "Customers"
                WHERE "Id" = {clientId}
                  AND "CompanyId" = {admin.CompanyId}
                FOR UPDATE
                """);

            var client = await FindClientAsync(clientId, admin.CompanyId);
            if (client == null)
            {
                await transaction.RollbackAsync();
                return ClientNotFound();
            }

            client.IsActive = false;
            client.UpdatedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return NoContent();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogError(
                exception,
                "Failed to deactivate Client {ClientId}.",
                clientId);
            return OperationFailed();
        }
    }

    [HttpPost("{clientId:int}/activate")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ActivateClient(int clientId)
    {
        if (clientId <= 0)
        {
            return InvalidClientId();
        }

        var adminResult = await GetCompanyAdminAsync();
        if (adminResult.Value is not CompanyAdminIdentity admin)
        {
            return adminResult.Result!;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                SELECT 1
                FROM "Customers"
                WHERE "Id" = {clientId}
                  AND "CompanyId" = {admin.CompanyId}
                FOR UPDATE
                """);

            var client = await FindClientAsync(clientId, admin.CompanyId);
            if (client is null)
            {
                await transaction.RollbackAsync();
                return ClientNotFound();
            }

            client.IsActive = true;
            client.UpdatedAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return NoContent();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            _logger.LogError(
                exception,
                "Failed to activate Client {ClientId}.",
                clientId);
            return OperationFailed();
        }
    }

    private async Task<Customer?> FindClientAsync(int clientId, int companyId) =>
        await _context.Customers.SingleOrDefaultAsync(client =>
            client.Id == clientId
            && client.CompanyId == companyId);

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

    private static IActionResult? ValidateClientFields(
        string? name,
        string? address,
        string? phone)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_CLIENT_NAME",
                "A non-empty Client name of at most 200 characters is required."));
        }

        if (address?.Trim().Length > 300)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_CLIENT_ADDRESS",
                "Client address must be at most 300 characters."));
        }

        if (phone?.Trim().Length > 30)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_CLIENT_PHONE",
                "Client phone must be at most 30 characters."));
        }

        return null;
    }

    private static IActionResult? ValidateLocation(
        decimal? latitude,
        decimal? longitude)
    {
        if (!latitude.HasValue || !longitude.HasValue)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_CLIENT_LOCATION",
                "Latitude and longitude are both required."));
        }

        if (latitude.Value < -90m || latitude.Value > 90m
            || longitude.Value < -180m || longitude.Value > 180m)
        {
            return new BadRequestObjectResult(new ApiErrorResponse(
                "INVALID_CLIENT_LOCATION",
                "Latitude or longitude is outside its valid range."));
        }

        return null;
    }

    private static decimal RoundCoordinate(decimal value) =>
        decimal.Round(value, 6, MidpointRounding.AwayFromZero);

    private static string? NormalizeOptionalText(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static CompanyAdminClientResponse ToResponse(Customer client) =>
        new(
            client.Id,
            client.Name,
            client.Address,
            client.Phone,
            client.Latitude,
            client.Longitude,
            client.IsActive,
            client.CreatedAtUtc,
            client.UpdatedAtUtc);

    private static BadRequestObjectResult InvalidClientId() =>
        new(new ApiErrorResponse(
            "INVALID_CLIENT_ID",
            "Client ID must be a positive integer."));

    private static NotFoundObjectResult ClientNotFound() =>
        new(new ApiErrorResponse(
            "CLIENT_NOT_FOUND",
            "Client was not found."));

    private IActionResult OperationFailed() =>
        StatusCode(
            StatusCodes.Status500InternalServerError,
            new ApiErrorResponse(
                "CLIENT_OPERATION_FAILED",
                "The Client operation could not be completed."));

    private sealed record CompanyAdminIdentity(string UserId, int CompanyId);
}
