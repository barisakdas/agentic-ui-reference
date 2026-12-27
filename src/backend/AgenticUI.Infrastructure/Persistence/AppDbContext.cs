using AgenticUI.Application;
using AgenticUI.Application.Common;
using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AgenticUI.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(order =>
        {
            order.Ignore(o => o.IsClosed);
            order.Property(o => o.OrderNumber).HasMaxLength(20);
            order.HasIndex(o => o.OrderNumber).IsUnique();
            order.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            order.Property<string>(SearchColumns.Name);
            // An update fails if one of these changed after the order was read. Discount decisions depend on them.
            order.Property(o => o.Status).IsConcurrencyToken();
            order.Property(o => o.TotalAmount).IsConcurrencyToken();
            order.Property(o => o.DiscountAmount).IsConcurrencyToken();
        });
        modelBuilder.Entity<Product>(product =>
        {
            product.HasIndex(p => p.Sku).IsUnique();
            product.Property<string>(SearchColumns.Name);
            product.Property<string>(SearchColumns.Category);
        });
    }

    // SQLite returns DateTime values without a kind. Marking them as UTC makes the JSON end with "Z".
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            switch (entry.Entity)
            {
                case Order order:
                    entry.Property(SearchColumns.Name).CurrentValue = TextNormalizer.Fold(order.CustomerName);
                    break;
                case Product product:
                    entry.Property(SearchColumns.Name).CurrentValue = TextNormalizer.Fold(product.Name);
                    entry.Property(SearchColumns.Category).CurrentValue = TextNormalizer.Fold(product.Category);
                    break;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
