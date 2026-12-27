using System.ComponentModel;
using AgenticUI.Domain;

namespace AgenticUI.Application.Products;

public enum StockStatus
{
    InStock,
    OutOfStock
}

/// <summary>The one definition of product filters, shared by the REST API and the assistant tools.</summary>
public record ProductFilter
{
    [Description("Full or partial product name, or a complete SKU.")]
    public string? Name { get; init; }
    [Description("Category name.")]
    public string? Category { get; init; }
    [Description("True for products on sale, false for passive ones.")]
    public bool? IsActive { get; init; }
    public StockStatus? StockStatus { get; init; }
    [Description("Lowest price in TRY, inclusive.")]
    public decimal? MinPrice { get; init; }
    [Description("Highest price in TRY, inclusive.")]
    public decimal? MaxPrice { get; init; }

    public void EnsureValid()
    {
        if (StockStatus is { } stock && !Enum.IsDefined(stock))
            throw new DomainException("invalid_filter", "Geçersiz stok durumu.");
        if (Name?.Length > 100 || Category?.Length > 100)
            throw new DomainException("invalid_filter", "Arama metni en fazla 100 karakter olabilir.");
        if (MinPrice < 0 || MaxPrice < 0 || MinPrice > MaxPrice)
            throw new DomainException("invalid_filter", "Fiyat aralığı geçersiz.");
    }
}
