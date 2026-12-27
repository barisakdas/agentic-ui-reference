using System.ClientModel;
using AgenticUI.Application.Assistant;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;

namespace AgenticUI.Infrastructure.Assistant;

/// <summary>Read from the "AI" section, for example the environment variable AI__Provider.</summary>
public sealed record AiSettings(string Provider, string? Model, Uri? Endpoint, string? ApiKey)
{
    public bool IsMock => Provider == "mock";

    // Keeps the key out of logs that print the record.
    public override string ToString() => $"{Provider} ({Model})";

    public static AiSettings Read(IConfiguration configuration)
    {
        string? Value(string key) => configuration[$"AI:{key}"] is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

        var provider = (Value("Provider") ?? "mock").ToLowerInvariant();
        var endpoint = Value("Endpoint") is { } url ? new Uri(url) : null;
        var settings = new AiSettings(provider, Value("Model"), endpoint, Value("ApiKey"));
        if (settings.IsMock) return settings;

        if (provider != "openai")
            throw new InvalidOperationException($"Unknown AI__Provider '{provider}'. Use 'mock' or 'openai'.");
        if (settings.Model is null)
            throw new InvalidOperationException("AI__Model is required when AI__Provider is 'openai'.");
        // Local OpenAI-compatible servers often need no key. The default OpenAI endpoint always does.
        if (settings.ApiKey is null && settings.Endpoint is null)
            throw new InvalidOperationException("AI__ApiKey is required when AI__Provider is 'openai' and no AI__Endpoint is set.");
        return settings;
    }
}

internal static class AssistantRegistration
{
    public static IServiceCollection AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        // Read now, so a wrong configuration stops the application instead of the first chat message.
        var settings = AiSettings.Read(configuration);
        services.AddSingleton(settings);
        services.AddSingleton(_ => settings.IsMock ? new MockChatClient() : CreateOpenAiClient(settings));

        services.AddScoped<IToolset, OrderToolset>();
        services.AddScoped<IToolset, ProductToolset>();
        services.AddScoped<IAssistant, AssistantOrchestrator>();
        return services;
    }

    /// <summary>The only provider-specific code. Another provider needs another IChatClient here and nothing else.</summary>
    private static IChatClient CreateOpenAiClient(AiSettings settings)
    {
        var options = new OpenAIClientOptions();
        if (settings.Endpoint is not null) options.Endpoint = settings.Endpoint;
        return new OpenAIClient(new ApiKeyCredential(settings.ApiKey ?? "not-needed"), options)
            .GetChatClient(settings.Model).AsIChatClient();
    }
}
