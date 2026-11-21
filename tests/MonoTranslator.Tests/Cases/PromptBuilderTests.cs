using MonoTranslator.Core.Models;
using MonoTranslator.Core.Translation;

namespace MonoTranslator.Tests.Cases;

internal static class PromptBuilderTests
{
    public static void Run()
    {
        var request = new TranslationRequest("hello world", "en", "ja", "translate");
        var prompt = PromptBuilder.Build(request, PresetCatalog.Default.Find("translate"));
        Assert.Contains("英语", prompt.SystemPrompt);
        Assert.Contains("日语", prompt.SystemPrompt);
        Assert.Contains("如果原文已经是目标语言", prompt.SystemPrompt);
        Assert.Equal("hello world", prompt.UserPrompt);

        var autoRequest = new TranslationRequest("你好", "auto", "en", "polish");
        var autoPrompt = PromptBuilder.Build(autoRequest, PresetCatalog.Default.Find("polish"));
        Assert.Contains("自动检测", autoPrompt.SystemPrompt);
        Assert.Contains("先用你的能力判断原文语言", autoPrompt.SystemPrompt);
        Assert.Contains("当前任务模式（润色）", autoPrompt.SystemPrompt);

        var unknownPreset = PromptBuilder.Build(request, PresetCatalog.Default.Find("nope"));
        Assert.Contains("当前任务模式（直译）", unknownPreset.SystemPrompt);

        var withBraces = PromptBuilder.Build(
            new TranslationRequest("keep {name} and {{var}}", "auto", "zh-CN"),
            PresetCatalog.Default.BuiltInPresets[0]);
        Assert.Contains("{name}", withBraces.UserPrompt);
        Assert.Contains("{{var}}", withBraces.SystemPrompt);
        Assert.NotNull(withBraces.SystemPrompt);

        var formal = PromptBuilder.Build(new TranslationRequest("hi", "en", "zh-CN", Tone: "formal"), null);
        Assert.Contains("正式", formal.SystemPrompt);
        var informal = PromptBuilder.Build(new TranslationRequest("hi", "en", "zh-CN", Tone: "informal"), null);
        Assert.Contains("口语化", informal.SystemPrompt);
        var standard = PromptBuilder.Build(new TranslationRequest("hi", "en", "zh-CN", Tone: "standard"), null);
        Assert.Contains("标准", standard.SystemPrompt);
    }
}
