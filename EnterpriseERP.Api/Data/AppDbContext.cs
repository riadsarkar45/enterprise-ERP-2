using Microsoft.EntityFrameworkCore;

namespace EnterpriseERP.Api.Data;

/// <summary>
/// Database boundary for the API. Add entity mappings here as the existing
/// database schema is inspected; this context intentionally creates no tables.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
}
