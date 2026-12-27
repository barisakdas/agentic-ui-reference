using System.Text.Json;
using System.Text.Json.Serialization;
using AgenticUI.Api;
using AgenticUI.Api.Endpoints;
using AgenticUI.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAgenticUI(builder.Configuration);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
// Malformed input is a client error in every environment, including Development.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapOpenApi();
app.MapCatalogEndpoints();
app.MapAssistantEndpoints();
app.MapCommandEndpoints();
app.MapGet("/health", () => Results.Ok()).ExcludeFromDescription();

await app.Services.InitializeDatabaseAsync();
app.Run();

public partial class Program;
