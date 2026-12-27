using AgenticUI.Application.Common;
using AgenticUI.Domain;
using Microsoft.EntityFrameworkCore;

namespace AgenticUI.Application.Orders;

/// <summary>Read side. This is the only order service the assistant tools can reach.</summary>
public sealed class OrderQueries(IAppDbContext db, BusinessCalendar calendar)
{
    public Task<PagedResult<Order>> SearchAsync(
        OrderFilter filter, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
        Apply(filter)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .ToPagedResultAsync(page, pageSize, cancellationToken);

    public Task<int> CountAsync(OrderFilter filter, CancellationToken cancellationToken = default) =>
        Apply(filter).CountAsync(cancellationToken);

    public Task<Order?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<Order?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken = default)
    {
        var normalized = orderNumber.Trim().ToUpperInvariant();
        return db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrderNumber == normalized, cancellationToken);
    }

    private IQueryable<Order> Apply(OrderFilter filter)
    {
        filter.EnsureValid();
        var query = db.Orders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.OrderNumber))
        {
            var number = filter.OrderNumber.Trim().ToUpperInvariant();
            query = query.Where(o => o.OrderNumber.Contains(number));
        }
        if (filter.Status is { } status)
            query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(filter.CustomerName))
        {
            var name = TextNormalizer.Fold(filter.CustomerName);
            query = query.Where(o => EF.Property<string>(o, SearchColumns.Name).Contains(name));
        }
        if (filter.CreatedOn is RelativeDay.Today)
        {
            var from = calendar.StartOfDayUtc(calendar.Today);
            var until = calendar.StartOfDayUtc(calendar.Today.AddDays(1));
            query = query.Where(o => o.CreatedAt >= from && o.CreatedAt < until);
        }
        if (filter.CreatedFrom is { } createdFrom)
        {
            var from = calendar.StartOfDayUtc(createdFrom);
            query = query.Where(o => o.CreatedAt >= from);
        }
        if (filter.CreatedTo is { } createdTo)
        {
            var until = calendar.StartOfDayUtc(createdTo.AddDays(1));
            query = query.Where(o => o.CreatedAt < until);
        }
        if (filter.CancelledFrom is { } cancelledFrom)
        {
            var from = calendar.StartOfDayUtc(cancelledFrom);
            query = query.Where(o => o.CancelledAt >= from);
        }
        if (filter.CancelledTo is { } cancelledTo)
        {
            var until = calendar.StartOfDayUtc(cancelledTo.AddDays(1));
            query = query.Where(o => o.CancelledAt < until);
        }
        if (filter.CancelledWithinHours is { } hours)
        {
            var since = calendar.UtcNow.AddHours(-hours);
            query = query.Where(o => o.CancelledAt >= since);
        }
        return query;
    }
}
