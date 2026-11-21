using MonoTranslator.Core.Translation;

namespace MonoTranslator.Tests.Cases;

internal static class SseParserTests
{
    public static void Run()
    {
        var lines = new[]
        {
            ": keep-alive",
            "",
            "data: {\"choices\":[{\"delta\":{\"content\":\"你\"}}]}",
            "data: {\"choices\":[{\"delta\":{\"content\":\"好\"}}]}",
            "data: [DONE]"
        };

        var events = SseParser.Parse(lines).ToList();
        Assert.Equal(3, events.Count);
        Assert.True(events[0].IsDone == false && events[1].IsDone == false && events[2].IsDone);
        Assert.Equal("你", SseParser.ExtractDeltaContent(events[0].Data));
        Assert.Equal("好", SseParser.ExtractDeltaContent(events[1].Data));

        var nonStream = "{\"choices\":[{\"message\":{\"content\":\"整段译文\"}}]}";
        Assert.Equal("整段译文", SseParser.ExtractDeltaContent(nonStream));

        var error = "{\"error\":{\"code\":\"invalid_api_key\",\"message\":\"bad key\"}}";
        Assert.Contains("invalid_api_key", SseParser.ExtractErrorMessage(error));
        Assert.True(SseParser.ExtractErrorMessage("not-json") is null);
    }
}
