using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using AgenticUI.Application.Common;
using Microsoft.Extensions.AI;

namespace AgenticUI.Infrastructure.Assistant;

/// <summary>
/// NOT a language model. A handful of keyword rules that produce real function calls for the demo sentences,
/// so the rest of the pipeline can run in demos and tests without an API key.
/// </summary>
public sealed partial class MockChatClient : IChatClient
{
    private const string Help =
        "Mock AI yalnızca demo cümlelerini tanır. Örneğin \"Aktif ürünleri göster\" ya da \"ORD-1042 numaralı siparişin detayını aç\" yazabilirsin.";

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var toolResult = list[^1].Contents.OfType<FunctionResultContent>().FirstOrDefault();
        var content = toolResult is null
            ? Decide(new MockRequest(list, options))
            : new TextContent(Summarize(list, toolResult));
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [content])));
    }

    private static AIContent Decide(MockRequest request)
    {
        var text = request.Text;
        var amount = Amount().Match(text) is { Success: true } match ? ParseAmount(match.Groups[1].Value) : (decimal?)null;
        var order = OrderNumber().Match(text) is { Success: true } number
            ? $"ORD-{number.Groups[1].Value}"
            : text.Contains("bu siparis") ? request.Selected("order") : null;
        var product = text.Contains("bu urun") ? request.Selected("product") : null;

        if (text.Contains("indirim"))
        {
            if (!request.Agentic) return NeedsAgenticMode();
            if (order is null) return Ask("Hangi siparişe indirim uygulamak istiyorsun?");
            if (amount is null) return Call("open_order_edit", new() { ["orderNumber"] = order });
            return Call(ApplyNow().IsMatch(text) ? "apply_order_discount" : "prepare_order_discount", new() { ["orderNumber"] = order, ["additionalDiscount"] = amount, ["currency"] = "TRY" });
        }
        if (text.Contains("fiyat") && amount is not null)
        {
            if (!request.Agentic) return NeedsAgenticMode();
            if (product is null) return Ask("Hangi ürünün fiyatını güncellemek istiyorsun? Önce ürünün detayını açabilirsin.");
            return Call("prepare_product_price_update", new() { ["product"] = product, ["newPrice"] = amount });
        }
        if (product is not null)
            return text.Contains("stok") ? Call("get_product_stock", new() { ["product"] = product })
                : !request.Agentic ? Call("find_product", new() { ["name"] = product })
                : Call(text.Contains("duzenle") ? "open_product_edit" : "open_product_detail", new() { ["product"] = product });
        if (order is not null)
            return !request.Agentic || text.Contains("durum") ? Call("find_order", new() { ["orderNumber"] = order })
                : Call(text.Contains("duzenle") ? "open_order_edit" : "open_order_detail", new() { ["orderNumber"] = order });

        var followUp = text.Contains("bunlar") || text.Contains("sadece");
        var onProducts = text.Contains("urun") || (followUp && !text.Contains("siparis") && request.ScreenId == "products.list");
        if (onProducts)
        {
            var filters = ProductFilters(text);
            if (filters.Count == 0 && !text.Contains("urunler")) return Ask("Hangi ürünü istiyorsun?");
            if (!request.Agentic) return Call("find_product", filters);
            return Call(followUp && request.ScreenId == "products.list" ? "update_product_filters" : "open_product_list", filters);
        }

        var onOrders = text.Contains("siparis") || (followUp && request.ScreenId == "orders.list");
        if (onOrders)
        {
            var filters = OrderFilters(text, request.Today, followUp);
            if (text.Contains("kac ")) return Call("get_order_count", filters);
            if (filters.Count == 0 && !text.Contains("siparisler")) return Ask("Hangi siparişi istiyorsun? Sipariş numarasını yazar mısın?");
            if (!request.Agentic) return Call("find_order", filters);
            return Call(followUp && request.ScreenId == "orders.list" ? "update_order_filters" : "open_order_list", filters);
        }
        return Ask(Help);
    }

    private static Dictionary<string, object?> OrderFilters(string text, string today, bool followUp)
    {
        var filters = new Dictionary<string, object?>();
        (string Word, string Status)[] statuses =
            [("iptal", "cancelled"), ("bekleyen", "pending"), ("onayl", "confirmed"), ("kargo", "shipped"), ("teslim", "delivered")];
        var status = statuses.FirstOrDefault(s => text.Contains(s.Word)).Status;
        if (status is not null) filters["status"] = status;
        if (status == "cancelled" && Hours().Match(text) is { Success: true } hours)
            filters["cancelledWithinHours"] = int.Parse(hours.Groups[1].Value, CultureInfo.InvariantCulture);
        if (text.Contains("bugun"))
        {
            var cancelledToday = status == "cancelled" && !followUp && !text.Contains("olustur");
            if (cancelledToday) filters["cancelledFrom"] = filters["cancelledTo"] = today;
            else filters["createdOn"] = "today";
        }
        return filters;
    }

    private static Dictionary<string, object?> ProductFilters(string text)
    {
        var filters = new Dictionary<string, object?>();
        if (text.Contains("pasif")) filters["isActive"] = false;
        else if (text.Contains("aktif")) filters["isActive"] = true;
        if (text.Contains("stok"))
            filters["stockStatus"] = OutOfStock().IsMatch(text) ? "outOfStock" : "inStock";
        if (Category().Match(text) is { Success: true } category) filters["category"] = category.Groups[1].Value;
        return filters;
    }

    private static string Summarize(List<ChatMessage> messages, FunctionResultContent toolResult)
    {
        var tool = messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Last(c => c.CallId == toolResult.CallId).Name;
        if (toolResult.Result is not JsonElement result) return "Tool çağrısı tamamlanamadı.";
        if (result.TryGetProperty("error", out var error)) return error.GetString()!;

        return tool switch
        {
            "get_order_count" => $"Ölçütlere uyan {result.GetProperty("count").GetInt32()} sipariş var.",
            "get_product_stock" => $"{result.GetProperty("name").GetString()} stoğu: {result.GetProperty("stockQuantity").GetInt32()} adet.",
            "find_order" => Lines(result, "sipariş", o => $"{o.GetProperty("orderNumber")}, {o.GetProperty("customerName")}, {StatusLabel(o)}, {o.GetProperty("totalAmount").GetDecimal():0.##} {o.GetProperty("currency")}"),
            "find_product" => Lines(result, "ürün", p => $"{p.GetProperty("name")}, {p.GetProperty("price").GetDecimal():0.##} TL, stok {p.GetProperty("stockQuantity")}"),
            "update_order_filters" or "update_product_filters" => "Listeyi daraltıyorum.",
            "prepare_order_discount" => "İndirimi formda hazırlıyorum. Kontrol edip kaydetmek sana kalıyor.",
            "apply_order_discount" => "İndirimi hazırladım. Onaylarsan uygulanacak.",
            "prepare_product_price_update" => "Yeni fiyatı formda hazırlıyorum. Kontrol edip kaydetmek sana kalıyor.",
            _ => "İstediğin ekranı açıyorum."
        };
    }

    private static string StatusLabel(JsonElement order) => order.GetProperty("status").GetString() switch
    {
        "pending" => "bekliyor", "confirmed" => "onaylandı", "shipped" => "kargoda", "delivered" => "teslim edildi", _ => "iptal edildi"
    };

    private static string Lines(JsonElement result, string noun, Func<JsonElement, string> format)
    {
        var total = result.GetProperty("totalCount").GetInt32();
        if (total == 0) return $"Bu ölçütlere uyan {noun} yok.";
        var items = result.GetProperty("items").EnumerateArray().Select(item => $"- {format(item)}").ToList();
        var header = total > items.Count ? $"{total} {noun} var, ilk {items.Count} tanesi:" : $"{total} {noun} var:";
        return string.Join('\n', [header, .. items]);
    }

    private static decimal ParseAmount(string value) =>
        // Turkish notation: 1.500,50
        decimal.Parse(value.Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture);

    private static FunctionCallContent Call(string tool, Dictionary<string, object?> arguments) =>
        new($"mock-{Guid.NewGuid():N}", tool, arguments);

    private static TextContent Ask(string question) => new(question);

    private static TextContent NeedsAgenticMode() => new("Conversational modda form hazırlayamam. Bunun için Agentic moduna geçebilirsin.");

    [GeneratedRegex(@"ord-?\s*(\d+)")] private static partial Regex OrderNumber();
    [GeneratedRegex(@"(\d+(?:\.\d{3})*(?:,\d{1,2})?)\s*(?:tl|try|lira)")] private static partial Regex Amount();
    [GeneratedRegex(@"\buygula\W*$")] private static partial Regex ApplyNow();
    [GeneratedRegex(@"son\s+(\d{1,3})\s+saat")] private static partial Regex Hours();
    [GeneratedRegex(@"stok\w*\s+(?:yok|bulunmayan|olmayan|kalmayan)|stoksuz")] private static partial Regex OutOfStock();
    [GeneratedRegex(@"(\w+)\s+kategori")] private static partial Regex Category();

    /// <summary>Reads what the orchestrator wrote into the prompt, the same input a real model gets.</summary>
    private sealed class MockRequest
    {
        private readonly JsonElement _context;

        public MockRequest(List<ChatMessage> messages, ChatOptions? options)
        {
            var prompt = messages[0].Text.Split('\n');
            string Line(string marker) => prompt.Last(line => line.StartsWith(marker, StringComparison.Ordinal))[marker.Length..].Trim();

            Text = TextNormalizer.Fold(messages.Last(m => m.Role == ChatRole.User).Text);
            Today = Line(AssistantOrchestrator.TodayMarker);
            Agentic = options?.Tools?.Any(tool => tool.Name == "open_order_list") ?? false;
            _context = JsonDocument.Parse(Line(AssistantOrchestrator.ContextMarker)).RootElement;
        }

        public string Text { get; }
        public string Today { get; }
        public bool Agentic { get; }
        public string? ScreenId => _context.GetProperty("screenId").GetString();

        public string? Selected(string type) =>
            _context.TryGetProperty("selectedEntity", out var entity) && entity.GetProperty("type").GetString() == type
                ? entity.GetProperty("label").GetString()
                : null;
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
            yield return update;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
