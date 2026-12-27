using System.ComponentModel;
using AgenticUI.Application.Approvals;
using AgenticUI.Application.Orders;
using AgenticUI.Domain;

namespace AgenticUI.Infrastructure.Assistant;

/// <summary>
/// Order tools. They can read orders and propose a command, but none of their dependencies can change an order.
/// </summary>
public sealed class OrderToolset(OrderQueries orders, CommandProposals proposals) : IToolset
{
    private const string ListScreen = "orders.list";

    public sealed record OrderReference
    {
        [Description("Order number, for example ORD-1042.")]
        public required string OrderNumber { get; init; }
    }

    public sealed record OrderFilterUpdate : OrderFilter
    {
        [Description("Names of the filters to remove, for example [\"customerName\"].")]
        public string[]? ClearFilters { get; init; }
    }

    public sealed record DiscountRequest
    {
        [Description("Order number, for example ORD-1042.")]
        public required string OrderNumber { get; init; }

        [Description("Amount to add on top of the current discount.")]
        public required decimal AdditionalDiscount { get; init; }

        [Description("ISO currency code the user mentioned. TL means TRY.")]
        public string? Currency { get; init; }
    }

    public IEnumerable<AssistantTool> CreateTools(ToolSession session) =>
    [
        new AssistantTool<OrderFilter>("get_order_count", ToolCategory.Query,
            "Counts orders matching the filters. Use for 'how many orders' questions.",
            async (filter, ct) => new { count = await orders.CountAsync(filter, ct) }),

        new AssistantTool<OrderFilter>("find_order", ToolCategory.Query,
            "Finds orders and returns them to you, at most 10. Does not change the screen.",
            async (filter, ct) =>
            {
                var page = await orders.SearchAsync(filter, 1, 10, ct);
                return new
                {
                    page.TotalCount,
                    items = page.Items.Select(o => new
                    {
                        o.OrderNumber, o.CustomerName, o.Status, o.TotalAmount, o.DiscountAmount, o.Currency, o.CreatedAt, o.CancelledAt
                    })
                };
            }),

        new AssistantTool<OrderFilter>("open_order_list", ToolCategory.Ui,
            "Opens the order list with exactly these filters. Earlier filters are dropped. Use for new list requests.",
            (filter, _) =>
            {
                filter.EnsureValid();
                return Task.FromResult(session.Emit("orders.list.open", filter));
            }),

        new AssistantTool<OrderFilterUpdate>("update_order_filters", ToolCategory.Ui,
            "Changes some filters of the order list that is open now and keeps the others. Use for follow-ups such as 'only those created today'.",
            (update, _) => Task.FromResult(UpdateFilters(update, session))),

        new AssistantTool<OrderReference>("open_order_detail", ToolCategory.Ui,
            "Opens the detail screen of one order.",
            async (args, ct) => session.Emit("orders.detail.open", Reference(await FindAsync(args.OrderNumber, ct)))),

        new AssistantTool<OrderReference>("open_order_edit", ToolCategory.Ui,
            "Opens the edit form of one order without changing any field.",
            async (args, ct) => session.Emit("orders.edit.open", Reference(await FindAsync(args.OrderNumber, ct)))),

        new AssistantTool<DiscountRequest>("prepare_order_discount", ToolCategory.Ui,
            "Opens the edit form of an order with an additional discount filled in. Nothing is saved: the user reviews and saves it.",
            async (args, ct) => await PrepareDiscountAsync(args, session, ct)),

        new AssistantTool<DiscountRequest>("apply_order_discount", ToolCategory.Command,
            "Asks the user to approve an additional discount that is then applied directly. Use only when the user tells you to apply it (\"uygula\"), not when they want to see or prepare the form.",
            async (args, ct) => await RequestDiscountAsync(args, session, ct))
    ];

    private static object UpdateFilters(OrderFilterUpdate update, ToolSession session)
    {
        if (session.Context.ScreenId != ListScreen)
            throw new ToolRejectedException("Sipariş listesi açık değil. Yeni bir liste için open_order_list kullan.");
        update.EnsureValid();

        // Cancellation dates contradict any status other than cancelled.
        IEnumerable<string> clear = update.ClearFilters ?? [];
        if (update.Status is { } status && status != OrderStatus.Cancelled)
            clear = [.. clear, "cancelledFrom", "cancelledTo", "cancelledWithinHours"];
        return session.Emit("orders.filters.update", FilterPatch.Create<OrderFilter>(update, clear), boundToContext: true);
    }

    private async Task<object> PrepareDiscountAsync(DiscountRequest request, ToolSession session, CancellationToken cancellationToken)
    {
        // The same rule runs again when the user saves.
        var order = await FindForDiscountAsync(request, cancellationToken);
        var proposed = order.DiscountAfterAdding(request.AdditionalDiscount);

        return session.Emit("orders.discount.prepare", new
        {
            orderId = order.Id, orderNumber = order.OrderNumber, currentDiscount = order.DiscountAmount,
            proposedDiscount = proposed, currency = order.Currency
        });
    }

    private async Task<object> RequestDiscountAsync(DiscountRequest request, ToolSession session, CancellationToken cancellationToken)
    {
        var order = await FindForDiscountAsync(request, cancellationToken);
        order.DiscountAfterAdding(request.AdditionalDiscount);

        var command = new ApplyOrderDiscount(order.Id, (long)(request.AdditionalDiscount * 100), order.Currency);
        return session.RequestApproval(
            await proposals.ProposeAsync(ApplyOrderDiscount.CommandType, command, session.SessionId, cancellationToken));
    }

    private async Task<Order> FindForDiscountAsync(DiscountRequest request, CancellationToken cancellationToken)
    {
        var order = await FindAsync(request.OrderNumber, cancellationToken);
        if (request.Currency is { } currency && !currency.Equals(order.Currency, StringComparison.OrdinalIgnoreCase))
            throw new ToolRejectedException($"Siparişin para birimi {order.Currency}, istenen indirim {currency}.");
        return order;
    }

    private async Task<Order> FindAsync(string orderNumber, CancellationToken cancellationToken) =>
        await orders.GetByNumberAsync(orderNumber, cancellationToken)
        ?? throw new ToolRejectedException($"{orderNumber} numaralı sipariş bulunamadı.");

    private static object Reference(Order order) => new { orderId = order.Id, orderNumber = order.OrderNumber };
}
