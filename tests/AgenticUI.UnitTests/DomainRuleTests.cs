using AgenticUI.Application.Common;
using AgenticUI.Application.Orders;
using AgenticUI.Domain;

namespace AgenticUI.UnitTests;

public class DomainRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc);

    private static Order NewOrder(OrderStatus status = OrderStatus.Confirmed) =>
        Order.Create("ORD-1", "Test", 1000, Now.AddDays(-1), status, 100);

    [Theory]
    [InlineData(-1, "discount_out_of_range")]
    [InlineData(1000.01, "discount_out_of_range")]
    [InlineData(10.005, "discount_precision")]
    public void Invalid_discount_is_rejected(decimal discount, string code)
    {
        var order = NewOrder();
        var error = Assert.Throws<DomainException>(() => order.Update("Test", OrderStatus.Confirmed, discount, Now));
        Assert.Equal(code, error.Code);
        Assert.Equal(100, order.DiscountAmount);
    }

    [Theory]
    [InlineData(OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Delivered)]
    public void Closed_order_accepts_neither_discount_nor_status_change(OrderStatus status)
    {
        Assert.Throws<DomainException>(() => NewOrder(status).Update("Test", status, 200, Now));
        Assert.Throws<DomainException>(() => NewOrder(status).Update("Test", OrderStatus.Pending, 100, Now));
    }

    [Fact]
    public void Cancelling_sets_the_cancellation_time()
    {
        var order = NewOrder();
        order.Update("Test", OrderStatus.Cancelled, 100, Now);
        Assert.Equal(Now, order.CancelledAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.999)]
    public void Invalid_price_is_rejected(decimal price) =>
        Assert.Throws<DomainException>(() => Product.EnsurePriceAllowed(price));

    [Theory]
    [InlineData("IŞIK", "isik")]
    [InlineData("ışık", "isik")]
    [InlineData("İPEK", "ipek")]
    [InlineData("Çınar", "cinar")]
    public void Turkish_text_is_folded(string input, string expected) =>
        Assert.Equal(expected, TextNormalizer.Fold(input));

    [Fact]
    public void Invalid_filters_are_rejected()
    {
        Assert.Throws<DomainException>(() => new OrderFilter { CancelledWithinHours = 0 }.EnsureValid());
        Assert.Throws<DomainException>(() => new OrderFilter { Status = (OrderStatus)99 }.EnsureValid());
        Assert.Throws<DomainException>(() => new OrderFilter
        {
            CreatedFrom = new DateOnly(2026, 2, 1), CreatedTo = new DateOnly(2026, 1, 1)
        }.EnsureValid());
    }

    [Fact]
    public void Today_follows_the_business_time_zone()
    {
        // 22:30 UTC is already the next day in Istanbul.
        var calendar = new BusinessCalendar(
            new FixedTime(new DateTimeOffset(2026, 12, 27, 22, 30, 0, TimeSpan.Zero)),
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"));

        Assert.Equal(new DateOnly(2026, 12, 28), calendar.Today);
        Assert.Equal(new DateTime(2026, 12, 27, 21, 0, 0), calendar.StartOfDayUtc(calendar.Today));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
