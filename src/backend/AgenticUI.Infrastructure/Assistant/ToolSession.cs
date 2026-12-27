using System.Text.Json;
using System.Text.Json.Nodes;
using AgenticUI.Application.Approvals;
using AgenticUI.Application.Assistant;

namespace AgenticUI.Infrastructure.Assistant;

/// <summary>A group of related tools. Register an implementation to give the assistant new capabilities.</summary>
public interface IToolset
{
    IEnumerable<AssistantTool> CreateTools(ToolSession session);
}

/// <summary>State of one chat request: the screen the user sees, and what the tools have produced so far.</summary>
public sealed class ToolSession(ScreenContext context, string sessionId)
{
    private const int MaxActions = 3;
    private readonly List<UiAction> _actions = [];

    public ScreenContext Context { get; } = context;
    public string SessionId { get; } = sessionId;
    public IReadOnlyList<UiAction> Actions => _actions;
    public PendingCommand? Command { get; private set; }

    /// <summary>
    /// Queues a UI action. Id and contract version are assigned here, never by the model.
    /// Set <paramref name="boundToContext"/> when the action is only valid on the screen state the user has now.
    /// </summary>
    public object Emit<TPayload>(string type, TPayload payload, bool boundToContext = false)
    {
        if (_actions.Count >= MaxActions)
            throw new ToolRejectedException($"Tek istekte en fazla {MaxActions} ekran işlemi yapılabilir.");

        var json = (JsonObject)JsonSerializer.SerializeToNode(payload, AssistantTool.Json)!;
        _actions.Add(new UiAction(
            $"action-{Guid.NewGuid():N}", UiAction.ContractVersion, type, boundToContext ? Context.Version : null, json));
        return new { queued = true, note = "Sent to the frontend. It has not run yet, so do not say it is finished." };
    }

    /// <summary>Hands a proposed command to the user. One per request, so every approval covers one visible change.</summary>
    public object RequestApproval(PendingCommand command)
    {
        if (Command is not null)
            throw new ToolRejectedException("Tek istekte yalnızca bir işlem onaya sunulabilir.");
        Command = command;
        return new { status = command.Status, note = "Nothing has changed. The user must approve with the button in the chat panel." };
    }
}

/// <summary>Builds the payload of the "*.filters.update" actions: new values are set, null removes a filter.</summary>
public static class FilterPatch
{
    public static JsonObject Create<TFilter>(TFilter changes, IEnumerable<string> clear)
    {
        var patch = (JsonObject)JsonSerializer.SerializeToNode(changes, AssistantTool.Json)!;
        var known = typeof(TFilter).GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToHashSet();

        foreach (var name in clear)
        {
            if (!known.Contains(name)) throw new ToolRejectedException($"Bilinmeyen filtre: {name}");
            // A filter that is both set and cleared keeps its new value.
            patch.TryAdd(name, null);
        }
        if (patch.Count == 0) throw new ToolRejectedException("Değiştirilecek bir filtre belirtilmedi.");
        return patch;
    }
}
