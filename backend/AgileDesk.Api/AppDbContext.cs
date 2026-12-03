using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// No entities yet; Identity tables arrive with auth.
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
