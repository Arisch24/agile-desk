using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class AuthTests(ApiFactory factory)
{
    private const string Password = "Passw0rdTest";

    private static string NewEmail() => $"{Guid.NewGuid():N}@test.example";

    private static Task<HttpResponseMessage> Register(HttpClient c, string email, string password = Password, string name = "Pat") =>
        c.PostAsJsonAsync("/api/auth/register", new { email, password, displayName = name });

    private static Task<HttpResponseMessage> Login(HttpClient c, string email, string password) =>
        c.PostAsJsonAsync("/api/auth/login", new { email, password });

    [Fact]
    public async Task Register_signs_in_a_Customer()
    {
        var client = factory.CreateClient();
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.OK, (await Register(client, email)).StatusCode);

        var me = await client.GetFromJsonAsync<MeResponse>("/api/auth/me");
        Assert.Equal(new MeResponse(me!.Id, email, "Pat", "Customer"), me);
    }

    [Fact]
    public async Task Duplicate_email_is_400()
    {
        var email = NewEmail();
        await Register(factory.CreateClient(), email);

        var again = await Register(factory.CreateClient(), email);

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Weak_password_and_blank_name_are_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Register(factory.CreateClient(), NewEmail(), "short")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Register(factory.CreateClient(), NewEmail(), name: "   ")).StatusCode);
    }

    [Fact]
    public async Task Login_wrong_password_is_401_and_correct_password_sets_cookie()
    {
        var email = NewEmail();
        await Register(factory.CreateClient(), email);
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, email, "Wrong-Pass-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Login(client, email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Anonymous_me_is_401_not_a_redirect()
    {
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Logout_clears_the_session()
    {
        var client = factory.CreateClient();
        await Register(client, NewEmail());

        await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Repeated_bad_logins_lock_the_account_out_with_the_same_401()
    {
        var email = NewEmail();
        await Register(factory.CreateClient(), email);
        var client = factory.CreateClient();

        for (var i = 0; i < 5; i++) await Login(client, email, "Wrong-Pass-1");

        // Locked out: even the correct password is refused, with the same status as a bad one.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, email, Password)).StatusCode);
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Agent")]
    [InlineData("Admin")]
    public async Task Each_demo_account_is_seeded_with_its_Role_and_can_log_in(string role)
    {
        var client = await factory.As(role);

        Assert.Equal(role, (await client.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Role);
    }

    [Fact]
    public async Task Demo_accounts_are_listed_publicly_one_per_Role()
    {
        var accounts = await factory.CreateClient().GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");

        Assert.Equal(["Admin", "Agent", "Customer"], accounts!.Select(a => a.Role).Order());
    }

    [Fact]
    public async Task Admin_is_seeded_from_config()
    {
        var client = factory.CreateClient();

        await Login(client, ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Equal("Admin", (await client.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Role);
    }

    [Fact]
    public async Task Missing_Admin_config_seeds_no_Admin_and_does_not_throw()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var before = (await users.GetUsersInRoleAsync("Admin")).Count;
        var config = new ConfigurationBuilder().Build();

        await Seeder.SeedAsync(users, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(), scope.ServiceProvider.GetRequiredService<AppDbContext>(), config, NullLogger.Instance);

        Assert.Equal(before, (await users.GetUsersInRoleAsync("Admin")).Count);
    }

    [Fact]
    public async Task Demo_accounts_are_flagged_demo_and_the_real_Admin_is_not()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        Assert.True((await users.FindByEmailAsync("demo-agent@agiledesk.example"))!.IsDemo);
        Assert.False((await users.FindByEmailAsync(ApiFactory.AdminEmail))!.IsDemo);
    }

    [Fact]
    public async Task Demo_disabled_lists_no_accounts_and_seeds_none()
    {
        var disabled = factory.WithWebHostBuilder(b => b.UseSetting("Demo:Enabled", "false"));
        var accounts = await disabled.CreateClient().GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");
        Assert.Empty(accounts!);

        using var scope = factory.Services.CreateScope();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Seed:DemoAccounts:0:Role"] = "Agent",
            ["Seed:DemoAccounts:0:DisplayName"] = "Should Not Exist",
            ["Seed:DemoAccounts:0:Email"] = "should-not-exist@test.example",
            ["Seed:DemoAccounts:0:Password"] = "Passw0rdTest",
        }).Build(); // Demo:Enabled unset = off
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        await Seeder.SeedAsync(users, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(), scope.ServiceProvider.GetRequiredService<AppDbContext>(), config, NullLogger.Instance);

        Assert.Null(await users.FindByEmailAsync("should-not-exist@test.example"));
    }

    [Fact]
    public async Task Only_login_and_register_are_rate_limited_and_the_429_has_a_body()
    {
        var client = factory
            .WithWebHostBuilder(b => b.UseSetting("RateLimit:AuthPerMinute", "3"))
            .CreateClient();

        // Page-load endpoints never hit the limit, however often they are called.
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/demo-accounts")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        }

        HttpResponseMessage? limited = null;
        for (var i = 0; i < 6 && limited is null; i++)
        {
            var res = await Login(client, NewEmail(), "Wrong-Pass-1");
            if (res.StatusCode == HttpStatusCode.TooManyRequests) limited = res;
        }

        Assert.NotNull(limited);
        Assert.Contains("Too many attempts", await limited!.Content.ReadAsStringAsync());
    }
}
