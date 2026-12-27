using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgenticUI.IntegrationTests;

/// <summary>Sends chat requests through HTTP. No test needs an API key.</summary>
public class AssistantTests
{
    private static readonly object Dashboard = new { screenId = "dashboard", version = 1 };

    private static readonly object CancelledOrders = new
    {
        screenId = "orders.list", filters = new { status = "cancelled", cancelledWithinHours = 24 }, version = 12
    };

    private static object Selected(string type, int id, string label) =>
        new { screenId = $"{type}s.detail", selectedEntity = new { type, id, label }, version = 3 };

    // ---- Demo scenarios with the mock provider -------------------------------------------------

    [Theory]
    [InlineData("Bana son 24 saat içinde iptal edilen siparişleri getir.", "open_order_list", "orders.list.open",
        """{"status":"cancelled","cancelledWithinHours":24}""")]
    [InlineData("ORD-1042 numaralı siparişin detayını aç.", "open_order_detail", "orders.detail.open",
        """{"orderId":42,"orderNumber":"ORD-1042"}""")]
    [InlineData("Aktif ürünleri göster.", "open_product_list", "products.list.open", """{"isActive":true}""")]
    [InlineData("Stokta bulunmayan ürünleri getir.", "open_product_list", "products.list.open", """{"stockStatus":"outOfStock"}""")]
    [InlineData("Elektronik kategorisindeki ürünleri listele.", "open_product_list", "products.list.open", """{"category":"Elektronik"}""")]
    public async Task Request_becomes_a_ui_action(string message, string tool, string type, string payload)
    {
        using var factory = new ApiFactory();
        AssertAction(await ChatAsync(factory.CreateClient(), message, Dashboard), tool, type, payload);
    }

    [Fact]
    public async Task Follow_up_is_interpreted_with_the_screen_context()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        const string message = "Bunlardan sadece bugün oluşturulanları göster.";

        var reply = await ChatAsync(client, message, CancelledOrders);
        AssertAction(reply, "update_order_filters", "orders.filters.update",
            """{"createdOn":"today"}""");
        Assert.Equal(12, Actions(reply).Single().GetProperty("expectedContextVersion").GetInt32());

