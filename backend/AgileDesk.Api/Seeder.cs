using Microsoft.AspNetCore.Identity;

namespace AgileDesk.Api;

// A public demo login, listed on the login page. Distinct from the secret-backed real Admin.
public class DemoAccount
{
    public string Role { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";

    public static List<DemoAccount> FromConfig(IConfiguration config) =>
        config.GetSection("Seed:DemoAccounts").Get<List<DemoAccount>>() ?? [];
}

public static class Seeder
{
    // Idempotent: creates missing Roles and accounts, never resets an existing account.
    public static async Task SeedAsync(
        UserManager<AppUser> users, RoleManager<IdentityRole> roles, IConfiguration config, ILogger logger)
    {
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)));

        var adminEmail = config["Seed:AdminEmail"];
        var adminPassword = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword not set; no Admin seeded.");
        else
            await EnsureAsync(users, adminEmail, adminPassword, "Admin", Roles.Admin);

        // Public on purpose: the login page lists these so anyone can try each Role.
        foreach (var demo in DemoAccount.FromConfig(config))
            await EnsureAsync(users, demo.Email, demo.Password, demo.DisplayName, demo.Role);
    }

    private static async Task EnsureAsync(
        UserManager<AppUser> users, string email, string password, string displayName, string role)
    {
        if (await users.FindByEmailAsync(email) is not null) return;
        if (!Roles.All.Contains(role)) throw new InvalidOperationException($"Unknown Role '{role}' in seed config.");

        var user = new AppUser { UserName = email, Email = email, DisplayName = displayName };
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "Seeding failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
