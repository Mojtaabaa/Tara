using Microsoft.EntityFrameworkCore;

namespace TARA.Persistence;

/// <summary>EF Core context (migrations in P1-11).</summary>
public sealed class TaraDbContext(DbContextOptions<TaraDbContext> options) : DbContext(options)
{
}