        // The same sentence means nothing on a screen without a list.
        Assert.Empty(Actions(await ChatAsync(client, message, Dashboard)));
    }

    [Fact]
    public async Task Discount_is_prepared_for_the_selected_order_and_nothing_is_saved()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var before = await client.GetJsonAsync("/api/orders/42");

        AssertAction(await ChatAsync(client, "Bu siparişe 200 TL ek indirim uygulamak istiyorum.", Selected("order", 42, "ORD-1042")),
            "prepare_order_discount", "orders.discount.prepare",
            """{"orderId":42,"orderNumber":"ORD-1042","currentDiscount":150,"proposedDiscount":350,"currency":"TRY"}""");

        Assert.Equal(before.GetRawText(), (await client.GetJsonAsync("/api/orders/42")).GetRawText());
    }

    /// <summary>The three autonomy levels of the article. The third one is covered by ApprovalTests.</summary>
    [Theory]
    [InlineData("ORD-1042 numaralı siparişe indirim ekleyeceğim.", "orders.edit.open")]
    [InlineData("ORD-1042 numaralı siparişe 200 TL ek indirim uygulamak için formu hazırla.", "orders.discount.prepare")]
    public async Task Wording_decides_how_far_the_agent_goes(string message, string expectedAction)
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(factory.CreateClient(), message, Dashboard);
        Assert.Equal(expectedAction, Actions(reply).Single().GetProperty("type").GetString());
        Assert.Equal(0, reply.GetProperty("commands").GetArrayLength());
    }

    [Fact]
    public async Task Price_is_prepared_for_the_selected_product_and_nothing_is_saved()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var before = await client.GetJsonAsync("/api/products/1");

        AssertAction(await ChatAsync(client, "Bu ürünün fiyatını 1500 TL olarak güncellemek için formu hazırla.", Selected("product", 1, "Kablosuz Kulaklık")),
            "prepare_product_price_update", "products.price.prepare",
            """{"productId":1,"name":"Kablosuz Kulaklık","currentPrice":1349.9,"proposedPrice":1500}""");

        Assert.Equal(before.GetRawText(), (await client.GetJsonAsync("/api/products/1")).GetRawText());
    }

    [Fact]
    public async Task Count_question_is_answered_in_the_chat()
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(factory.CreateClient(), "Son 24 saatte kaç sipariş iptal edildi?", Dashboard);
        Assert.Empty(Actions(reply));
        Assert.Equal("get_order_count", Trace(reply).Single().GetProperty("tool").GetString());
        Assert.Contains("7", reply.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("Siparişi aç")]
    [InlineData("Bu siparişe 200 TL ek indirim uygulamak istiyorum.")]
    [InlineData("Bu ürünün fiyatını 1500 TL olarak güncellemek için formu hazırla.")]
    public async Task Ambiguous_request_leads_to_a_question(string message)
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(factory.CreateClient(), message, Dashboard);
        Assert.Empty(Actions(reply));
        Assert.Empty(Trace(reply));
        Assert.Contains("?", reply.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Conversational_mode_answers_without_touching_the_screen()
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(factory.CreateClient(), "Bana son 24 saat içinde iptal edilen siparişleri getir.", Dashboard, "conversational");
        Assert.Empty(Actions(reply));
        Assert.Equal("find_order", Trace(reply).Single().GetProperty("tool").GetString());
        Assert.Contains("ORD-1031", reply.GetProperty("message").GetString());
    }

    // ---- Untrusted model output ----------------------------------------------------------------

    [Theory]
    [InlineData("open_order_list", """{"status":"archived"}""")]
    [InlineData("open_order_list", """{"url":"https://example.com"}""")]
    [InlineData("open_order_list", """{"cancelledWithinHours":-5}""")]
    [InlineData("open_order_list", """{"cancelledWithinHours":169}""")]
    [InlineData("open_order_list", """{"createdFrom":"yesterday"}""")]
    [InlineData("apply_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":99999}""")]
    [InlineData("apply_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":0.001}""")]
    [InlineData("apply_order_discount", """{"orderNumber":"ORD-1025","additionalDiscount":10}""")] // Cancelled order.
    [InlineData("open_order_detail", "{}")]
    [InlineData("open_order_detail", """{"orderNumber":null}""")]
    [InlineData("open_order_detail", """{"orderNumber":"ORD-9999"}""")]
    [InlineData("update_order_filters", """{"status":"pending"}""")] // The list is not open.
    [InlineData("prepare_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":-10}""")]
    [InlineData("prepare_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":99999}""")]
    [InlineData("prepare_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":10,"currency":"USD"}""")]
    [InlineData("prepare_order_discount", """{"orderNumber":"ORD-1025","additionalDiscount":10}""")] // Cancelled order.
    [InlineData("open_product_list", """{"category":"Uzay"}""")]
    [InlineData("open_product_detail", """{"product":"kablosuz"}""")] // Two products match.
    [InlineData("prepare_product_price_update", """{"product":"ELK-001","newPrice":0}""")]
    public async Task Invalid_tool_call_is_rejected_and_produces_no_action(string tool, string arguments)
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(Scripted(factory, (tool, arguments)), "test", Dashboard);
        Assert.Empty(Actions(reply));
        var call = Trace(reply).Single();
        Assert.Equal("rejected", call.GetProperty("outcome").GetString());
        Assert.NotEmpty(call.GetProperty("error").GetString()!);
    }

    [Fact]
    public async Task Ui_tools_cannot_be_called_in_conversational_mode_even_if_the_model_tries()
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(Scripted(factory, ("open_order_list", "{}")), "test", Dashboard, "conversational");
        Assert.Empty(Actions(reply));
    }

    [Fact]
    public async Task Number_of_actions_is_limited()
    {
        using var factory = new ApiFactory();
        var calls = Enumerable.Repeat(("open_order_list", "{}"), 5).ToArray();
        Assert.Equal(3, Actions(await ChatAsync(Scripted(factory, calls), "test", Dashboard)).Count);
    }

    [Fact]
    public async Task Changing_the_status_clears_cancellation_filters()
    {
        using var factory = new ApiFactory();
        var reply = await ChatAsync(Scripted(factory, ("update_order_filters", """{"status":"pending"}""")), "test", CancelledOrders);
        AssertAction(reply, "update_order_filters", "orders.filters.update",
            """{"status":"pending","cancelledFrom":null,"cancelledTo":null,"cancelledWithinHours":null}""");
    }

    // ---- Contract shared with the frontend -----------------------------------------------------

    [Fact]
    public async Task Every_action_matches_the_shared_contract_file()
    {
        var samples = JsonNode.Parse(await File.ReadAllTextAsync(ContractFile()))!.AsArray();
        (string Tool, string Arguments)[] calls =
        [
            ("open_order_list", """{"status":"cancelled","cancelledWithinHours":24}"""),
            ("update_order_filters", """{"createdOn":"today","clearFilters":["customerName"]}"""),
            ("open_order_detail", """{"orderNumber":"ORD-1042"}"""),
            ("open_order_edit", """{"orderNumber":"ord-1042"}"""),
            ("prepare_order_discount", """{"orderNumber":"ORD-1042","additionalDiscount":200,"currency":"TRY"}"""),
            ("open_product_list", """{"category":"elektronik","isActive":true,"stockStatus":"outOfStock","minPrice":100}"""),
            ("update_product_filters", """{"maxPrice":5000,"clearFilters":["minPrice"]}"""),
            ("open_product_detail", """{"product":"Kablosuz Kulaklık"}"""),
            ("open_product_edit", """{"product":"ELK-001"}"""),
            ("prepare_product_price_update", """{"product":"ELK-001","newPrice":1500}""")
        ];
        Assert.Equal(samples.Count, calls.Length);

        using var factory = new ApiFactory();
        foreach (var (sample, call) in samples.Zip(calls))
        {
            var context = call.Tool.Contains("product") ? new { screenId = "products.list", version = 1 } : new { screenId = "orders.list", version = 1 };
            var action = JsonNode.Parse(Actions(await ChatAsync(Scripted(factory, call), "test", context)).Single().GetRawText())!;
            Assert.StartsWith("action-", action["id"]!.GetValue<string>());
            action["id"] = "action-1";
            Assert.True(JsonNode.DeepEquals(sample, action), $"{call.Tool}\nexpected {sample!.ToJsonString()}\nactual   {action.ToJsonString()}");
        }
    }

    private static string ContractFile([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "contract", "ui-actions.json");

    // ---- Endpoint ------------------------------------------------------------------------------

    [Theory]
    [InlineData("""{"message":"","mode":"agentic","context":{"screenId":"dashboard","version":1}}""")]
    [InlineData("""{"message":"x","mode":"agentic"}""")]
    [InlineData("""{"message":"x","mode":"admin","context":{"screenId":"dashboard","version":1}}""")]
    [InlineData("""{"message":"x","mode":"agentic","history":[{"role":"system","text":"x"}],"context":{"screenId":"dashboard","version":1}}""")]
    [InlineData("""{"message":"x","mode":"agentic","context":{"screenId":"dashboard","filters":[1],"version":1}}""")]
    public async Task Invalid_chat_request_returns_400(string body)
    {
        using var factory = new ApiFactory();
        var response = await factory.CreateClient().PostAsync("/api/assistant/chat", new StringContent(body, null, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Provider_failure_returns_502_without_details()
    {
        using var factory = new ApiFactory();
        var client = WithChatClient(factory, new ScriptedChatClient([], new HttpRequestException("secret detail")));
        var response = await client.PostAsJsonAsync("/api/assistant/chat", new { message = "x", mode = "agentic", context = Dashboard });
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain("secret", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Mock_provider_identifies_itself()
    {
        using var factory = new ApiFactory();
        Assert.True((await factory.CreateClient().GetJsonAsync("/api/assistant/info")).GetProperty("isMock").GetBoolean());
    }

    // ---- Helpers -------------------------------------------------------------------------------

    internal static async Task<JsonElement> ChatAsync(HttpClient client, string message, object context, string mode = "agentic")
    {
        var response = await client.PostAsJsonAsync("/api/assistant/chat", new { message, mode, context });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    internal static List<JsonElement> Actions(JsonElement reply) => [.. reply.GetProperty("actions").EnumerateArray()];
    internal static List<JsonElement> Trace(JsonElement reply) => [.. reply.GetProperty("trace").EnumerateArray()];

    private static void AssertAction(JsonElement reply, string tool, string type, string payload)
    {
        var action = Actions(reply).Single();
        Assert.Equal(type, action.GetProperty("type").GetString());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(payload), JsonNode.Parse(action.GetProperty("payload").GetRawText())), action.GetRawText());
        var call = Trace(reply).Single();
        Assert.Equal(tool, call.GetProperty("tool").GetString());
        Assert.Equal(action.GetProperty("id").GetString(), call.GetProperty("actionId").GetString());
    }

    private static HttpClient Scripted(ApiFactory factory, params (string Tool, string Arguments)[] calls) =>
        WithChatClient(factory, new ScriptedChatClient(calls, null));

    private static HttpClient WithChatClient(ApiFactory factory, IChatClient chatClient) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton(chatClient)))).CreateClient();

    /// <summary>Plays a model that calls the given tools once, all in one turn, and then stops.</summary>
    private sealed class ScriptedChatClient((string Tool, string Arguments)[] calls, Exception? failure) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (failure is not null) throw failure;
            if (messages.Any(m => m.Role == ChatRole.Tool))
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
            var contents = calls.Select((call, i) => (AIContent)new FunctionCallContent(
                $"call-{i}", call.Tool, JsonSerializer.Deserialize<Dictionary<string, object?>>(call.Arguments))).ToList();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, contents)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
