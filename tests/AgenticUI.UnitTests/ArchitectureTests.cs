using System.Text.Json;
using AgenticUI.Application;
using AgenticUI.Application.Approvals;
using AgenticUI.Application.Assistant;
using AgenticUI.Infrastructure.Assistant;
using Microsoft.Extensions.Configuration;

namespace AgenticUI.UnitTests;

/// <summary>Keeps the promises the documentation makes about the architecture.</summary>
public class ArchitectureTests
{
    [Fact]
    public void Application_layer_does_not_reference_an_ai_library()
    {
        var references = typeof(IAppDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name!);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.Extensions.AI") || name.StartsWith("OpenAI"));
    }

    [Fact]
    public void Tools_can_only_read_and_propose()
    {
        var toolsets = typeof(IToolset).Assembly.GetTypes().Where(t => t.IsClass && t.IsAssignableTo(typeof(IToolset))).ToList();
        Assert.NotEmpty(toolsets);
        var dependencies = toolsets.SelectMany(t => t.GetConstructors()).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType.Name);
        Assert.All(dependencies, name => Assert.True(name.EndsWith("Queries") || name == nameof(CommandProposals), name));
    }

    [Fact]
    public void Tools_have_a_description_and_a_strict_schema()
    {
        var session = new ToolSession(new ScreenContext("dashboard", null, null, 1), "session");
        var tools = new OrderToolset(null!, null!).CreateTools(session).Concat(new ProductToolset(null!).CreateTools(session)).ToList();

        Assert.Equal(15, tools.Select(t => t.Name).Distinct().Count());
        Assert.All(tools, tool =>
        {
            Assert.NotEmpty(tool.Description);
            Assert.False(tool.JsonSchema.GetProperty("additionalProperties").GetBoolean());
            Assert.NotEqual(JsonValueKind.Undefined, tool.JsonSchema.GetProperty("properties").ValueKind);
        });
    }

    [Fact]
    public void Limits_are_part_of_the_schema_the_model_sees()
    {
        var session = new ToolSession(new ScreenContext("dashboard", null, null, 1), "session");
        var schema = new OrderToolset(null!, null!).CreateTools(session).Single(t => t.Name == "open_order_list").JsonSchema;
        var hours = schema.GetProperty("properties").GetProperty("cancelledWithinHours");
        Assert.Equal(1, hours.GetProperty("minimum").GetInt32());
        Assert.Equal(168, hours.GetProperty("maximum").GetInt32());
    }

    [Theory]
    [InlineData("openai", "m", null, null)]
    [InlineData("openai", null, "key", null)]
    [InlineData("other", "m", "key", null)]
    public void Incomplete_ai_settings_stop_the_application(string provider, string? model, string? key, string? endpoint)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AI:Provider"] = provider, ["AI:Model"] = model, ["AI:ApiKey"] = key, ["AI:Endpoint"] = endpoint
        }).Build();
        Assert.Throws<InvalidOperationException>(() => AiSettings.Read(configuration));
    }

    [Fact]
    public void Api_key_is_not_part_of_the_text_representation() =>
        Assert.DoesNotContain("secret", new AiSettings("openai", "m", null, "secret").ToString());
}
