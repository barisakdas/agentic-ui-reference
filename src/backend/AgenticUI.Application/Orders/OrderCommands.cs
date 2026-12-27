using AgenticUI.Application.Common;
using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application.Orders;

public sealed record UpdateOrderRequest(string CustomerName, OrderStatus Status, decimal DiscountAmount);

/// <summary>Write side. Used by the REST API when the user saves a form.</summary>
public sealed class OrderCommands(IAppDbContext db, BusinessCalendar calendar)
{
    public async Task<Order?> UpdateAsync(int id, UpdateOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (order is null) return null;

        order.Update(request.CustomerName, request.Status, request.DiscountAmount, calendar.UtcNow);
        await db.SaveOrThrowConflictAsync(cancellationToken);
        return order;
    }
}
