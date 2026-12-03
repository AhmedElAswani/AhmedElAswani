#if MEDI_TRACK_ADMIN_BOOTSTRAP
using System.Data;
using MediTrack.AdminBootstrap;
using MediTrack.Api.Data;
using MediTrack.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

return await AdminBootstrap.RunAsync(args);

internal static class AdminBootstrap
{
    private const string ProtectedDatabaseName = "MediTrack";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 1 || args[0] != "create")
        {
            Console.Error.WriteLine(
                "Usage: MediTrack.AdminBootstrap create");
            return 2;
        }

        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Run this tool from an interactive terminal.");
            return 2;
        }

        var configuration = BuildConfiguration();
        var connectionString = GetConnectionString(configuration);
        var connectionDetails = new NpgsqlConnectionStringBuilder(connectionString);
        var databaseName = connectionDetails.Database;
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            Console.Error.WriteLine(
                "The connection string must specify a database name.");
            return 2;
        }

        if (databaseName.Equals(
                ProtectedDatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine(
                "Refusing to target the protected MediTrack database.");
            return 2;
        }

        Console.WriteLine($"Target database: {databaseName}");
        Console.Write("Type the database name to confirm: ");
        if (!string.Equals(
                Console.ReadLine(),
                databaseName,
                StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Database confirmation did not match.");
            return 2;
        }

        return await CreateAsync(connectionString);
    }

    private static IConfigurationRoot BuildConfiguration()
    {
        var root = FindProjectRoot();
        var environmentName =
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Development";

        return new ConfigurationBuilder()
            .SetBasePath(root)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddUserSecrets<ApplicationUser>(optional: true)
            .AddEnvironmentVariables()
            .Build();
    }

    private static string FindProjectRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MediTrack.Api.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Run this tool from the MediTrack repository or one of its subdirectories.");
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'DefaultConnection' was not found.");
        }

        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(parsed.Database))
        {
            throw new InvalidOperationException(
                "The connection string must specify a database name.");
        }

        return connectionString;
    }

    private static async Task<int> CreateAsync(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(
            options => options.UseNpgsql(connectionString));
        services
            .AddIdentityCore<ApplicationUser>(ConfigureIdentity)
            .AddEntityFrameworkStores<ApplicationDbContext>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();
        var pendingMigrations =
            await context.Database.GetPendingMigrationsAsync();
        if (!appliedMigrations.Any() || pendingMigrations.Any())
        {
            Console.Error.WriteLine(
                "Apply all PostgreSQL migrations before creating the SystemAdmin.");
            return 1;
        }

        var email = ReadRequiredLine("Initial admin email: ");
        var fullName = ReadRequiredLine("Initial admin full name: ");
        if (fullName.Length > 150)
        {
            Console.Error.WriteLine("Full name cannot exceed 150 characters.");
            return 1;
        }

        var password = ReadPassword("Initial admin password: ");
        var confirmation = ReadPassword("Confirm password: ");
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Passwords did not match.");
            return 1;
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        if (await userManager.Users.AnyAsync())
        {
            await transaction.RollbackAsync();
            Console.Error.WriteLine(
                "Refusing to create an admin: AspNetUsers is not empty.");
            return 1;
        }

        var now = DateTime.UtcNow;
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Role = "SystemAdmin",
            CompanyId = null,
            FullName = fullName,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            WriteIdentityErrors(result);
            return 1;
        }

        await transaction.CommitAsync();
        Console.WriteLine("SystemAdmin created.");
        return 0;
    }

    private static void ConfigureIdentity(IdentityOptions options)
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    }

    private static string ReadRequiredLine(string prompt)
    {
        Console.Write(prompt);
        var value = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("A value is required.");
        }

        return value;
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        var password = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }
    }

    private static void WriteIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            Console.Error.WriteLine($"{error.Code}: {error.Description}");
        }
    }
}
#endif
