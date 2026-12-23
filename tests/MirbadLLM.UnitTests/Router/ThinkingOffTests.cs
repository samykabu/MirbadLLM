using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Router;
using MirbadLLM.UnitTests.Router.Fakes;

namespace MirbadLLM.UnitTests.Router;

/// <summary><see cref="ThinkingOffMode"/>: what a request that turns thinking off sends (<see cref="ReasoningEffort.ApplyThinkingOff"/>).</summary>
public sealed class ThinkingOffTests
{
    private static string Apply(string json, ThinkingOffMode mode, RuntimeKind runtime = RuntimeKind.Vllm) =>
        Encoding.UTF8.GetString(ReasoningEffort.ApplyThinkingOff(Encoding.UTF8.GetBytes(json), runtime, mode));

    [Theory]
    [InlineData("""{"model":"m","enable_thinking":false}""", """{"model":"m","reasoning_effort":"low"}""")]
    [InlineData("""{"model":"m","thinking":false}""", """{"model":"m","reasoning_effort":"low"}""")]
    [InlineData("""{"model":"m","chat_template_kwargs":{"enable_thinking":false}}""", """{"model":"m","reasoning_effort":"low"}""")]
    [InlineData("""{"model":"m","chat_template_kwargs":{"thinking":false,"x":1}}""", """{"model":"m","chat_template_kwargs":{"x":1},"reasoning_effort":"low"}""")]
    [InlineData("""{"model":"m","enable_thinking":false,"chat_template_kwargs":{"enable_thinking":false}}""", """{"model":"m","reasoning_effort":"low"}""")]
    public void LowestEffort_ReplacesTheFalseSwitchWithTheLowestEffort(string request, string sent) =>
        Assert.Equal(sent, Apply(request, ThinkingOffMode.LowestEffort));

    [Theory]
    [InlineData("""{"model":"m","enable_thinking":false,"reasoning_effort":"high"}""")]               // names its own effort
    [InlineData("""{"model":"m","chat_template_kwargs":{"enable_thinking":false,"reasoning_effort":"medium"}}""")]
    [InlineData("""{"model":"m","chat_template_kwargs":{"enable_thinking":true}}""")]                // thinking on
    [InlineData("""{"model":"m"}""")]                                                                 // no switch
    [InlineData("not json")]
    public void LowestEffort_LeavesOtherRequestsAlone(string request) =>
        Assert.Equal(request, Apply(request, ThinkingOffMode.LowestEffort));

    [Fact]
    public void Switch_AndRuntimesWithoutATopLevelEffort_PassTheSwitchThrough()
    {
        const string Off = """{"model":"m","chat_template_kwargs":{"enable_thinking":false}}""";
        Assert.Equal(Off, Apply(Off, ThinkingOffMode.Switch));
        Assert.Equal(Off, Apply(Off, ThinkingOffMode.LowestEffort, RuntimeKind.Mlx));
        Assert.Equal(Off, Apply(Off, ThinkingOffMode.LowestEffort, RuntimeKind.TensorFold)); // not known to read reasoning_effort
        Assert.NotEqual(Off, Apply(Off, ThinkingOffMode.LowestEffort, RuntimeKind.Basalt));
    }

    [Fact]
    public void AStoredModelWithoutTheSetting_LoadsAsSwitch_AndWritesNothingNew()
    {
        var model = JsonSerializer.Deserialize<ModelDefinition>("""{"id":"a","servedName":"a","modelPath":"a"}""", JsonSerializerOptions.Web)!;
        Assert.Equal(ThinkingOffMode.Switch, model.ThinkingOff);
        Assert.DoesNotContain("thinkingOff", JsonSerializer.Serialize(model, JsonSerializerOptions.Web), StringComparison.Ordinal);
        Assert.Contains("\"thinkingOff\":\"lowestEffort\"", JsonSerializer.Serialize(model with { ThinkingOff = ThinkingOffMode.LowestEffort }, JsonSerializerOptions.Web), StringComparison.Ordinal);
    }

    // ---- The playground's path (RouterChatClient) ----

    private const string SseBody = """
        data: {"choices":[{"delta":{"content":"ok"},"finish_reason":"stop"}]}

        data: [DONE]

        """;

    private static async Task<string> SentAsync(ChatRequest request)
    {
        var ct = TestContext.Current.CancellationToken;
        var resolver = new FakeModelEndpointResolver();
        var handler = new FakeUpstreamHandler();
        var services = new ServiceCollection();
        services.AddMirbadLLMRouter();
        services.AddSingleton<IModelEndpointResolver>(resolver);
        services.AddHttpClient(RouterExtensions.UpstreamHttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();
        resolver.Set(new ModelEndpoint("chat-1", "chat-model", new Uri("http://upstream/"), ModelState.Ready));
        string body = "";
        handler.Handler = async (message, token) =>
        {
            body = await message.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SseBody, Encoding.UTF8, "text/event-stream") };
        };
        await foreach (var _ in provider.GetRequiredService<IChatClient>().StreamAsync(request, ct))
        {
        }
        return body;
    }

    [Fact]
    public async Task ChatClient_ThinkingOff_SendsTheSwitchOrTheLowestEffort()
    {
        ChatMessage[] hi = [new("user", "hi")];

        string plain = await SentAsync(new ChatRequest("chat-model", hi, EnableThinking: false));
        Assert.Contains("\"enable_thinking\":false", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("reasoning_effort", plain, StringComparison.Ordinal);

        string lowest = await SentAsync(new ChatRequest("chat-model", hi, EnableThinking: false, ThinkingOff: ThinkingOffMode.LowestEffort));
        Assert.DoesNotContain("enable_thinking", lowest, StringComparison.Ordinal);
        Assert.Contains("\"reasoning_effort\":\"low\"", lowest, StringComparison.Ordinal);

        string mlx = await SentAsync(new ChatRequest("chat-model", hi, EnableThinking: false, Runtime: RuntimeKind.Mlx, ThinkingOff: ThinkingOffMode.LowestEffort));
        Assert.Contains("\"enable_thinking\":false", mlx, StringComparison.Ordinal);

        // Thinking on with a chosen effort: the setting does not touch it.
        string on = await SentAsync(new ChatRequest("chat-model", hi, EnableThinking: true, Effort: "high", ThinkingOff: ThinkingOffMode.LowestEffort));
        Assert.Contains("\"enable_thinking\":true", on, StringComparison.Ordinal);
        Assert.Contains("\"reasoning_effort\":\"high\"", on, StringComparison.Ordinal);
    }
}
