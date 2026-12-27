using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AgenticUI.Application.Approvals;

namespace AgenticUI.Application.Assistant;

/// <summary>The boundary between the application and any AI implementation.</summary>
public interface IAssistant
{
    Task<ChatReply> ReplyAsync(ChatRequest request, string sessionId, CancellationToken cancellationToken = default);
}

public enum AssistantMode
{
    /// <summary>Answers in the chat only. UI tools are not offered to the model.</summary>
    Conversational,

    /// <summary>May also operate the existing screens.</summary>
    Agentic
}

public enum ChatRole
{
    User,
    Assistant
}

public sealed record ChatTurn(ChatRole Role, string Text);

public sealed record SelectedEntity(string Type, int Id, string Label);

/// <summary>What the frontend tells about the current screen. It comes from the client, so it is a hint and not a fact.</summary>
public sealed record ScreenContext(string ScreenId, JsonElement? Filters, SelectedEntity? SelectedEntity, int Version);

public sealed record ChatRequest(string Message, AssistantMode Mode, IReadOnlyList<ChatTurn>? History, ScreenContext Context);

/// <summary>A structured request to the frontend. Producing one does not mean it was executed.</summary>
public sealed record UiAction(
    string Id, int Version, string Type,
    // Set when the action only makes sense on the screen state the agent saw. The frontend rejects it on any other.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ExpectedContextVersion,
    JsonObject Payload)
{
    /// <summary>Must match CONTRACT_VERSION on the frontend.</summary>
    public const int ContractVersion = 1;
}

public enum ToolOutcome
{
    Succeeded,
    Rejected
}

/// <summary>What the Agent Inspector shows about a tool call. Contains no model reasoning.</summary>
public sealed record ToolTrace(
    string Tool, string Category, JsonObject Arguments, ToolOutcome Outcome, string? Error,
    string? ActionId, string? CommandId);

public sealed record ChatReply(
    string Message, IReadOnlyList<UiAction> Actions, IReadOnlyList<PendingCommand> Commands, IReadOnlyList<ToolTrace> Trace);

public sealed class AssistantUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
