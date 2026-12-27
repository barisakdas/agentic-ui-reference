namespace AgenticUI.Domain;

public enum OrderStatus
{
    Pending,
    Confirmed,
    Shipped,
    Delivered,
    Cancelled
}

public sealed class Order
{
    private Order() { }

    public int Id { get; private set; }
    public string OrderNumber { get; private set; } = "";
    public string CustomerName { get; private set; } = "";
    public OrderStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = "TRY";
    public DateTime CreatedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public decimal DiscountAmount { get; private set; }

    public bool IsClosed => Status is OrderStatus.Delivered or OrderStatus.Cancelled;

    public static Order Create(
        string orderNumber, string customerName, decimal totalAmount, DateTime createdAt,
        OrderStatus status = OrderStatus.Pending, decimal discountAmount = 0, DateTime? cancelledAt = null) => new()
    {
        OrderNumber = orderNumber,
        CustomerName = customerName,
        TotalAmount = totalAmount,
        CreatedAt = createdAt,
        Status = status,
        DiscountAmount = discountAmount,
        CancelledAt = cancelledAt
    };

    public void Update(string customerName, OrderStatus status, decimal discountAmount, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            throw new DomainException("customer_name_required", "Müşteri adı boş olamaz.");
        if (!Enum.IsDefined(status))
            throw new DomainException("invalid_status", "Geçersiz sipariş durumu.");
        if (IsClosed && status != Status)
            throw new DomainException("order_closed", "Teslim edilmiş veya iptal edilmiş siparişin durumu değiştirilemez.");
        if (discountAmount != DiscountAmount)
            EnsureDiscountAllowed(discountAmount);

        CustomerName = customerName.Trim();
        DiscountAmount = discountAmount;
        if (status == OrderStatus.Cancelled && Status != OrderStatus.Cancelled)
            CancelledAt = now;
        Status = status;
    }

    public void AddDiscount(decimal amount) => DiscountAmount = DiscountAfterAdding(amount);

    /// <summary>The total discount after adding an amount. Lets a caller check and show the outcome before changing anything.</summary>
    public decimal DiscountAfterAdding(decimal amount)
    {
        if (amount <= 0 || amount > TotalAmount)
            throw new DomainException("discount_out_of_range", "Ek indirim sıfırdan büyük olmalı ve sipariş tutarını aşmamalıdır.");
        var total = DiscountAmount + amount;
        EnsureDiscountAllowed(total);
        return total;
    }

    public void EnsureDiscountAllowed(decimal discountAmount)
    {
        if (IsClosed)
            throw new DomainException("order_closed", "Teslim edilmiş veya iptal edilmiş siparişe indirim uygulanamaz.");
        if (discountAmount < 0 || discountAmount > TotalAmount)
            throw new DomainException("discount_out_of_range", "İndirim 0 ile sipariş tutarı arasında olmalıdır.");
        if (decimal.Round(discountAmount, 2) != discountAmount)
            throw new DomainException("discount_precision", "İndirim en fazla iki ondalık basamak içerebilir.");
    }
}
