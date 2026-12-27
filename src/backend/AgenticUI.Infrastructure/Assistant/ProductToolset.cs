using System.ComponentModel;
using AgenticUI.Application.Common;
using AgenticUI.Application.Products;
using AgenticUI.Domain;

namespace AgenticUI.Infrastructure.Assistant;

/// <summary>Product tools. They depend on <see cref="ProductQueries"/> only, so they cannot change a product.</summary>
public sealed class ProductToolset(ProductQueries products) : IToolset
{
    private const string ListScreen = "products.list";

    public sealed record ProductReference
    {
        [Description("Product name or SKU.")]
        public required string Product { get; init; }
    }

    public sealed record ProductFilterUpdate : ProductFilter
    {
        [Description("Names of the filters to remove, for example [\"category\"].")]
        public string[]? ClearFilters { get; init; }
    }

    public sealed record PriceRequest
    {
        [Description("Product name or SKU.")]
        public required string Product { get; init; }

        [Description("The new price in TRY.")]
        public required decimal NewPrice { get; init; }
    }

    public IEnumerable<AssistantTool> CreateTools(ToolSession session) =>
    [
        new AssistantTool<ProductFilter>("find_product", ToolCategory.Query,
            "Finds products and returns them to you, at most 10. Does not change the screen.",
            async (filter, ct) =>
            {
                var page = await products.SearchAsync(await ResolveCategoryAsync(filter, ct), 1, 10, ct);
                return new
                {
                    page.TotalCount,
                    items = page.Items.Select(p => new { p.Name, p.Sku, p.Category, p.Price, p.StockQuantity, p.IsActive })
                };
            }),

        new AssistantTool<ProductReference>("get_product_stock", ToolCategory.Query,
            "Returns the stock quantity of one product.",
            async (args, ct) =>
            {
                var product = await FindAsync(args.Product, ct);
                return new { product.Name, product.StockQuantity };
            }),

        new AssistantTool<ProductFilter>("open_product_list", ToolCategory.Ui,
            "Opens the product list with exactly these filters. Earlier filters are dropped. Use for new list requests.",
            async (filter, ct) =>
            {
                filter.EnsureValid();
                return session.Emit("products.list.open", await ResolveCategoryAsync(filter, ct));
            }),

        new AssistantTool<ProductFilterUpdate>("update_product_filters", ToolCategory.Ui,
            "Changes some filters of the product list that is open now and keeps the others. Use for follow-ups such as 'only those in stock'.",
            async (update, ct) =>
            {
                if (session.Context.ScreenId != ListScreen)
                    throw new ToolRejectedException("Ürün listesi açık değil. Yeni bir liste için open_product_list kullan.");
                update.EnsureValid();
                var filter = await ResolveCategoryAsync(update, ct);
                return session.Emit("products.filters.update", FilterPatch.Create<ProductFilter>(filter, update.ClearFilters ?? []), boundToContext: true);
            }),

        new AssistantTool<ProductReference>("open_product_detail", ToolCategory.Ui,
            "Opens the detail screen of one product.",
            async (args, ct) => session.Emit("products.detail.open", Reference(await FindAsync(args.Product, ct)))),

        new AssistantTool<ProductReference>("open_product_edit", ToolCategory.Ui,
            "Opens the edit form of one product without changing any field.",
            async (args, ct) => session.Emit("products.edit.open", Reference(await FindAsync(args.Product, ct)))),

        new AssistantTool<PriceRequest>("prepare_product_price_update", ToolCategory.Ui,
            "Opens the edit form of a product with a new price filled in. Nothing is saved: the user reviews and saves it.",
            async (args, ct) =>
            {
                // The same rule runs again when the user saves.
                Product.EnsurePriceAllowed(args.NewPrice);
                var product = await FindAsync(args.Product, ct);
                if (product.Price == args.NewPrice)
                    throw new ToolRejectedException($"{product.Name} ürününün fiyatı zaten {args.NewPrice} TL.");
                return session.Emit("products.price.prepare", new
                {
                    productId = product.Id, name = product.Name, currentPrice = product.Price, proposedPrice = args.NewPrice
                });
            })
    ];

    /// <summary>Finds exactly one product. When several match, the model gets the candidates and has to ask.</summary>
    private async Task<Product> FindAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ToolRejectedException("Hangi ürün olduğu belirtilmedi.");
        var matches = (await products.SearchAsync(new ProductFilter { Name = text }, 1, 5, cancellationToken)).Items;
        var folded = TextNormalizer.Fold(text);
        var exact = matches.Where(p => TextNormalizer.Fold(p.Name) == folded || TextNormalizer.Fold(p.Sku) == folded).ToList();

        if (exact.Count == 1) return exact[0];
        return matches.Count switch
        {
            0 => throw new ToolRejectedException($"\"{text}\" adında bir ürün bulunamadı."),
            1 => matches[0],
            _ => throw new ToolRejectedException(
                $"Birden fazla ürün eşleşti: {string.Join(", ", matches.Select(p => p.Name))}. Hangisi olduğunu kullanıcıya sor.")
        };
    }

    private async Task<ProductFilter> ResolveCategoryAsync(ProductFilter filter, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(filter.Category)) return filter;
        var categories = await products.GetCategoriesAsync(cancellationToken);
        var folded = TextNormalizer.Fold(filter.Category);
        var category = categories.FirstOrDefault(c => TextNormalizer.Fold(c) == folded)
            ?? throw new ToolRejectedException(
                $"\"{filter.Category}\" kategorisi yok. Mevcut kategoriler: {string.Join(", ", categories)}.");
        return filter with { Category = category };
    }

    private static object Reference(Product product) => new { productId = product.Id, name = product.Name };
}
