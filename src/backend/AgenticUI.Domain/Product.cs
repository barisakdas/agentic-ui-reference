namespace AgenticUI.Domain;

public sealed class Product
{
    private Product() { }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Sku { get; private set; } = "";
    public string Category { get; private set; } = "";
    public decimal Price { get; private set; }
    public int StockQuantity { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static Product Create(
        string name, string sku, string category, decimal price, int stockQuantity, bool isActive, DateTime createdAt) => new()
    {
        Name = name,
        Sku = sku,
        Category = category,
        Price = price,
        StockQuantity = stockQuantity,
        IsActive = isActive,
        CreatedAt = createdAt
    };

    public void Update(string name, string category, decimal price, int stockQuantity, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("product_name_required", "Ürün adı boş olamaz.");
        if (string.IsNullOrWhiteSpace(category))
            throw new DomainException("category_required", "Kategori boş olamaz.");
        if (stockQuantity < 0)
            throw new DomainException("stock_negative", "Stok miktarı negatif olamaz.");
        EnsurePriceAllowed(price);

        Name = name.Trim();
        Category = category.Trim();
        Price = price;
        StockQuantity = stockQuantity;
        IsActive = isActive;
    }

    /// <summary>Used by <see cref="Update"/> and, before a form is prepared, by the assistant tools.</summary>
    public static void EnsurePriceAllowed(decimal price)
    {
        if (price is <= 0 or > 10_000_000)
            throw new DomainException("price_out_of_range", "Fiyat sıfırdan büyük ve en fazla 10.000.000 olmalıdır.");
        if (decimal.Round(price, 2) != price)
            throw new DomainException("price_precision", "Fiyat en fazla iki ondalık basamak içerebilir.");
    }
}
