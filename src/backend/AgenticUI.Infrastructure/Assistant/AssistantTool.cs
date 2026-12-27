using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.AI;

namespace AgenticUI.Infrastructure.Assistant;

public enum ToolCategory
{
    /// <summary>Reads data and returns it to the model.</summary>
    Query,

    /// <summary>Produces a UI action for the frontend.</summary>
    Ui,

    /// <summary>Asks for a data change. The tool only proposes it, and the user has to approve.</summary>
    Command
}

/// <summary>The tool call was refused. The message goes back to the model, so it can correct itself or ask the user.</summary>
public sealed class ToolRejectedException(string message) : Exception(message);

public abstract class AssistantTool(string name, ToolCategory category, string description) : AIFunction
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    public ToolCategory Category { get; } = category;
    public override string Name { get; } = name;
    public override string Description { get; } = description;
    public override JsonSerializerOptions JsonSerializerOptions => Json;
}

/// <summary>
/// One tool. Its parameter schema is generated from <typeparamref name="TArguments"/>, and the same type
/// validates what the model sends: unknown fields, wrong types and missing required values are rejected.
/// </summary>
public sealed class AssistantTool<TArguments>(
    string name, ToolCategory category, string description, Func<TArguments, CancellationToken, Task<object>> execute)
    : AssistantTool(name, category, description)
{
    private static readonly JsonElement Schema = AIJsonUtilities.CreateJsonSchema(typeof(TArguments), serializerOptions: Json);

    public override JsonElement JsonSchema => Schema;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        TArguments? parsed;
        try
        {
            var json = JsonSerializer.SerializeToElement(new Dictionary<string, object?>(arguments), Json);
            parsed = json.Deserialize<TArguments>(Json);
        }
        catch (JsonException exception)
        {
            throw new ToolRejectedException($"Geçersiz parametre: {exception.Path ?? Name}");
        }
        if (parsed is null) throw new ToolRejectedException("Parametreler boş olamaz.");
        return JsonSerializer.SerializeToElement(await execute(parsed, cancellationToken), Json);
    }
}
