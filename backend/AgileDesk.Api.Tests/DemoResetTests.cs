using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class DemoResetTests(ApiFactory factory)
{
    private async Task<HttpClient> LogIn(string email, string password)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { email, password })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Only_the_real_Admin_can_reset_and_visitor_data_is_replaced_by_samples()
    {
        var email = $"{Guid.NewGuid():N}@test.example";
        var visitor = factory.CreateClient();
        (await visitor.PostAsJsonAsync("/api/auth/register",
            new { email, password = "Passw0rdTest", displayName = "Visitor" })).EnsureSuccessStatusCode();
        (await visitor.PostAsJsonAsync("/api/tickets", new { subject = "Rude junk", message = "junk" })).EnsureSuccessStatusCode();

        var demoAdmin = await LogIn("demo-admin@agiledesk.example", "DemoAdmin123");
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PostAsync("/api/admin/demo/reset", null)).StatusCode);

        var admin = await LogIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        (await admin.PostAsync("/api/admin/demo/reset", null)).EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        Assert.False(await db.Tickets.AnyAsync(t => t.Subject == "Rude junk"));
        Assert.True(await db.Tickets.AnyAsync(t => t.Subject == "Charged twice this month"));
        Assert.True(await db.Users.AnyAsync(u => u.Email == ApiFactory.AdminEmail));
        await LogIn("demo-agent@agiledesk.example", "DemoAgent123");
    }
}
