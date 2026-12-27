using AgenticUI.Application.Orders;
using AgenticUI.Application.Products;
using AgenticUI.Domain;

namespace AgenticUI.Application.Dashboard;

public sealed record DashboardSummary(
    int OrdersCreatedToday,
    int PendingOrders,
    int CancelledLast24Hours,
    int ActiveProducts,
    int OutOfStockProducts,
    IReadOnlyList<Order> RecentOrders);

public sealed class DashboardQueries(OrderQueries orders, ProductQueries products)
{
    public async Task<DashboardSummary> GetAsync(CancellationToken cancellationToken = default)
    {
        var active = await products.SearchAsync(new ProductFilter { IsActive = true }, 1, 1, cancellationToken);
        var outOfStock = await products.SearchAsync(
            new ProductFilter { StockStatus = StockStatus.OutOfStock }, 1, 1, cancellationToken);
        var recent = await orders.SearchAsync(new OrderFilter(), 1, 5, cancellationToken);

        return new DashboardSummary(
            await orders.CountAsync(new OrderFilter { CreatedOn = RelativeDay.Today }, cancellationToken),
            await orders.CountAsync(new OrderFilter { Status = OrderStatus.Pending }, cancellationToken),
            await orders.CountAsync(
                new OrderFilter { Status = OrderStatus.Cancelled, CancelledWithinHours = 24 }, cancellationToken),
            active.TotalCount,
            outOfStock.TotalCount,
            recent.Items);
    }
}
