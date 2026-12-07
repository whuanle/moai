using System.Text.Json;
using Microsoft.Extensions.AI;
using MoAI.AI.SubsysGateway;

using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

var passed = 0;
void Check(string name, Action verify)
{
    verify();
    passed++;
    Console.WriteLine($"PASS {name}");
}
JsonElement Json(string value) => JsonSerializer.Deserialize<JsonElement>(value);
void Reject(string value, IReadOnlyList<AITool> tools)
{
    try
    {
        SubsysGatewayToolChoice.Parse(Json(value), tools);
    }
    catch (JsonException)
    {
        return;
    }

    throw new Exception($"Expected JsonException: {value}");
}
void Assert(bool value)
{
    if (!value) throw new Exception("Assertion failed.");
}

IReadOnlyList<AITool> tools = [AIFunctionFactory.Create(() => "ok", "query_logs")];
Check("omitted team header selects system resources", () =>
    Assert(SubsysGatewayGuards.TryGetTeamId(new HeaderDictionary(), out var teamId) && teamId == 0));
Check("positive team header keeps team resources", () =>
    Assert(SubsysGatewayGuards.TryGetTeamId(new HeaderDictionary { ["X-Moai-Team-Id"] = "42" }, out var teamId) && teamId == 42));
foreach (var invalid in new[] { "", "0", "-1", "invalid", "1,2", "2147483648" })
{
    Check($"explicit invalid team header rejected: {invalid}", () =>
        Assert(!SubsysGatewayGuards.TryGetTeamId(new HeaderDictionary { ["X-Moai-Team-Id"] = invalid }, out _)));
}
Check("omitted choice keeps default", () => Assert(SubsysGatewayToolChoice.Parse(null, tools) is null));
Check("null choice keeps default", () => Assert(SubsysGatewayToolChoice.Parse(Json("null"), tools) is null));
Check("auto preserved", () => Assert(SubsysGatewayToolChoice.Parse(Json("\"auto\""), tools) == ChatToolMode.Auto));
Check("none preserved", () => Assert(SubsysGatewayToolChoice.Parse(Json("\"none\""), tools) == ChatToolMode.None));
Check("required preserved", () => Assert(SubsysGatewayToolChoice.Parse(Json("\"required\""), tools) == ChatToolMode.RequireAny));
Check("named choice preserved", () => Assert(SubsysGatewayToolChoice.Parse(Json("{\"type\":\"function\",\"name\":\"query_logs\"}"), tools) is RequiredChatToolMode mode && mode.RequiredFunctionName == "query_logs"));
Check("required without tools rejected", () => Reject("\"required\"", []));
Check("unknown mode rejected", () => Reject("\"invalid\"", tools));
Check("unknown named tool rejected", () => Reject("{\"type\":\"function\",\"name\":\"unknown\"}", tools));
Check("invalid name rejected", () => Reject("{\"type\":\"function\",\"name\":123}", tools));
Check("invalid object rejected", () => Reject("{}", tools));
Check("scalar choice rejected", () => Reject("123", tools));
Check("GLM 5.3 fast mode lowers mandatory reasoning without unsupported disable flags", () =>
{
    var body = JsonNode.Parse("{\"model\":\"glm-5.3-flash\",\"messages\":[]}")!.AsObject();
    ThinkingDisabledRequestPolicy.ApplyPreference(body);
    Assert(body["thinking"]!["type"]!.GetValue<string>() == "enabled");
    Assert(body["reasoning_effort"]!.GetValue<string>() == "low");
    Assert(!body.ContainsKey("enable_thinking"));
    Assert(body["messages"] is JsonArray);
});
Check("older models retain their fast-mode parameters", () =>
{
    var body = JsonNode.Parse("{\"model\":\"glm-4.7\"}")!.AsObject();
    ThinkingDisabledRequestPolicy.ApplyPreference(body);
    Assert(body["thinking"]!["type"]!.GetValue<string>() == "disabled");
    Assert(body["enable_thinking"]!.GetValue<bool>() == false);
});

Console.WriteLine($"Gateway protocol verification: {passed}/{passed} passed.");
