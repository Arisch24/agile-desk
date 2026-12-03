using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Applies EF migrations before the app starts serving, only when Database:MigrateOnStartup is true.
// Off by default so `dotnet build` (OpenAPI generation runs Program.cs) never needs a database.
// shortcut: assumes one app instance; move to a pre-deploy migration bundle if we ever scale out.
public class MigrationService(IServiceProvider services, IConfiguration config) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!config.GetValue<bool>("Database:MigrateOnStartup")) return;

        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
