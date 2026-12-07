using System.Text.Json;
using Microsoft.Extensions.AI;
using MoAI.AI.SubsysGateway;
using Xunit;

namespace MoAI.AI.Core.Tests;

public class SubsysGatewayToolChoiceTests
{
    private static readonly IReadOnlyList<AITool> Tools =
        [AIFunctionFactory.CreateDeclaration("fe_complete_task", "complete", JsonSerializer.SerializeToElement(new { type = "object" }))];

    [Theory]
    [InlineData("\"auto\"", "auto")]
    [InlineData("\"none\"", "none")]
    [InlineData("\"required\"", "required")]
    public void MapsStandardModes(string json, string mode)
    {
        var actual = SubsysGatewayToolChoice.Parse(JsonSerializer.Deserialize<JsonElement>(json), Tools);
        Assert.Equal(mode switch
        {
            "auto" => ChatToolMode.Auto,
            "none" => ChatToolMode.None,
            _ => ChatToolMode.RequireAny,
        }, actual);
    }

    [Fact]
    public void MapsNamedFunction()
    {
        var choice = JsonSerializer.Deserialize<JsonElement>("""{"type":"function","name":"fe_complete_task"}""");
        var actual = Assert.IsType<RequiredChatToolMode>(SubsysGatewayToolChoice.Parse(choice, Tools));
        Assert.Equal("fe_complete_task", actual.RequiredFunctionName);
    }

    [Theory]
    [InlineData("\"invalid\"")]
    [InlineData("""{"type":"function","name":"unknown"}""")]
    [InlineData("{}")]
    [InlineData("false")]
    public void RejectsInvalidConstraints(string json)
        => Assert.Throws<JsonException>(() => SubsysGatewayToolChoice.Parse(JsonSerializer.Deserialize<JsonElement>(json), Tools));

    [Fact]
    public void RequiredWithoutToolsIsInvalid()
        => Assert.Throws<JsonException>(() => SubsysGatewayToolChoice.Parse(JsonSerializer.SerializeToElement("required"), []));

    [Fact]
    public void OmittedChoiceKeepsChannelDefault()
        => Assert.Null(SubsysGatewayToolChoice.Parse(null, Tools));
}
