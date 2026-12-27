using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application;

/// <summary>
/// The application layer talks to EF Core directly. A repository layer on top would add code without
/// adding anything this project needs to demonstrate.
/// </summary>
public interface IAppDbContext
{
    DbSet<Order> Orders { get; }
    DbSet<Product> Products { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

internal static class AppDbContextExtensions
{
    /// <summary>Saves, or reports a business error when somebody else changed the same record in the meantime.</summary>
    public static async Task SaveOrThrowConflictAsync(this IAppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new DomainException("concurrent_change", "Kayıt bu sırada başka bir işlemle değişti. Yeniden dene.");
        }
    }
}

/// <summary>
/// Shadow columns holding folded text. SQLite only folds ASCII letters, so case-insensitive
/// search over Turkish text needs a normalized copy.
/// </summary>
public static class SearchColumns
{
    public const string Name = "SearchName";
    public const string Category = "SearchCategory";
}
