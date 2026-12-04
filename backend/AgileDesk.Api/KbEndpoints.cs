using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

public record CreateKbArticleRequest([Required, StringLength(200)] string Title, [Required] string Body);

public record KbArticleRow(
    int Id, string Title, KbStatus Status, string? Error, int Chunks, bool IsDemo, bool CanDelete, DateTimeOffset CreatedAt);

public record KbArticleDetail(
    int Id, string Title, KbStatus Status, string? Error, int Chunks, bool IsDemo, bool CanDelete, DateTimeOffset CreatedAt, string Body);

public static class KbEndpoints
{
    public static void MapKb(this RouteGroupBuilder api)
    {
        var kb = api.MapGroup("/admin/kb").RequireAuthorization(Policies.Admin);

        kb.MapGet("/", async (ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var demoCaller = (await users.GetUserAsync(principal))!.IsDemo;
            return await db.KbArticles.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => new KbArticleRow(a.Id, a.Title, a.Status, a.Error, a.Chunks.Count, a.IsDemo,
                    !demoCaller || (a.IsDemo && a.CreatedById != null), a.CreatedAt))
                .ToListAsync();
        }).Produces<List<KbArticleRow>>();

        kb.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var demoCaller = (await users.GetUserAsync(principal))!.IsDemo;
            var a = await db.KbArticles.Where(x => x.Id == id)
                .Select(a => new KbArticleDetail(a.Id, a.Title, a.Status, a.Error, a.Chunks.Count, a.IsDemo,
                    !demoCaller || (a.IsDemo && a.CreatedById != null), a.CreatedAt, a.Body))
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
                Title = title, Body = body, IsDemo = caller.IsDemo, CreatedById = caller.Id, CreatedAt = now, UpdatedAt = now,
            };
            db.KbArticles.Add(article);
            await db.SaveChangesAsync();
            queue.Enqueue(article.Id);
            return Results.Created($"/api/admin/kb/{article.Id}",
                new KbArticleRow(article.Id, article.Title, article.Status, null, 0, article.IsDemo, true, article.CreatedAt));
        }).Produces<KbArticleRow>(StatusCodes.Status201Created).ProducesValidationProblem()
          .ProducesProblem(StatusCodes.Status429TooManyRequests);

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
}
