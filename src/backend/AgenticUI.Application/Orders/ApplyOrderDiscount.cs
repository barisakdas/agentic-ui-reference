using System.Globalization;
using AgenticUI.Application.Approvals;
using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application.Orders;

/// <summary>Adds to the discount of an order. The amount is in the smallest unit of the currency: 20000 is 200 TRY.</summary>
public sealed record ApplyOrderDiscount(int OrderId, long AmountMinor, string Currency)
{
    public const string CommandType = "orders.discount.apply";
}

public sealed class ApplyOrderDiscountHandler(IAppDbContext db) : ICommandHandler
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public string Type => ApplyOrderDiscount.CommandType;

    public async Task<IReadOnlyList<PreviewLine>> PreviewAsync(object payload, CancellationToken cancellationToken)
    {
        var command = (ApplyOrderDiscount)payload;
        var order = await LoadAsync(command, cancellationToken);
        var discount = order.DiscountAfterAdding(Amount(command));

        string Money(decimal value) => $"{value.ToString("N2", Turkish)} {order.Currency}";
        return
        [
            new("Sipariş", order.OrderNumber),
            new("Ek indirim", Money(Amount(command))),
            new("Toplam indirim", $"{Money(order.DiscountAmount)} → {Money(discount)}"),
            new("Ödenecek tutar", $"{Money(order.TotalAmount - order.DiscountAmount)} → {Money(order.TotalAmount - discount)}")
        ];
    }

    public async Task ExecuteAsync(object payload, CancellationToken cancellationToken)
    {
        var command = (ApplyOrderDiscount)payload;
        // Within one request EF Core returns the instance the preview was built from. If the row has changed since,
        // the concurrency check in SaveChanges fails instead of saving something the user did not see.
        var order = await LoadAsync(command, cancellationToken);
        order.AddDiscount(Amount(command));
        await db.SaveOrThrowConflictAsync(cancellationToken);
    }

    private async Task<Order> LoadAsync(ApplyOrderDiscount command, CancellationToken cancellationToken)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == command.OrderId, cancellationToken)
            ?? throw new DomainException("order_not_found", "Sipariş bulunamadı.");
        if (order.Currency != command.Currency)
            throw new DomainException("currency_mismatch", "Siparişin para birimi değişmiş.");
        return order;
    }

    private static decimal Amount(ApplyOrderDiscount command) => command.AmountMinor / 100m;
}
