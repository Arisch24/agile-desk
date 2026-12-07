using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace AgileDesk.Api;

public record CreateKbArticleRequest(
    [Required, StringLength(200)] string Title, [Required] string Body, KbAudience Audience = KbAudience.Internal);

public record SetKbAudienceRequest(KbAudience Audience);

public record KbArticleRow(
    int Id, string Title, KbStatus Status, string? Error, int Chunks, bool IsDemo, bool CanDelete, DateTimeOffset CreatedAt, KbAudience Audience);

public record KbArticleDetail(
    int Id, string Title, KbStatus Status, string? Error, int Chunks, bool IsDemo, bool CanDelete, DateTimeOffset CreatedAt, string Body, KbAudience Audience);

public static class KbEndpoints
{
    public static void MapKb(this RouteGroupBuilder api)
    {
        MapAgentSide(api);
        var kb = api.MapGroup("/admin/kb").RequireAuthorization(Policies.Admin);

        kb.MapGet("/", async (ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var demoCaller = (await users.GetUserAsync(principal))!.IsDemo;
            return await db.KbArticles.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => new KbArticleRow(a.Id, a.Title, a.Status, a.Error, a.Chunks.Count, a.IsDemo,
                    !demoCaller || (a.IsDemo && a.CreatedById != null), a.CreatedAt, a.Audience))
                .ToListAsync();
        }).Produces<List<KbArticleRow>>();

