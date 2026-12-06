using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class SettingsTests(ApiFactory factory)
{
    private const string Url = "/api/admin/settings/llm";

    private async Task<HttpClient> RealAdmin()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Demo_Admin_and_Agent_get_403_on_every_endpoint()
    {
        foreach (var role in new[] { Roles.Admin, Roles.Agent })
        {
            var c = await factory.As(role);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(Url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync(Url, new { apiKey = "new-key-1" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync(Url + "/test", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.DeleteAsync(Url)).StatusCode);
        }
    }

    [Fact]
    public async Task Save_switches_the_key_and_Delete_falls_back_to_env_without_ever_returning_the_key()
    {
        var admin = await RealAdmin();
        var before = (await admin.GetFromJsonAsync<LlmSettingsResponse>(Url))!;
        Assert.Equal("Environment", before.Source);

        var put = await admin.PutAsJsonAsync(Url, new { apiKey = "  new-key-AB12  " });
        var body = await put.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.DoesNotContain("new-key-AB12", body);
        Assert.Contains("AB12", body);

        var llm = factory.Services.GetRequiredService<LlmClients>();
        llm.Chat();
        Assert.Contains("new-key-AB12", factory.BuiltWithKeys);

        // Stored encrypted, not as text.
        using (var scope = factory.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AppSettings
                .Where(x => x.Key == LlmClients.SettingKey).Select(x => x.Value).SingleAsync();
            Assert.DoesNotContain("new-key-AB12", stored);
        }

        var del = (await (await admin.DeleteAsync(Url)).Content.ReadFromJsonAsync<LlmSettingsResponse>())!;
        Assert.Equal("Environment", del.Source);
        var built = factory.BuiltWithKeys.Count;
        llm.Chat();
        Assert.Equal("test-key", llm.CurrentKey());
    }

    [Fact]
    public async Task A_key_the_provider_rejects_is_not_saved()
    {
        var admin = await RealAdmin();
        var put = await admin.PutAsJsonAsync(Url, new { apiKey = "bad-key-0000" });
        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.DoesNotContain("bad-key-0000", await put.Content.ReadAsStringAsync());
        Assert.Equal("Environment", (await admin.GetFromJsonAsync<LlmSettingsResponse>(Url))!.Source);
    }

    [Fact]
    public async Task A_key_over_the_length_limit_or_with_spaces_is_400()
    {
        var admin = await RealAdmin();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Url, new { apiKey = new string('a', 201) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Url, new { apiKey = "two words" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Url, new { apiKey = "   " })).StatusCode);
    }

    [Fact]
    public async Task Test_endpoint_checks_the_current_key()
    {
        var admin = await RealAdmin();
        var res = (await (await admin.PostAsync(Url + "/test", null)).Content.ReadFromJsonAsync<LlmKeyTestResponse>())!;
        Assert.True(res.Ok);
    }

    [Fact]
    public async Task Me_says_whether_the_account_is_demo()
    {
        var demo = await factory.As(Roles.Admin);
        Assert.True((await demo.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.IsDemo);
        var real = await RealAdmin();
        Assert.False((await real.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.IsDemo);
    }
}
