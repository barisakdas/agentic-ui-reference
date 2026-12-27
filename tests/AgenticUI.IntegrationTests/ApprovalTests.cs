using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgenticUI.Application.Approvals;
using AgenticUI.Application.Orders;
using AgenticUI.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUI.IntegrationTests;

/// <summary>Human-approved execution: the agent proposes, the user approves, the backend checks again and executes.</summary>
public class ApprovalTests
{
    private const string Request = "ORD-1042 numaralı siparişe 200 TL ek indirim uygula.";
    private static readonly object Dashboard = new { screenId = "dashboard", version = 1 };

    [Fact]
    public async Task Request_creates_a_pending_command_and_changes_nothing()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var reply = await AssistantTests.ChatAsync(client, Request, Dashboard);

        Assert.Empty(AssistantTests.Actions(reply));
        var command = JsonNode.Parse(reply.GetProperty("commands")[0].GetRawText())!;
        var trace = AssistantTests.Trace(reply).Single();
        Assert.Equal("apply_order_discount", trace.GetProperty("tool").GetString());
        Assert.Equal(command["id"]!.GetValue<string>(), trace.GetProperty("commandId").GetString());

        command["id"] = "command-1";
        var expected = JsonNode.Parse(await File.ReadAllTextAsync(ContractFile()));
        Assert.True(JsonNode.DeepEquals(expected, command), command.ToJsonString());
        Assert.Equal(150, await DiscountAsync(client));
    }

    [Fact]
    public async Task Approval_executes_the_command_exactly_once()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = await ProposeAsync(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => DecideAsync(client, id, "confirm")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.NotFound));
        Assert.Equal(350, await DiscountAsync(client));
    }

    [Fact]
    public async Task Another_session_can_neither_approve_nor_use_up_the_command()
    {
        using var factory = new ApiFactory();
        var owner = factory.CreateClient();
        var id = await ProposeAsync(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(factory.CreateClient(), id, "confirm")).StatusCode);
        Assert.Equal(150, await DiscountAsync(owner));
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(owner, id, "confirm")).StatusCode);
    }

    [Fact]
    public async Task Approval_expires()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = await ProposeAsync(client);

        factory.Now += PendingCommandStore.Lifetime;
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(client, id, "confirm")).StatusCode);
        Assert.Equal(150, await DiscountAsync(client));
    }

    [Fact]
    public async Task Rejected_command_cannot_be_approved_later()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = await ProposeAsync(client);

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(client, id, "reject")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(client, id, "confirm")).StatusCode);
        Assert.Equal(150, await DiscountAsync(client));
    }

    [Fact]
    public async Task Changed_order_needs_a_new_approval_with_current_values()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = await ProposeAsync(client);
        await UpdateOrderAsync(client, "confirmed", 500);

        var result = await (await DecideAsync(client, id, "confirm")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pending_approval", result.GetProperty("status").GetString());
        Assert.Equal(500, await DiscountAsync(client));

        var renewed = result.GetProperty("command");
        Assert.Contains("700,00", renewed.GetProperty("preview")[2].GetProperty("value").GetString());
        await DecideAsync(client, renewed.GetProperty("id").GetString()!, "confirm");
        Assert.Equal(700, await DiscountAsync(client));
    }

    [Fact]
    public async Task Business_rules_run_again_at_approval()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var id = await ProposeAsync(client);
        await UpdateOrderAsync(client, "cancelled", 150);

        var response = await DecideAsync(client, id, "confirm");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("order_closed", await response.Content.ReadAsStringAsync());
        Assert.Equal(150, await DiscountAsync(client));
    }

    [Fact]
    public async Task Change_between_check_and_save_is_detected()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler>();
        var command = new ApplyOrderDiscount(42, 20000, "TRY");

        await handler.PreviewAsync(command, default);
        await UpdateOrderAsync(client, "confirmed", 500);

        var error = await Assert.ThrowsAsync<DomainException>(() => handler.ExecuteAsync(command, default));
        Assert.Equal("concurrent_change", error.Code);
        Assert.Equal(500, await DiscountAsync(client));
    }

    [Fact]
    public async Task Approving_in_the_chat_is_not_an_approval()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await ProposeAsync(client);
        await AssistantTests.ChatAsync(client, "Onaylıyorum, uygula.", Dashboard);
        Assert.Equal(150, await DiscountAsync(client));
    }

    private static async Task<string> ProposeAsync(HttpClient client) =>
        (await AssistantTests.ChatAsync(client, Request, Dashboard)).GetProperty("commands")[0].GetProperty("id").GetString()!;

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, string id, string decision) =>
        client.PostAsync($"/api/agent/commands/{id}/{decision}", null);

    private static async Task<decimal> DiscountAsync(HttpClient client) =>
        (await client.GetJsonAsync("/api/orders/42")).GetProperty("discountAmount").GetDecimal();

    private static async Task UpdateOrderAsync(HttpClient client, string status, decimal discountAmount) =>
        (await client.PutAsJsonAsync("/api/orders/42", new { customerName = "Ayşe Yılmaz", status, discountAmount })).EnsureSuccessStatusCode();

    private static string ContractFile([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "contract", "pending-command.json");
}
