using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using AgenticUI.Domain;

namespace AgenticUI.Application.Orders;

/// <summary>A day relative to now, resolved in the business time zone when the query runs.</summary>
public enum RelativeDay
{
    Today
}

/// <summary>The one definition of order filters, shared by the REST API and the assistant tools.</summary>
public record OrderFilter
{
    [Description("Full or partial order number.")]
    public string? OrderNumber { get; init; }
    public OrderStatus? Status { get; init; }
    [Description("Full or partial customer name.")]
    public string? CustomerName { get; init; }
    [Description("Creation day relative to now. Prefer this over explicit dates for 'today'.")]
    public RelativeDay? CreatedOn { get; init; }
    [Description("First creation day, inclusive, as yyyy-MM-dd.")]
    public DateOnly? CreatedFrom { get; init; }
    [Description("Last creation day, inclusive, as yyyy-MM-dd.")]
    public DateOnly? CreatedTo { get; init; }
    [Description("First cancellation day, inclusive, as yyyy-MM-dd.")]
    public DateOnly? CancelledFrom { get; init; }
    [Description("Last cancellation day, inclusive, as yyyy-MM-dd.")]
    public DateOnly? CancelledTo { get; init; }
    [Description("Cancelled within the last N hours. Filters by cancellation time, not creation time. Combine with status cancelled.")]
    [Range(1, MaxCancelledWithinHours)]
    public int? CancelledWithinHours { get; init; }

    private const int MaxCancelledWithinHours = 168;

    public void EnsureValid()
    {
        if (Status is { } status && !Enum.IsDefined(status))
            throw new DomainException("invalid_filter", "Geçersiz sipariş durumu.");
        if (CreatedOn is { } day && !Enum.IsDefined(day))
            throw new DomainException("invalid_filter", "Geçersiz oluşturulma günü.");
        if (OrderNumber?.Length > 100 || CustomerName?.Length > 100)
            throw new DomainException("invalid_filter", "Arama metni en fazla 100 karakter olabilir.");
        if (CreatedFrom > CreatedTo || CancelledFrom > CancelledTo)
            throw new DomainException("invalid_filter", "Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        if (CancelledWithinHours is < 1 or > MaxCancelledWithinHours)
            throw new DomainException("invalid_filter", "İptal süresi 1 ile 168 saat arasında olmalıdır.");
    }
}
