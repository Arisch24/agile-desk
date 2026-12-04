using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class KbTests(ApiFactory factory)
{
    private async Task<HttpClient> RealAdmin()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }))
            .EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<KbArticleRow> Create(HttpClient admin, string title, string body = "Refunds take five days.")
    {
        var res = await admin.PostAsJsonAsync("/api/admin/kb", new { title, body });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<KbArticleRow>())!;
    }

    // Waits until the background worker has finished with the Article (Ready or Failed).
    private static async Task<KbArticleDetail> Settled(HttpClient admin, int id)
    {
        KbArticleDetail? a = null;
        for (var i = 0; i < 200; i++)
        {
            a = await admin.GetFromJsonAsync<KbArticleDetail>($"/api/admin/kb/{id}");
            if (a!.Status != KbStatus.Pending) break;
            await Task.Delay(50);
        }
        return a!;
    }

    private static string Title() => $"Article {Guid.NewGuid():N}";

    [Fact]
    public async Task An_Admin_uploads_an_Article_and_it_becomes_Ready_with_chunks()
    {
        var admin = await RealAdmin();
        var created = await Create(admin, Title(), "# Refunds\n\nWithin 14 days.\n\n## Cards\n\nAny card.");

        Assert.Equal(KbStatus.Pending, created.Status);
        var done = await Settled(admin, created.Id);
        Assert.Equal(KbStatus.Ready, done.Status);
        Assert.Equal(2, done.Chunks);
        Assert.Contains("Within 14 days.", done.Body);
        Assert.Contains(await admin.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb") ?? [], r => r.Id == created.Id);
    }

    [Fact]
    public async Task Only_Admins_manage_the_Knowledge_Base()
    {
        var agent = await factory.As("Agent");
        var customer = await factory.As("Customer");

        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/api/admin/kb")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/admin/kb")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/api/admin/kb", new { title = "x", body = "y" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/admin/kb")).StatusCode);
    }

    [Fact]
    public async Task Blank_or_oversized_input_is_a_400()
    {
        var admin = await RealAdmin();
        var tooLong = factory.WithWebHostBuilder(b => b.UseSetting("Kb:MaxArticleChars", "10"));
        var other = tooLong.CreateClient();
        (await other.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/kb", new { title = " ", body = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/kb", new { title = "x", body = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/admin/kb", new { title = "x", body = new string('a', 11) })).StatusCode);
    }

    [Fact]
    public async Task A_failing_embedder_fails_the_Article_after_three_attempts_but_keeps_it_listed()
    {
        var admin = await RealAdmin();
        var title = Title();
        factory.Embeddings.FailWhen(t => t.Contains(title));
        try
        {
            var created = await Create(admin, title);
            var done = await Settled(admin, created.Id);

            Assert.Equal(KbStatus.Failed, done.Status);
            Assert.Contains("unavailable", done.Error);
            Assert.Contains(await admin.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb") ?? [], r => r.Id == created.Id);
        }
        finally { factory.Embeddings.FailWhen(null); }
    }

    [Fact]
    public async Task A_wrong_embedding_size_fails_the_Article_and_names_the_expected_size()
    {
        var admin = await RealAdmin();
        factory.Embeddings.DimensionsOverride = 3072;
        try
        {
            var done = await Settled(admin, (await Create(admin, Title())).Id);

            Assert.Equal(KbStatus.Failed, done.Status);
            Assert.Contains("768", done.Error);
        }
        finally { factory.Embeddings.DimensionsOverride = null; }
    }

    [Fact]
    public async Task A_demo_Admin_deletes_its_own_Articles_but_not_real_or_seeded_ones()
    {
        var real = await RealAdmin();
        var demo = await factory.As("Admin");
        var realArticle = await Create(real, Title());
        var mine = await Create(demo, Title());
        var seeded = (await demo.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb"))!.First(r => r.IsDemo && !r.CanDelete);

        Assert.True(mine.IsDemo);
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.DeleteAsync($"/api/admin/kb/{realArticle.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.DeleteAsync($"/api/admin/kb/{seeded.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await demo.DeleteAsync($"/api/admin/kb/{mine.Id}")).StatusCode);
        Assert.False((await demo.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb"))!.Single(r => r.Id == realArticle.Id).CanDelete);
    }

    [Fact]
    public async Task A_real_Admin_deletes_anything_and_the_chunks_go_with_it()
    {
        var admin = await RealAdmin();
        var a = await Create(admin, Title());
        await Settled(admin, a.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/kb/{a.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/kb/{a.Id}")).StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().KbChunks.AnyAsync(c => c.ArticleId == a.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/kb/{a.Id}")).StatusCode);
    }

    [Fact]
    public async Task Uploads_are_capped_per_Admin_per_day()
    {
        var host = factory.WithWebHostBuilder(b => b.UseSetting("Limits:KbUploadsPerDay", "1"));
        var admin = host.CreateClient();
        var email = $"{Guid.NewGuid():N}@test.example";
        var real = await RealAdmin();
        (await real.PostAsJsonAsync("/api/admin/staff", new { email, displayName = "Second", password = "Passw0rdTest" })).EnsureSuccessStatusCode();
        var promote = (await real.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!.Single(r => r.Email == email);
        (await real.PostAsync($"/api/admin/staff/{promote.Id}/promote", null)).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/auth/login", new { email, password = "Passw0rdTest" })).EnsureSuccessStatusCode();

        (await admin.PostAsJsonAsync("/api/admin/kb", new { title = Title(), body = "one" })).EnsureSuccessStatusCode();
        var second = await admin.PostAsJsonAsync("/api/admin/kb", new { title = Title(), body = "two" });

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Contains("limit of 1 uploads", await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Demo_Admins_share_one_upload_pool_even_when_one_mints_another()
    {
        var host = factory.WithWebHostBuilder(b => b.UseSetting("Limits:KbUploadsPerDay", "1"));
        var demo = host.CreateClient();
        var accounts = await demo.GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");
        var login = accounts!.Single(a => a.Role == "Admin");
        (await demo.PostAsJsonAsync("/api/auth/login", new { login.Email, login.Password })).EnsureSuccessStatusCode();
        var email = $"{Guid.NewGuid():N}@test.example";
        (await demo.PostAsJsonAsync("/api/admin/staff", new { email, displayName = "Minted", password = "Passw0rdTest" })).EnsureSuccessStatusCode();
        var minted = (await demo.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!.Single(r => r.Email == email);
        (await demo.PostAsync($"/api/admin/staff/{minted.Id}/promote", null)).EnsureSuccessStatusCode();
        var other = host.CreateClient();
        (await other.PostAsJsonAsync("/api/auth/login", new { email, password = "Passw0rdTest" })).EnsureSuccessStatusCode();

        // Earlier tests may already have used today's demo pool; the first upload may or may not fit, the next never does.
        await demo.PostAsJsonAsync("/api/admin/kb", new { title = Title(), body = "one" });
        var second = await other.PostAsJsonAsync("/api/admin/kb", new { title = Title(), body = "two" });

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    [Fact]
    public async Task The_demo_Articles_are_seeded_and_get_embedded()
    {
        var admin = await RealAdmin();
        var seeded = (await admin.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb"))!.Where(r => r.IsDemo && !r.Title.StartsWith("Article ")).ToList();

        Assert.Equal(4, seeded.Count);
        Assert.Contains(seeded, r => r.Title == "Refunds and billing cycles");
        foreach (var r in seeded) Assert.Equal(KbStatus.Ready, (await Settled(admin, r.Id)).Status);
    }

    [Fact]
    public async Task At_the_global_cap_an_Article_stays_Pending_and_the_embedder_is_not_called()
    {
        var admin = await RealAdmin();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.LlmUsages.ExecuteDeleteAsync();
            db.LlmUsages.Add(new LlmUsage { Day = DateOnly.FromDateTime(DateTime.UtcNow), Calls = 100000 });
            await db.SaveChangesAsync();
        }
        var articleId = 0;
        try
        {
            var before = factory.Embeddings.Calls;
            var created = await Create(admin, Title());
            articleId = created.Id;
            await Task.Delay(500);

            var a = await admin.GetFromJsonAsync<KbArticleDetail>($"/api/admin/kb/{created.Id}");
            Assert.Equal(KbStatus.Pending, a!.Status);
            Assert.Equal(before, factory.Embeddings.Calls);
        }
        finally
        {
            // A Pending Article left behind would be re-embedded by the next host's startup sweep and eat its LLM budget.
            if (articleId != 0) await admin.DeleteAsync($"/api/admin/kb/{articleId}");
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().LlmUsages.ExecuteDeleteAsync();
        }
    }
}
