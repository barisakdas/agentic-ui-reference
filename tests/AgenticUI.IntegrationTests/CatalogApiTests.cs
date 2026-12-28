using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgenticUI.IntegrationTests;

public class CatalogApiTests
{
    [Fact]
    public async Task Seed_supports_the_demo_scenarios()
    {
        using var factory = new ApiFactory();
        await AssertSeedInvariants(factory.CreateClient(), "2026-12-28");
    }

    [Fact]
    public async Task Seed_supports_the_demo_scenarios_right_after_midnight()
    {
        using var factory = new ApiFactory { Now = new DateTimeOffset(2026, 12, 27, 21, 1, 0, TimeSpan.Zero) };
        await AssertSeedInvariants(factory.CreateClient(), "2026-12-28");
    }

    private static async Task AssertSeedInvariants(HttpClient client, string today)
    {
        var cancelled = Total(await client.GetJsonAsync("/api/orders?status=cancelled&cancelledWithinHours=24"));
        Assert.Equal(3, Total(await client.GetJsonAsync("/api/orders?status=cancelled&cancelledWithinHours=24&createdOn=today")));
        var cancelledToday = Total(await client.GetJsonAsync(
            $"/api/orders?status=cancelled&cancelledWithinHours=24&createdFrom={today}&createdTo={today}"));
        Assert.Equal(7, cancelled);
        Assert.Equal(3, cancelledToday);

        var order = (await client.GetJsonAsync("/api/orders?orderNumber=ORD-1042")).GetProperty("items")[0];
        Assert.Equal("TRY", order.GetProperty("currency").GetString());
        Assert.Equal("confirmed", order.GetProperty("status").GetString());
        Assert.Equal(150, order.GetProperty("discountAmount").GetDecimal());

        Assert.True(Total(await client.GetJsonAsync("/api/products?category=elektronik")) > 0);
        Assert.True(Total(await client.GetJsonAsync("/api/products?stockStatus=outOfStock")) > 0);
        Assert.True(Total(await client.GetJsonAsync("/api/products?isActive=false")) > 0);
    }

    [Fact]
    public async Task Search_is_case_insensitive_for_turkish_letters()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        Assert.True(Total(await client.GetJsonAsync("/api/orders?customerName=I%C5%9EIK")) > 0); // IŞIK
        Assert.Equal(1, Total(await client.GetJsonAsync("/api/products?name=%C5%9EARJ"))); // ŞARJ
    }

    [Fact]
    public async Task Price_range_compares_numerically()
    {
        using var factory = new ApiFactory();
        var result = await factory.CreateClient().GetJsonAsync("/api/products?minPrice=600&maxPrice=1200&pageSize=100");
        var prices = result.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("price").GetDecimal()).ToList();
        Assert.Equal(5, prices.Count);
        Assert.All(prices, price => Assert.InRange(price, 600, 1200));
    }

    [Fact]
    public async Task Dates_are_returned_as_utc()
    {
        using var factory = new ApiFactory();
        var order = (await factory.CreateClient().GetJsonAsync("/api/orders")).GetProperty("items")[0];
        Assert.EndsWith("Z", order.GetProperty("createdAt").GetString());
    }

    [Theory]
    [InlineData("/api/orders?cancelledWithinHours=0")]
    [InlineData("/api/orders?status=99")]
    [InlineData("/api/orders?status=unknown")]
    [InlineData("/api/products?minPrice=10&maxPrice=1")]
    public async Task Invalid_filters_return_400(string url)
    {
        using var factory = new ApiFactory();
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("createdFrom=0001-01-01", "")]
    [InlineData("createdTo=9999-12-31", "")]
    [InlineData("cancelledFrom=0001-01-01", "status=cancelled")]
    [InlineData("cancelledTo=9999-12-31", "status=cancelled")]
    public async Task Earliest_and_latest_dates_do_not_exclude_any_order(string dateFilter, string equivalentFilter)
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var expected = Total(await client.GetJsonAsync($"/api/orders?{equivalentFilter}"));
        Assert.True(expected > 0);
        Assert.Equal(expected, Total(await client.GetJsonAsync($"/api/orders?{dateFilter}")));
    }

    [Fact]
    public async Task Order_update_is_saved_and_business_rules_are_enforced()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = (await client.GetJsonAsync("/api/orders?orderNumber=ORD-1042")).GetProperty("items")[0].GetProperty("id").GetInt32();

        var saved = await client.PutAsJsonAsync($"/api/orders/{id}",
            new { customerName = "Ayşe Yılmaz", status = "confirmed", discountAmount = 350 });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var rejected = await client.PutAsJsonAsync($"/api/orders/{id}",
            new { customerName = "Ayşe Yılmaz", status = "confirmed", discountAmount = 99999 });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var problem = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("discount_out_of_range", problem.GetProperty("code").GetString());

        Assert.Equal(350, (await client.GetJsonAsync($"/api/orders/{id}")).GetProperty("discountAmount").GetDecimal());
    }

    [Fact]
    public async Task Product_update_is_saved_and_business_rules_are_enforced()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var product = (await client.GetJsonAsync("/api/products?name=ELK-001")).GetProperty("items")[0];
        var url = $"/api/products/{product.GetProperty("id").GetInt32()}";

        object Body(decimal price) => new { name = "Kablosuz Kulaklık", category = "Elektronik", price, stockQuantity = 42, isActive = true };
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(url, Body(1500))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(url, Body(0))).StatusCode);
        Assert.Equal(1500, (await client.GetJsonAsync(url)).GetProperty("price").GetDecimal());
    }

    /// <summary>
    /// A website can point its own domain at 127.0.0.1 (DNS rebinding) and would then share an origin with this API.
    /// The Host header still carries that domain, so checking it keeps such a site out.
    /// </summary>
    [Theory]
    [InlineData("localhost:8080", HttpStatusCode.OK)]
    [InlineData("127.0.0.1:8080", HttpStatusCode.OK)]
    [InlineData("[::1]:8080", HttpStatusCode.OK)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("localhost.evil.example", HttpStatusCode.BadRequest)]
    public async Task Only_local_host_names_are_accepted(string host, HttpStatusCode expected)
    {
        using var factory = new ApiFactory();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/orders/42");
        request.Headers.Host = host;
        Assert.Equal(expected, (await factory.CreateClient().SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Unknown_records_return_404()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/orders/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/products/999999")).StatusCode);
    }

    private static int Total(JsonElement page) => page.GetProperty("totalCount").GetInt32();
}
