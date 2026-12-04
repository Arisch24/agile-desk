using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Applies EF migrations, then seeds, before the app starts serving, only when Database:MigrateOnStartup is true.
// Off by default so `dotnet build` (OpenAPI generation runs Program.cs) never needs a database.
// shortcut: assumes one app instance; move to a pre-deploy migration bundle if we ever scale out.
public class MigrationService(IServiceProvider services, IConfiguration config, ILogger<MigrationService> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!config.GetValue<bool>("Database:MigrateOnStartup")) return;

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(ct);
        await Seeder.SeedAsync(
            sp.GetRequiredService<UserManager<AppUser>>(),
            sp.GetRequiredService<RoleManager<IdentityRole>>(),
            db,
            config,
            logger);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
