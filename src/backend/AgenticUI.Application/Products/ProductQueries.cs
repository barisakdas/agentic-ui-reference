using AgenticUI.Application.Common;
using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application.Products;

/// <summary>Read side. This is the only product service the assistant tools can reach.</summary>
public sealed class ProductQueries(IAppDbContext db)
{
    public Task<PagedResult<Product>> SearchAsync(
        ProductFilter filter, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
        Apply(filter)
            .OrderBy(p => EF.Property<string>(p, SearchColumns.Name)).ThenBy(p => p.Id)
            .ToPagedResultAsync(page, pageSize, cancellationToken);

    public Task<Product?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<List<string>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        db.Products.AsNoTracking().Select(p => p.Category).Distinct().OrderBy(c => c).ToListAsync(cancellationToken);

    private IQueryable<Product> Apply(ProductFilter filter)
    {
        filter.EnsureValid();
        var query = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Name))
        {
            var name = TextNormalizer.Fold(filter.Name);
            var sku = filter.Name.Trim().ToUpperInvariant();
            query = query.Where(p => EF.Property<string>(p, SearchColumns.Name).Contains(name) || p.Sku == sku);
        }
        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = TextNormalizer.Fold(filter.Category);
            query = query.Where(p => EF.Property<string>(p, SearchColumns.Category) == category);
        }
        if (filter.IsActive is { } isActive)
            query = query.Where(p => p.IsActive == isActive);
        if (filter.StockStatus is { } stock)
            query = stock == StockStatus.InStock
                ? query.Where(p => p.StockQuantity > 0)
                : query.Where(p => p.StockQuantity == 0);
        if (filter.MinPrice is { } min)
            query = query.Where(p => p.Price >= min);
        if (filter.MaxPrice is { } max)
            query = query.Where(p => p.Price <= max);
        return query;
    }
}
