using System.Text.Json.Serialization;
using AgenticUI.Domain;

namespace AgenticUI.Application.Approvals;

/// <summary>
/// The only write-related service the assistant tools can reach. It can propose a command but has no way to run one.
/// </summary>
public sealed class CommandProposals(IEnumerable<ICommandHandler> handlers, PendingCommandStore store)
{
    public async Task<PendingCommand> ProposeAsync(
        string type, object payload, string sessionId, CancellationToken cancellationToken = default)
    {
        var preview = await handlers.Single(h => h.Type == type).PreviewAsync(payload, cancellationToken);
        return store.Add(type, payload, preview, sessionId);
    }
}

public enum ApprovalStatus
{
    Executed,
    Rejected,

    /// <summary>The data changed after the proposal. Nothing ran, and the user has to approve the new preview.</summary>
    [JsonStringEnumMemberName(PendingCommand.PendingApproval)]
    PendingApproval
}

public sealed record ApprovalResult(ApprovalStatus Status, PendingCommand? Command = null);

/// <summary>Called by the API when the user presses a button. No tool depends on this class.</summary>
public sealed class CommandApprovals(IEnumerable<ICommandHandler> handlers, PendingCommandStore store)
{
    public async Task<ApprovalResult> ConfirmAsync(string id, string sessionId, CancellationToken cancellationToken = default)
    {
        var command = Take(id, sessionId);
        var handler = handlers.Single(h => h.Type == command.Type);

        // The rules run again on current data. A preview that differs is not what the user agreed to.
        var current = await handler.PreviewAsync(command.Payload, cancellationToken);
        if (!current.SequenceEqual(command.Preview))
            return new ApprovalResult(ApprovalStatus.PendingApproval, store.Add(command.Type, command.Payload, current, sessionId));

        await handler.ExecuteAsync(command.Payload, cancellationToken);
        return new ApprovalResult(ApprovalStatus.Executed);
    }

    public ApprovalResult Reject(string id, string sessionId)
    {
        Take(id, sessionId);
        return new ApprovalResult(ApprovalStatus.Rejected);
    }

    private PendingCommand Take(string id, string sessionId) =>
        store.Take(id, sessionId)
        ?? throw new DomainException("approval_not_found", "Bu onay artık geçerli değil. İşlemi yeniden iste.");
}
