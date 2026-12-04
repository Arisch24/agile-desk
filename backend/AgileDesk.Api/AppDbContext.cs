using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    // Persisted so cookies survive restarts and sleeps (Render free tier).
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<LlmUsage> LlmUsages => Set<LlmUsage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>().Property(u => u.DisplayName).HasMaxLength(100);

        // Accounts are deactivated, never deleted, so Tickets and Messages never lose their author.
        builder.Entity<Ticket>(t =>
        {
            t.Property(x => x.Subject).HasMaxLength(200);
            t.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            t.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
            t.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
            t.Property(x => x.Sentiment).HasConversion<string>().HasMaxLength(20);
            t.Property(x => x.CategorySource).HasConversion<string>().HasMaxLength(10);
            t.Property(x => x.PrioritySource).HasConversion<string>().HasMaxLength(10);
            t.Property(x => x.SentimentSource).HasConversion<string>().HasMaxLength(10);
            t.Property(x => x.TriageRationale).HasMaxLength(Triaging.MaxRationale);
            t.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            t.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            t.HasIndex(x => new { x.CustomerId, x.UpdatedAt });
            t.HasIndex(x => new { x.AssigneeId, x.Status }); // Mine filter
            t.HasIndex(x => new { x.Status, x.CreatedAt }); // default Queue query
        });
        builder.Entity<LlmUsage>().HasKey(x => x.Day);
        builder.Entity<Message>(m =>
        {
            m.Property(x => x.Body).HasMaxLength(5000);
            m.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            m.HasOne(x => x.Ticket).WithMany(x => x.Messages).HasForeignKey(x => x.TicketId);
            m.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
