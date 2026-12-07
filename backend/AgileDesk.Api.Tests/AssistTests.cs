using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class AssistTests(ApiFactory factory)
{
    private const string Password = "Passw0rdTest";

    private WebApplicationFactory<Program> Host(params (string Key, string Value)[] settings) =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Assist:MaxPerTicket", "10");
            b.UseSetting("Kb:RelativeMargin", "2");
            foreach (var (k, v) in settings) b.UseSetting(k, v);
        });

    private static async Task<HttpClient> LogIn(WebApplicationFactory<Program> host, string email, string password)
    {
        var c = host.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { email, password })).EnsureSuccessStatusCode();
        return c;
    }

    private static Task<HttpClient> Admin(WebApplicationFactory<Program> host) => LogIn(host, ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private static async Task Article(HttpClient admin)
    {
        var row = (await (await admin.PostAsJsonAsync("/api/admin/kb",
            new { title = $"Article {Guid.NewGuid():N}", body = "Refunds take five days." })).Content.ReadFromJsonAsync<KbArticleRow>())!;
        for (var i = 0; i < 200; i++)
        {
            if ((await admin.GetFromJsonAsync<KbArticleDetail>($"/api/admin/kb/{row.Id}"))!.Status == KbStatus.Ready) return;
            await Task.Delay(50);
        }
        throw new Exception("Article never became Ready");
    }

    private async Task<(HttpClient Customer, int Id, string Subject)> Raise(WebApplicationFactory<Program> host, Func<int, string>? script = null)
    {
        var subject = $"Assist {Guid.NewGuid():N}";
        factory.Llm.WhenSuggest(subject, script ?? (_ => """{"draft": "Five days.", "cited": [1]}"""));
        var c = host.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = Password, displayName = "Pat" })).EnsureSuccessStatusCode();
        var res = await c.PostAsJsonAsync("/api/tickets", new { subject, message = "How long do refunds take?" });
        res.EnsureSuccessStatusCode();
        return (c, (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id, subject);
    }

    private static async Task<DraftDto> Draft(HttpClient staff, int id, Func<DraftDto, bool>? until = null)
    {
        for (var i = 0; i < 200; i++)
        {
            var d = (await staff.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!.Draft;
            if (d is not null && (until is null || until(d))) return d;
            await Task.Delay(50);
        }
        throw new Exception("No draft appeared");
    }

    [Fact]
    public async Task A_Customer_Message_gets_a_draft_that_only_staff_see_and_a_Reply_removes_it()
    {
        using var host = Host();
        var admin = await Admin(host);
        await Article(admin);
        var (customer, id, _) = await Raise(host);

        var draft = await Draft(admin, id);
        Assert.Equal(DraftStatus.Ready, draft.Status);
        Assert.Equal("Five days.", draft.Body);
        Assert.NotEmpty(draft.Sources);
        var asCustomer = await customer.GetStringAsync($"/api/tickets/{id}");
        Assert.DoesNotContain("draft", asCustomer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Five days.", asCustomer);

        (await admin.PostAsJsonAsync($"/api/agent/tickets/{id}/messages", new { body = "Hello", kind = "Reply" })).EnsureSuccessStatusCode();
        Assert.Null((await admin.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!.Draft);
    }

    [Fact]
    public async Task A_follow_up_gets_a_new_draft_and_Internal_Notes_never_reach_the_prompt()
    {
        using var host = Host();
        var admin = await Admin(host);
        await Article(admin);
        var (customer, id, _) = await Raise(host, n => $$"""{"draft": "Draft {{n}}", "cited": []}""");
        var first = await Draft(admin, id);

        var note = $"secretnote{Guid.NewGuid():N}";
        (await admin.PostAsJsonAsync($"/api/agent/tickets/{id}/messages", new { body = note, kind = "InternalNote" })).EnsureSuccessStatusCode();
        (await customer.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "Any news?" })).EnsureSuccessStatusCode();

        var second = await Draft(admin, id, d => d.ForMessageId > first.ForMessageId);
        Assert.Equal("Draft 2", second.Body);
        lock (factory.Llm.Prompts)
            Assert.DoesNotContain(factory.Llm.Prompts.SelectMany(p => p), m => m.Text.Contains(note));
    }

    [Fact]
    public async Task Over_a_cap_the_draft_is_Skipped_without_a_chat_call()
    {
        foreach (var setting in new[] { ("Llm:AssistCeiling", "0"), ("Limits:AssistsPerDay", "0") })
        {
            using var host = Host(setting);
            var admin = await Admin(host);
            var (_, id, subject) = await Raise(host);

            var draft = await Draft(admin, id);
            Assert.Equal(DraftStatus.Skipped, draft.Status);
            Assert.NotNull(draft.Reason);
            Assert.Equal(0, factory.Llm.SuggestCalls(subject));
        }
    }

    [Fact]
    public async Task No_matching_Article_is_NoMatch_without_a_chat_call_and_bad_output_is_Failed()
    {
        using (var none = Host(("Kb:MaxDistance", "-1")))
        {
            var admin = await Admin(none);
            var (_, id, subject) = await Raise(none);
            Assert.Equal(DraftStatus.NoMatch, (await Draft(admin, id)).Status);
            Assert.Equal(0, factory.Llm.SuggestCalls(subject));
        }
        using var host = Host();
        var staff = await Admin(host);
        await Article(staff);
        var (_, bad, _) = await Raise(host, _ => "not json");
        Assert.Equal(DraftStatus.Failed, (await Draft(staff, bad)).Status);
    }

    [Fact]
    public async Task A_draft_overtaken_by_a_newer_Message_is_discarded()
    {
        using var host = Host();
        var admin = await Admin(host);
        await Article(admin);
        HttpClient? customer = null;
        var ticket = 0;
        using var posted = new ManualResetEventSlim();
        var raised = await Raise(host, n =>
        {
            if (n > 1) return """{"draft": "Fresh", "cited": []}""";
            posted.Wait(TimeSpan.FromSeconds(10));
            customer!.PostAsJsonAsync($"/api/tickets/{ticket}/messages", new { body = "Wait, one more thing" }).GetAwaiter().GetResult().EnsureSuccessStatusCode();
            return """{"draft": "Stale", "cited": []}""";
        });
        (customer, ticket) = (raised.Customer, raised.Id);
        posted.Set();

        Assert.Equal("Fresh", (await Draft(admin, ticket)).Body);
    }

    [Fact]
    public async Task Only_long_threads_get_a_summary_which_staff_see_and_Customers_never()
    {
        using var host = Host(("Assist:SummaryMinReplies", "2"));
        var admin = await Admin(host);
        await Article(admin);
        var recap = "recap-" + new string('x', 700);
        var (customer, id, subject) = await Raise(host, n => $$"""{"draft": "D{{n}}", "cited": [], "summary": "{{recap}}"}""");

        var first = await Draft(admin, id);
        Assert.Null(first.Summary); // one Reply: not asked for, so ignored even if the model volunteers it

        (await customer.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "Still waiting" })).EnsureSuccessStatusCode();
        var second = await Draft(admin, id, d => d.ForMessageId > first.ForMessageId);

        Assert.Equal(recap[..600], second.Summary);
        Assert.DoesNotContain("recap-", await customer.GetStringAsync($"/api/tickets/{id}"));
        List<string> systems;
        lock (factory.Llm.Prompts)
            systems = factory.Llm.Prompts.Where(p => p[0].Text.Contains(Suggesting.SystemMarker) && p.Last().Text.Contains(subject)).Select(p => p[0].Text).ToList();
        Assert.DoesNotContain("\"summary\"", systems[0]);
        Assert.Contains("\"summary\"", systems[1]);
    }

    [Fact]
    public async Task Demo_Customers_share_one_daily_pool()
    {
        using var host = Host(("Limits:DemoAssistsPerDay", "1"));
        var admin = await Admin(host);
        using (var scope = host.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().AiUsages.Where(u => u.UserId == "demo" && u.Purpose == "assist").ExecuteDeleteAsync();
        var demo = host.CreateClient();
        var account = (await demo.GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts"))!.Single(a => a.Role == Roles.Customer);
        (await demo.PostAsJsonAsync("/api/auth/login", new { account.Email, account.Password })).EnsureSuccessStatusCode();

        async Task<int> RaiseDemo()
        {
            var res = await demo.PostAsJsonAsync("/api/tickets", new { subject = $"Demo {Guid.NewGuid():N}", message = "Refunds?" });
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
        }

        Assert.NotEqual(DraftStatus.Skipped, (await Draft(admin, await RaiseDemo())).Status);
        Assert.Equal(DraftStatus.Skipped, (await Draft(admin, await RaiseDemo())).Status);
    }
}