        kb.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var demoCaller = (await users.GetUserAsync(principal))!.IsDemo;
            var a = await db.KbArticles.Where(x => x.Id == id)
                .Select(a => new KbArticleDetail(a.Id, a.Title, a.Status, a.Error, a.Chunks.Count, a.IsDemo,
                    !demoCaller || (a.IsDemo && a.CreatedById != null), a.CreatedAt, a.Body, a.Audience))
                .FirstOrDefaultAsync();
            return a is null ? Results.Problem(statusCode: StatusCodes.Status404NotFound) : Results.Ok(a);
        }).Produces<KbArticleDetail>().ProducesProblem(StatusCodes.Status404NotFound);

        kb.MapPost("/", async (
            CreateKbArticleRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db,
            KbQueue queue, IConfiguration config) =>
        {
            var title = req.Title.Trim();
            var body = req.Body.Trim();
            var maxChars = config.GetValue("Kb:MaxArticleChars", 100_000);
            if (body.Length > maxChars)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["body"] = [$"An Article can have at most {maxChars} characters."],
                });

            var caller = (await users.GetUserAsync(principal))!;
            var now = DateTimeOffset.UtcNow;
            var cap = config.GetValue("Limits:KbUploadsPerDay", 20);
            var midnight = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
            // Demo accounts are public and a demo Admin can mint more demo Admins, so they share one pool.
            var isDemo = caller.IsDemo;
            if (await db.KbArticles.CountAsync(a => a.CreatedAt >= midnight &&
                    (isDemo ? a.IsDemo && a.CreatedById != null : a.CreatedById == caller.Id)) >= cap)
                return Results.Problem(
                    $"You've reached today's limit of {cap} uploads. Try again tomorrow (UTC).",
                    statusCode: StatusCodes.Status429TooManyRequests);

            var article = new KbArticle
            {
                Title = title, Body = body, Audience = req.Audience, IsDemo = caller.IsDemo, CreatedById = caller.Id, CreatedAt = now, UpdatedAt = now,
            };
            db.KbArticles.Add(article);
            await db.SaveChangesAsync();
            queue.Enqueue(article.Id);
            return Results.Created($"/api/admin/kb/{article.Id}",
                new KbArticleRow(article.Id, article.Title, article.Status, null, 0, article.IsDemo, true, article.CreatedAt, article.Audience));
        }).Produces<KbArticleRow>(StatusCodes.Status201Created).ProducesValidationProblem()
          .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // Same rule as delete: a demo Admin may only change demo Articles a visitor created.
        kb.MapPut("/{id:int}/audience", async (
            int id, SetKbAudienceRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var article = await db.KbArticles.FindAsync(id);
            if (article is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);
            var caller = (await users.GetUserAsync(principal))!;
            if (caller.IsDemo && !(article.IsDemo && article.CreatedById is not null))
                return Results.Problem("You can't change this Article.", statusCode: StatusCodes.Status403Forbidden);
            article.Audience = req.Audience;
            article.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status403Forbidden)
          .ProducesProblem(StatusCodes.Status404NotFound);

        // A demo Admin may only delete demo Articles that a visitor created, never real or seeded ones.
        kb.MapDelete("/{id:int}", async (int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var article = await db.KbArticles.FindAsync(id);
            if (article is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);
            var caller = (await users.GetUserAsync(principal))!;
            if (caller.IsDemo && !(article.IsDemo && article.CreatedById is not null))
                return Results.Problem("You can't change this Article.", statusCode: StatusCodes.Status403Forbidden);
            db.KbArticles.Remove(article);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status403Forbidden)
          .ProducesProblem(StatusCodes.Status404NotFound);
    }

    // Agents (and Admins) read Articles and ask for a draft. Nothing here writes to a Ticket.
    private static void MapAgentSide(RouteGroupBuilder api)
    {
        var agent = api.MapGroup("/agent").RequireAuthorization(Policies.Agent);

        agent.MapGet("/kb/{id:int}", async (int id, AppDbContext db) =>
        {
            var a = await db.KbArticles.Where(x => x.Id == id)
                .Select(a => new KbArticleDetail(a.Id, a.Title, a.Status, a.Error, a.Chunks.Count, a.IsDemo, false, a.CreatedAt, a.Body, a.Audience))
                .FirstOrDefaultAsync();
            return a is null ? Results.Problem(statusCode: StatusCodes.Status404NotFound) : Results.Ok(a);
        }).Produces<KbArticleDetail>().ProducesProblem(StatusCodes.Status404NotFound);

        agent.MapPost("/tickets/{id:int}/suggest-reply", async (
            int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, LlmBudget budget,
            IServiceProvider sp, LlmClients llm, IConfiguration config, CancellationToken ct) =>
        {
            var t = await db.Tickets.Where(x => x.Id == id).Select(x => new
            {
                x.Subject,
                Thread = x.Messages.Where(m => m.Kind == MessageKind.Reply).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                    .Select(m => new { FromCustomer = m.AuthorId == x.CustomerId, m.Body }).ToList(),
            }).FirstOrDefaultAsync(ct);
            if (t is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            var chat = llm.Chat();
            var embedder = llm.Embedder();
            if (chat is null || embedder is null)
                return Results.Problem("AI suggestions aren't configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            // Per-user daily cap (atomic), higher for the shared demo accounts.
            var caller = (await users.GetUserAsync(principal))!;
            var cap = caller.IsDemo ? config.GetValue("Limits:DemoSuggestionsPerDay", 100) : config.GetValue("Limits:SuggestionsPerDay", 20);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            // Demo accounts are public and a demo Admin can mint more, so they share one daily pool.
            var userId = caller.IsDemo ? "demo" : caller.Id;
            var taken = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "SuggestionUsages" ("UserId", "Day", "Calls") VALUES ({userId}, {today}, 1)
                ON CONFLICT ("UserId", "Day") DO UPDATE SET "Calls" = "SuggestionUsages"."Calls" + 1 WHERE "SuggestionUsages"."Calls" < {cap}
                """, ct) > 0;
            if (!taken)
                return Results.Problem($"You've reached today's limit of {cap} suggestions.", statusCode: StatusCodes.Status429TooManyRequests);

            var timeout = TimeSpan.FromSeconds(config.GetValue("Suggest:TimeoutSeconds", 30));
            const string unavailable = "Couldn't generate a suggestion. Try again.";
            var budgetUsed = Results.Problem("Today's AI budget is used up.", statusCode: StatusCodes.Status429TooManyRequests);

            // Internal Notes are never part of the thread (filtered above), so they can't leak into a prompt.
            var firstCustomer = t.Thread.FirstOrDefault(m => m.FromCustomer)?.Body ?? "";
            var lastCustomer = t.Thread.LastOrDefault(m => m.FromCustomer)?.Body ?? "";
            var queryText = $"{t.Subject}\n{firstCustomer}\n{lastCustomer}";
            if (queryText.Length > Suggesting.MaxQuery) queryText = queryText[..Suggesting.MaxQuery];

            Vector query;
            try
            {
                if (!await budget.TryTake(db, "Suggested Replies", ct)) return budgetUsed;
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);
                var emb = await embedder.GenerateAsync([queryText], new EmbeddingGenerationOptions { Dimensions = Kb.Dimensions }, cts.Token);
                if (emb.Count != 1 || emb[0].Vector.Length != Kb.Dimensions) throw new InvalidOperationException("Unexpected embedding size.");
                query = new Vector(emb[0].Vector);
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                sp.GetRequiredService<ILogger<LlmBudget>>().LogWarning(e, "Suggestion embedding for Ticket {Id} failed.", id);
                return Results.Problem(unavailable, statusCode: StatusCodes.Status502BadGateway);
            }

            var hits = await KbRetrieval.FindAsync(db, query, config, ct);
            if (hits.Count == 0) return Results.Ok(new SuggestReplyResponse(null, []));

            try
            {
                if (!await budget.TryTake(db, "Suggested Replies", ct)) return budgetUsed;
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);
                var response = await chat.GetResponseAsync(
                    Suggesting.Prompt(t.Subject, t.Thread.Select(m => (m.FromCustomer, m.Body)), hits.Select(h => (h.Title, h.Text))),
                    new ChatOptions { ResponseFormat = ChatResponseFormat.Json }, cts.Token);
                var parsed = Suggesting.Parse(response.Text, hits.Count) ?? throw new InvalidOperationException("Unusable draft.");
                // Sources are only the Articles the draft says it used, not everything that was retrieved.
                var sources = parsed.Cited.Select(n => hits[n - 1]).DistinctBy(h => h.ArticleId)
                    .Select(h => new KbSource(h.ArticleId, h.Title)).ToList();
                return Results.Ok(new SuggestReplyResponse(parsed.Draft, sources));
            }
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                sp.GetRequiredService<ILogger<LlmBudget>>().LogWarning(e, "Suggestion for Ticket {Id} failed.", id);
                return Results.Problem(unavailable, statusCode: StatusCodes.Status502BadGateway);
            }
        }).Produces<SuggestReplyResponse>().ProducesProblem(StatusCodes.Status404NotFound)
          .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status502BadGateway)
          .ProducesProblem(StatusCodes.Status503ServiceUnavailable).RequireRateLimiting("suggest");
    }
}
