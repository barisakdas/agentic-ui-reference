using AgenticUI.Application.Common;
using AgenticUI.Application.Dashboard;
using AgenticUI.Application.Orders;
using AgenticUI.Application.Products;
using AgenticUI.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AgenticUI.Api.Endpoints;

/// <summary>The existing application API. It knows nothing about the assistant.</summary>
public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/orders").WithTags("Orders");

        orders.MapGet("/", (OrderQueries queries, [AsParameters] OrderListQuery query, CancellationToken ct, int page = 1, int pageSize = 20) =>
            queries.SearchAsync(query.ToFilter(), page, pageSize, ct));

        orders.MapGet("/{id:int}", async Task<Results<Ok<Order>, NotFound>> (int id, OrderQueries queries, CancellationToken ct) =>
            await queries.GetAsync(id, ct) is { } order ? TypedResults.Ok(order) : TypedResults.NotFound());

        orders.MapPut("/{id:int}", async Task<Results<Ok<Order>, NotFound>> (
                int id, UpdateOrderRequest request, OrderCommands commands, CancellationToken ct) =>
            await commands.UpdateAsync(id, request, ct) is { } order ? TypedResults.Ok(order) : TypedResults.NotFound());

        var products = app.MapGroup("/api/products").WithTags("Products");

        products.MapGet("/", (ProductQueries queries, [AsParameters] ProductListQuery query, CancellationToken ct, int page = 1, int pageSize = 20) =>
            queries.SearchAsync(query.ToFilter(), page, pageSize, ct));

        products.MapGet("/categories", (ProductQueries queries, CancellationToken ct) => queries.GetCategoriesAsync(ct));

        products.MapGet("/{id:int}", async Task<Results<Ok<Product>, NotFound>> (int id, ProductQueries queries, CancellationToken ct) =>
            await queries.GetAsync(id, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound());

        products.MapPut("/{id:int}", async Task<Results<Ok<Product>, NotFound>> (
                int id, UpdateProductRequest request, ProductCommands commands, CancellationToken ct) =>
            await commands.UpdateAsync(id, request, ct) is { } product ? TypedResults.Ok(product) : TypedResults.NotFound());

        app.MapGet("/api/dashboard", (DashboardQueries queries, CancellationToken ct) => queries.GetAsync(ct))
            .WithTags("Dashboard");
    }

    // Query string enums bind case-sensitively, but the API uses camelCase everywhere else.
    private static T? ParseEnum<T>(string? value) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new DomainException("invalid_filter", $"Geçersiz filtre değeri: {value}");
    }

    private sealed record OrderListQuery(
        string? OrderNumber, string? Status, string? CustomerName, string? CreatedOn, DateOnly? CreatedFrom, DateOnly? CreatedTo,
        DateOnly? CancelledFrom, DateOnly? CancelledTo, int? CancelledWithinHours)
    {
        public OrderFilter ToFilter() => new()
        {
            OrderNumber = OrderNumber, Status = ParseEnum<OrderStatus>(Status), CustomerName = CustomerName,
            CreatedOn = ParseEnum<RelativeDay>(CreatedOn),
            CreatedFrom = CreatedFrom, CreatedTo = CreatedTo, CancelledFrom = CancelledFrom, CancelledTo = CancelledTo,
            CancelledWithinHours = CancelledWithinHours
        };
    }

    private sealed record ProductListQuery(
        string? Name, string? Category, bool? IsActive, string? StockStatus, decimal? MinPrice, decimal? MaxPrice)
    {
        public ProductFilter ToFilter() => new()
        {
            Name = Name, Category = Category, IsActive = IsActive, StockStatus = ParseEnum<StockStatus>(StockStatus),
            MinPrice = MinPrice, MaxPrice = MaxPrice
        };
    }
}
