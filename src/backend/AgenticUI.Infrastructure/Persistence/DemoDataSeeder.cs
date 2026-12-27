using AgenticUI.Application.Common;
using AgenticUI.Domain;

namespace AgenticUI.Infrastructure.Persistence;

/// <summary>Creates demo data relative to the current time, so "last 24 hours" and "today" always have results.</summary>
public static class DemoDataSeeder
{
    private static readonly string[] Customers =
    [
        "Ayşe Yılmaz", "Mehmet Demir", "Işık Teknoloji", "Çınar Market", "Elif Şahin", "Ömer Kaya",
        "İpek Tekstil", "Zeynep Arslan", "Güneş Elektrik", "Can Öztürk", "Deniz Yapı", "Selin Koç"
    ];

    public static async Task SeedAsync(AppDbContext db, BusinessCalendar calendar, CancellationToken cancellationToken = default)
    {
        db.Orders.AddRange(CreateOrders(calendar));
        db.Products.AddRange(CreateProducts(calendar.UtcNow));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static IEnumerable<Order> CreateOrders(BusinessCalendar calendar)
    {
        var now = calendar.UtcNow;
        var sinceMidnight = now - calendar.StartOfDayUtc(calendar.Today);

        // Always between midnight and now, even when the application starts at 00:01.
        DateTime Today(double fraction) => now - sinceMidnight * (1 - fraction);
        string Customer(int number) => Customers[number % Customers.Length];
        decimal Total(int number) => 450 + number * 137 % 6200;

        // 1001-1024: older orders in every status.
        for (var number = 1001; number <= 1024; number++)
        {
            var created = now.AddDays(-(1030 - number)).AddHours(-(number % 7));
            var status = (OrderStatus)(number % 5);
            yield return Order.Create($"ORD-{number}", Customer(number), Total(number), created, status,
                cancelledAt: status == OrderStatus.Cancelled ? created.AddHours(20) : null);
        }

        // 1025-1028: created days ago, cancelled within the last 24 hours.
        for (var number = 1025; number <= 1028; number++)
            yield return Order.Create($"ORD-{number}", Customer(number), Total(number), now.AddDays(-(1030 - number)),
                OrderStatus.Cancelled, cancelledAt: now.AddHours(-(number - 1024)));

        // 1029-1031: created and cancelled today.
        for (var number = 1029; number <= 1031; number++)
        {
            var created = Today((number - 1028) * 0.2);
            yield return Order.Create($"ORD-{number}", Customer(number), Total(number), created,
                OrderStatus.Cancelled, cancelledAt: created + (now - created) / 2);
        }

        // 1032-1041: created yesterday or today, still open.
        for (var number = 1032; number <= 1041; number++)
            yield return Order.Create($"ORD-{number}", Customer(number), Total(number),
                number % 2 == 0 ? Today((number - 1031) * 0.08) : now.AddDays(-1).AddHours(-(number - 1031)),
                number % 3 == 0 ? OrderStatus.Confirmed : OrderStatus.Pending);

        // The order used in the discount scenario.
        yield return Order.Create("ORD-1042", "Ayşe Yılmaz", 4750, now.AddDays(-2), OrderStatus.Confirmed, discountAmount: 150);
    }

    private static IEnumerable<Product> CreateProducts(DateTime now)
    {
        (string Name, string Sku, string Category, decimal Price, int Stock, bool Active)[] products =
        [
            ("Kablosuz Kulaklık", "ELK-001", "Elektronik", 1349.90m, 42, true),
            ("Mekanik Klavye", "ELK-002", "Elektronik", 2199m, 18, true),
            ("Kablosuz Mouse", "ELK-003", "Elektronik", 649.50m, 0, true),
            ("27 inç Monitör", "ELK-004", "Elektronik", 7899m, 9, true),
            ("USB-C Şarj Aleti", "ELK-005", "Elektronik", 499m, 120, true),
            ("Taşınabilir SSD 1 TB", "ELK-006", "Elektronik", 3250m, 0, true),
            ("Web Kamerası", "ELK-007", "Elektronik", 1120m, 15, false),
            ("Ofis Sandalyesi", "MOB-001", "Mobilya", 5490m, 7, true),
            ("Çalışma Masası", "MOB-002", "Mobilya", 6750m, 4, true),
            ("Kitaplık", "MOB-003", "Mobilya", 2890m, 0, true),
            ("Masa Lambası", "MOB-004", "Mobilya", 780m, 33, true),
            ("Dosya Dolabı", "MOB-005", "Mobilya", 4120m, 3, false),
            ("Filtre Kahve 1 kg", "GID-001", "Gıda", 620m, 85, true),
            ("Yeşil Çay", "GID-002", "Gıda", 145m, 0, true),
            ("Bitter Çikolata", "GID-003", "Gıda", 95m, 210, true),
            ("Zeytinyağı 5 L", "GID-004", "Gıda", 1850m, 26, true),
            ("A4 Fotokopi Kağıdı", "KRT-001", "Kırtasiye", 189m, 400, true),
            ("Dolma Kalem", "KRT-002", "Kırtasiye", 890m, 12, true),
            ("Çizgili Defter", "KRT-003", "Kırtasiye", 75m, 0, false),
            ("Beyaz Tahta", "KRT-004", "Kırtasiye", 1480m, 6, true)
        ];
        return products.Select((p, i) =>
            Product.Create(p.Name, p.Sku, p.Category, p.Price, p.Stock, p.Active, now.AddDays(-90 + i * 3)));
    }
}
