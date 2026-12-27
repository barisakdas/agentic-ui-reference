using System.Text.Json;
using AgenticUI.Application.Assistant;
using AgenticUI.Infrastructure.Assistant;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AgenticUI.Api.Endpoints;

public static class AssistantEndpoints
{
    private const int MaxTextLength = 2000;
    private const int MaxHistory = 10;

    private static readonly string[] Suggestions =
    [
        "Bana son 24 saat içinde iptal edilen siparişleri getir.",
        "ORD-1042 numaralı siparişin detayını aç.",
        "ORD-1042 numaralı siparişe 200 TL ek indirim uygula.",
        "Stokta bulunmayan ürünleri getir.",
        "Elektronik kategorisindeki ürünleri listele.",
        "Son 24 saatte kaç sipariş iptal edildi?"
    ];

    public sealed record AssistantInfo(string Provider, string? Model, bool IsMock, IReadOnlyList<string> Suggestions);

    public static void MapAssistantEndpoints(this IEndpointRouteBuilder app)
    {
        var assistant = app.MapGroup("/api/assistant").WithTags("Assistant");

        assistant.MapGet("/info", (AiSettings settings) =>
            new AssistantInfo(settings.Provider, settings.Model, settings.IsMock, Suggestions));

        assistant.MapPost("/chat", async Task<Results<Ok<ChatReply>, ValidationProblem, ProblemHttpResult>> (
            ChatRequest request, HttpContext http, IAssistant service, CancellationToken cancellationToken) =>
        {
            if (Validate(request) is { Count: > 0 } errors) return TypedResults.ValidationProblem(errors);
            try
            {
                return TypedResults.Ok(await service.ReplyAsync(request, AgentSession.GetOrCreate(http), cancellationToken));
            }
            catch (AssistantUnavailableException exception)
            {
                return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }

    private static Dictionary<string, string[]> Validate(ChatRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > MaxTextLength)
            errors["message"] = [$"Must be between 1 and {MaxTextLength} characters."];
        if (request.History is { } history &&
            (history.Count > MaxHistory || history.Any(turn => string.IsNullOrEmpty(turn?.Text) || turn.Text.Length > MaxTextLength)))
            errors["history"] = [$"At most {MaxHistory} messages of up to {MaxTextLength} characters."];

        var context = request.Context;
        if (context is null || string.IsNullOrWhiteSpace(context.ScreenId) || context.ScreenId.Length > 100)
            errors["context"] = ["A screenId of up to 100 characters is required."];
        else if (context.Filters is { } filters && (filters.ValueKind != JsonValueKind.Object || filters.GetRawText().Length > MaxTextLength))
            errors["context.filters"] = ["Must be a small JSON object."];
        else if (context.SelectedEntity is { } entity &&
                 (entity.Type is not { Length: > 0 and <= 50 } || entity.Label is not { Length: > 0 and <= 200 }))
            errors["context.selectedEntity"] = ["Type and label are required."];
        return errors;
    }
}
