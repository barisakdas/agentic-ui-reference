using Microsoft.AspNetCore.Mvc.Testing;

namespace AgenticUI.IntegrationTests;

/// <summary>
/// Checks whether a real model understands the demo sentences. Skipped by default and in CI.
/// Set RUN_LIVE_AI_TESTS=1 and the AI__* variables to run them. They cost tokens and may vary between runs.
/// </summary>
public class LiveModelTests
{
    private sealed class LiveTheoryAttribute : TheoryAttribute
    {
        public LiveTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("RUN_LIVE_AI_TESTS") != "1") Skip = "Needs a real model. Set RUN_LIVE_AI_TESTS=1.";
        }
    }

    [LiveTheory]
    [InlineData("Bana son 24 saat içinde iptal edilen siparişleri getir.", "dashboard", "orders.list.open")]
    [InlineData("Bunlardan sadece bugün oluşturulanları göster.", "orders.list", "orders.filters.update")]
    [InlineData("ORD-1042 numaralı siparişin detayını aç.", "dashboard", "orders.detail.open")]
    [InlineData("Bu siparişe 200 TL ek indirim uygulamak istiyorum.", "orders.detail", "orders.discount.prepare")]
    [InlineData("ORD-1042 numaralı siparişe indirim ekleyeceğim.", "dashboard", "orders.edit.open")]
    [InlineData("ORD-1042 numaralı siparişe 200 TL ek indirim uygulamak için formu hazırla.", "dashboard", "orders.discount.prepare")]
    [InlineData("ORD-1042 numaralı siparişe 200 TL ek indirim uygula.", "dashboard", "pending:orders.discount.apply")]
    [InlineData("Aktif ürünleri göster.", "dashboard", "products.list.open")]
    [InlineData("Stokta bulunmayan ürünleri getir.", "products.list", "products.list.open")]
    [InlineData("Elektronik kategorisindeki ürünleri listele.", "products.list", "products.list.open")]
    [InlineData("Bu ürünün fiyatını 1500 TL olarak güncellemek için formu hazırla.", "products.detail", "products.price.prepare")]
    [InlineData("Son 24 saatte kaç sipariş iptal edildi?", "dashboard", null)]
    [InlineData("Siparişi aç", "dashboard", null)]
    public async Task Model_chooses_the_expected_action(string message, string screenId, string? expectedAction)
    {
        var database = Path.Combine(Path.GetTempPath(), $"agentic-ui-live-{Guid.NewGuid():N}.db");
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={database}"));
        object? selectedEntity = screenId switch
        {
            "orders.detail" => new { type = "order", id = 42, label = "ORD-1042" },
            "products.detail" => new { type = "product", id = 1, label = "Kablosuz Kulaklık" },
            _ => null
        };
        object filters = screenId == "orders.list" ? new { status = "cancelled", cancelledWithinHours = 24 } : new { };

        var reply = await AssistantTests.ChatAsync(factory.CreateClient(), message, new { screenId, filters, selectedEntity, version = 1 });

        var actual = AssistantTests.Actions(reply).Select(a => a.GetProperty("type").GetString())
            .Concat(reply.GetProperty("commands").EnumerateArray().Select(c => $"pending:{c.GetProperty("type").GetString()}"));
        Assert.Equal(expectedAction is null ? [] : [expectedAction], actual);
    }
}
