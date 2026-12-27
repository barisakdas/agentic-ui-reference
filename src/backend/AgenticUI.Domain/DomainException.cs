namespace AgenticUI.Domain;

/// <summary>A business rule was violated. The message is shown to the end user.</summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
