using System.Collections.Concurrent;

namespace AgenticUI.Application.Approvals;

/// <summary>
/// Keeps proposed commands until the user decides. Memory is enough for one server that may forget them on restart.
/// With several servers this belongs in the database.
/// </summary>
public sealed class PendingCommandStore(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private sealed record Entry(PendingCommand Command, string SessionId);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public PendingCommand Add(string type, object payload, IReadOnlyList<PreviewLine> preview, string sessionId)
    {
        RemoveExpired();
        var command = new PendingCommand(
            $"command-{Guid.NewGuid():N}", PendingCommand.PendingApproval, type, payload, preview, Now + Lifetime);
        _entries[command.Id] = new Entry(command, sessionId);
        return command;
    }

    /// <summary>
    /// Removes and returns a command. Of several simultaneous calls only one gets it, so an approval works once.
    /// Unknown, expired and foreign commands all return null, and a foreign session does not use the command up.
    /// </summary>
    public PendingCommand? Take(string id, string sessionId)
    {
        if (!_entries.TryGetValue(id, out var entry)) return null;
        if (entry.SessionId != sessionId || entry.Command.ExpiresAt <= Now) return null;
        return _entries.TryRemove(id, out _) ? entry.Command : null;
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private void RemoveExpired()
    {
        foreach (var (id, entry) in _entries)
            if (entry.Command.ExpiresAt <= Now) _entries.TryRemove(id, out _);
    }
}
