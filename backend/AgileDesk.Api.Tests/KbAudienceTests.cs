using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Pgvector;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class KbAudienceTests(ApiFactory factory)
{
    private async Task<HttpClient> RealAdmin()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<KbArticleDetail> Create(HttpClient admin, string title, string body, string? audience = null)
    {
        var res = await admin.PostAsJsonAsync("/api/admin/kb", new { title, body, audience = audience ?? "Internal" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var row = (await res.Content.ReadFromJsonAsync<KbArticleRow>())!;
        KbArticleDetail? a = null;
        for (var i = 0; i < 200; i++)
        {
            a = await admin.GetFromJsonAsync<KbArticleDetail>($"/api/admin/kb/{row.Id}");
            if (a!.Status != KbStatus.Pending) break;
            await Task.Delay(50);
        }
        return a!;
    }

    [Fact]
    public async Task New_Articles_are_Internal_and_an_Admin_can_make_them_Public()
    {
        var admin = await RealAdmin();
        var a = await Create(admin, $"Article {Guid.NewGuid():N}", "Warranty lasts two years.");
        Assert.Equal(KbAudience.Internal, a.Audience);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/kb/{a.Id}/audience", new { audience = "Public" })).StatusCode);
        Assert.Equal(KbAudience.Public, (await admin.GetFromJsonAsync<KbArticleDetail>($"/api/admin/kb/{a.Id}"))!.Audience);
    }

    [Fact]
    public async Task Only_an_Admin_can_change_the_audience_and_seeded_Articles_are_Public()
    {
        var agent = await factory.As(Roles.Agent);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PutAsJsonAsync("/api/admin/kb/1/audience", new { audience = "Public" })).StatusCode);

        var demo = await factory.As(Roles.Admin);
        var seeded = (await demo.GetFromJsonAsync<List<KbArticleRow>>("/api/admin/kb"))!.First(r => r.IsDemo && !r.CanDelete);
        Assert.Equal(KbAudience.Public, seeded.Audience);
        Assert.Equal(HttpStatusCode.Forbidden, (await demo.PutAsJsonAsync($"/api/admin/kb/{seeded.Id}/audience", new { audience = "Internal" })).StatusCode);
    }

    [Fact]
    public async Task Public_only_retrieval_excludes_Internal_Articles_and_drafts_use_both()
    {
        var admin = await RealAdmin();
        var word = $"zephyrquartz{Guid.NewGuid():N}";
        var internalA = await Create(admin, $"Article {Guid.NewGuid():N}", $"{word} secret escalation path", "Internal");
        var publicA = await Create(admin, $"Article {Guid.NewGuid():N}", $"{word} public escalation path", "Public");
        Assert.Equal(KbStatus.Ready, internalA.Status);
        Assert.Equal(KbStatus.Ready, publicA.Status);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cfg = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var q = new Vector(FakeEmbeddingGenerator.Embed($"{word} escalation path"));

        var both = await KbRetrieval.FindAsync(db, q, cfg, default);
        var pub = await KbRetrieval.FindAsync(db, q, cfg, default, KbAudience.Public);

        Assert.Contains(both, h => h.ArticleId == internalA.Id);
        Assert.Contains(pub, h => h.ArticleId == publicA.Id);
        Assert.DoesNotContain(pub, h => h.ArticleId == internalA.Id);
    }
}
