namespace AgenticUI.Application.Approvals;

/// <summary>One row of what the user approves, for example "Ödenecek tutar: 4.600,00 TRY → 4.400,00 TRY".</summary>
public sealed record PreviewLine(string Label, string Value);

/// <summary>
/// An operation the agent proposed and nobody has executed yet. The payload is fixed here on the server,
/// so approving means "run exactly this" and the client cannot change the values.
/// </summary>
public sealed record PendingCommand(
    string Id, string Status, string Type, object Payload, IReadOnlyList<PreviewLine> Preview, DateTime ExpiresAt)
{
    public const string PendingApproval = "pending_approval";
}

/// <summary>Knows how to describe and execute one type of command. Implement it once per operation.</summary>
public interface ICommandHandler
{
    string Type { get; }

    /// <summary>
    /// Checks the business rules against the current data and describes the outcome.
    /// Throws a DomainException when the operation is not allowed.
    /// </summary>
    Task<IReadOnlyList<PreviewLine>> PreviewAsync(object payload, CancellationToken cancellationToken);

    /// <summary>Changes the data. Called only after the user approved the current preview.</summary>
    Task ExecuteAsync(object payload, CancellationToken cancellationToken);
}
