using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application.Products;

public sealed record UpdateProductRequest(string Name, string Category, decimal Price, int StockQuantity, bool IsActive);

/// <summary>Write side. Reached only through the REST API, after the user presses Save.</summary>
public sealed class ProductCommands(IAppDbContext db)
{
    public async Task<Product?> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (product is null) return null;

        product.Update(request.Name, request.Category, request.Price, request.StockQuantity, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return product;
    }
}
