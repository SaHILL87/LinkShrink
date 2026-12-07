using LinkShrink.Infrastructure.Persistence.DTO;
using Microsoft.EntityFrameworkCore;

namespace LinkShrink.Infrastructure.Persistence;

public sealed class LinkShrinkDbContext : DbContext
{
    public LinkShrinkDbContext(DbContextOptions<LinkShrinkDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserDto> Users => Set<UserDto>();

    public DbSet<UrlMappingDto> UrlMappings => Set<UrlMappingDto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LinkShrinkDbContext).Assembly);
    }
}
