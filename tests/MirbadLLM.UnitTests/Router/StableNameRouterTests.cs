using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Router;
using MirbadLLM.UnitTests.Orchestration.Fakes;
using MirbadLLM.UnitTests.Router.Fakes;
using FakeModelRuntime = MirbadLLM.UnitTests.Router.Fakes.FakeModelRuntime;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Router;

/// <summary>
/// Stable names through the router: which model of the list takes a request in each mode, what happens when none is
/// Ready, the one retry before the first byte, the "-nothink" form, and the model lists. Model "a" is served as
/// "qwen-a" by the upstream host "a", and so on.
/// </summary>
public sealed class StableNameRouterTests
{
    private const string ChatAnswer =
        """{"id":"c1","object":"chat.completion","choices":[{"index":0,"message":{"role":"assistant","content":"Hello"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StableName Failover(params string[] models) => new() { Name = "home", Models = models };

    private static StableName Balance(StableNameBalancing balancing, bool keep, params string[] models) =>
        new() { Name = "home", Models = models, Mode = StableNameMode.Balance, Balancing = balancing, KeepConversation = keep };

    // ---- Failover ----

    [Fact]
    public async Task Failover_TheFirstReadyModelAnswers_UnderItsOwnName()
    {
        await using var env = await Env.StartAsync([Failover("a", "b", "c")], ("a", ModelState.Stopped), ("b", ModelState.Ready), ("c", ModelState.Ready));

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = Assert.Single(env.Sent);
        Assert.Equal("b", sent.Host);
        Assert.Equal("qwen-b", sent.Model);
        Assert.Equal("qwen-b", Assert.Single(response.Headers.GetValues("X-MirbadLLM-Model")));
        Assert.Equal("qwen-b", Assert.Single(env.Stats.Snapshot()).ServedName); // counted under the real model
    }

    [Fact]
    public async Task Failover_FollowsTheOrderOfTheList_AndTheNameIsNotCaseSensitive()
    {
        await using var env = await Env.StartAsync([Failover("b", "a")], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var response = await env.ChatAsync("HOME");

        Assert.Equal("b", Assert.Single(env.Sent).Host);
    }

    [Fact]
    public async Task ARealModelIsNamedAsBefore_AndCarriesTheHeaderToo()
    {
        await using var env = await Env.StartAsync([Failover("a")], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var response = await env.ChatAsync("qwen-b");

        Assert.Equal("b", Assert.Single(env.Sent).Host);
        Assert.Equal("qwen-b", Assert.Single(response.Headers.GetValues("X-MirbadLLM-Model")));
    }

    [Fact]
    public async Task AModelServedUnderTheSameName_WinsOverTheStableName()
    {
        // Saving refuses this clash; a file edited by hand can still hold it.
        await using var env = await Env.StartAsync([new StableName { Name = "qwen-b", Models = ["a"] }], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var response = await env.ChatAsync("qwen-b");

        Assert.Equal("b", Assert.Single(env.Sent).Host);
    }

    [Fact]
    public async Task AModelPausedByAMaintenanceWindow_IsPassedOver()
    {
        var window = new MaintenanceState("job-1", "benchmark", "a", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5), "node-1", ["a"]);
        await using var env = await Env.StartAsync(
            [Failover("a", "b")], [("a", ModelState.Ready), ("b", ModelState.Ready)], s => s.AddSingleton<IMaintenanceMode>(new PausedModels(window)));

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("b", Assert.Single(env.Sent).Host);
    }

    // ---- Balance ----

    [Fact]
    public async Task Balance_RoundRobin_TakesTheReadyModelsInTurn()
    {
        await using var env = await Env.StartAsync(
            [Balance(StableNameBalancing.RoundRobin, keep: false, "a", "b", "c")], ("a", ModelState.Ready), ("b", ModelState.Stopped), ("c", ModelState.Ready));

        for (int i = 0; i < 4; i++)
        {
            using var response = await env.ChatAsync("home");
        }

        Assert.Equal(["a", "c", "a", "c"], env.Sent.Select(s => s.Host));
    }

    [Fact]
    public async Task Balance_LeastBusy_AvoidsTheModelWithARequestInFlight_AndTiesGoToListOrder()
    {
        await using var env = await Env.StartAsync([Balance(StableNameBalancing.LeastBusy, keep: false, "a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        var release = new TaskCompletionSource();
        env.Respond = async (host, _) =>
        {
            if (host == "a")
            {
                await release.Task;
            }

            return Json(ChatAnswer);
        };

        var held = env.ChatAsync("home"); // both idle: list order sends it to a, where it stays in flight
        await env.WaitForSentAsync(1);
        using var second = await env.ChatAsync("home");
        using var third = await env.ChatAsync("home");
        release.SetResult();
        using var first = await held;
        using var fourth = await env.ChatAsync("home");

        Assert.Equal(["a", "b", "b", "a"], env.Sent.Select(s => s.Host));
    }

    [Fact]
    public async Task Balance_KeepsAConversationOnOneModel_ByItsFirstSystemAndUserMessage()
    {
        await using var env = await Env.StartAsync([Balance(StableNameBalancing.RoundRobin, keep: true, "a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var one = await env.ChatAsync("home", "You are terse.", "hello");
        using var other = await env.ChatAsync("home", "You are terse.", "another start");
        // The same conversation two turns later: same start, more messages after it.
        using var oneAgain = await env.PostAsync("/v1/chat/completions",
            """{"model":"home","messages":[{"role":"system","content":"You are terse."},{"role":"user","content":"hello"},{"role":"assistant","content":"Hi."},{"role":"user","content":"more"}]}""");
        using var oneOnceMore = await env.ChatAsync("home", "You are terse.", "hello");

        Assert.Equal(["a", "b", "a", "a"], env.Sent.Select(s => s.Host));
    }

    [Fact]
    public async Task Balance_AKeptConversationMoves_WhenItsModelIsNoLongerReady()
    {
        await using var env = await Env.StartAsync([Balance(StableNameBalancing.RoundRobin, keep: true, "a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var first = await env.ChatAsync("home", null, "hello");
        env.Set("a", ModelState.Stopped);
        using var second = await env.ChatAsync("home", null, "hello");

        Assert.Equal(["a", "b"], env.Sent.Select(s => s.Host));
    }

    [Fact]
    public async Task Balance_CompletionsAreKeptByTheStartOfThePrompt_AndEmbeddingsNever()
    {
        await using var env = await Env.StartAsync([Balance(StableNameBalancing.RoundRobin, keep: true, "a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        string prompt = new('x', 2000);

        using var c1 = await env.PostAsync("/v1/completions", $$"""{"model":"home","prompt":"{{prompt}} first ending"}""");
        using var c2 = await env.PostAsync("/v1/completions", $$"""{"model":"home","prompt":"{{prompt}} second ending"}""");
        using var e1 = await env.PostAsync("/v1/embeddings", """{"model":"home","input":"same text"}""");
        using var e2 = await env.PostAsync("/v1/embeddings", """{"model":"home","input":"same text"}""");

        Assert.Equal(["a", "a", "b", "a"], env.Sent.Select(s => s.Host));
    }

    // ---- Nothing Ready ----

    [Fact]
    public async Task NothingReady_StartsTheFirstModel_WhenItStartsOnRequest()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Failed));
        env.Registry.Add(Env.Definition("a") with { StartOnRequest = true });
        env.Runtime.StartHandler = (id, _) =>
        {
            env.Set(id, ModelState.Ready);
            return new ModelStatus(id, ModelState.Ready);
        };

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, env.Runtime.StartCallCount);
        Assert.Equal("a", Assert.Single(env.Sent).Host);
    }

    [Fact]
    public async Task NothingReady_WithoutStartOnRequestOnTheFirstModel_Is503NamingTheNameAndItsList()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Failed));
        env.Registry.Add(Env.Definition("b") with { StartOnRequest = true }); // only the first model of the list is started

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("30", Assert.Single(response.Headers.GetValues("Retry-After")));
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var error = document.RootElement.GetProperty("error");
        Assert.Equal("No model behind 'home' is ready: qwen-a (Stopped), qwen-b (Failed).", error.GetProperty("message").GetString());
        Assert.Equal("service_unavailable_error", error.GetProperty("type").GetString());
        Assert.Equal("model_not_ready", error.GetProperty("code").GetString());
        Assert.Equal(0, env.Runtime.StartCallCount);
        Assert.Empty(env.Sent);
    }

    [Fact]
    public async Task NothingReady_TheGlobalStartOnRequestSwitch_CountsForTheFirstModel()
    {
        await using var env = await Env.StartAsync([Failover("a")], [("a", ModelState.Stopped)], options: o => o.AutoStartOnRequest = true);
        env.Runtime.StartHandler = (id, _) =>
        {
            env.Set(id, ModelState.Ready);
            return new ModelStatus(id, ModelState.Ready);
        };

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, env.Runtime.StartCallCount);
    }

    [Fact]
    public async Task AModelDeletedFromTheFleet_IsPassedOver_AndNamedInThe503()
    {
        await using var env = await Env.StartAsync([Failover("gone", "a")], ("a", ModelState.Ready));

        using var answered = await env.ChatAsync("home");
        env.Set("a", ModelState.Stopped);
        using var refused = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);
        Assert.Contains("gone (Deleted), qwen-a (Stopped)", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    // ---- One retry before the first byte ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AModelThatFailsBeforeAnsweringIsReplacedOnce(bool refusesConnection)
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        env.Respond = (host, _) => host != "a" ? Task.FromResult(Json(ChatAnswer))
            : refusesConnection ? throw new HttpRequestException("connection refused")
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("loading") });

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["a", "b"], env.Sent.Select(s => s.Host));
        Assert.Equal(["qwen-a", "qwen-b"], env.Sent.Select(s => s.Model));
        Assert.Equal("qwen-b", Assert.Single(response.Headers.GetValues("X-MirbadLLM-Model")));
        var stats = env.Stats.Snapshot().ToDictionary(s => s.ServedName);
        Assert.Equal(1, stats["qwen-a"].FailedRequests);
        Assert.Equal(0, stats["qwen-b"].FailedRequests);
    }

    [Fact]
    public async Task TheRetryHappensOnce_TheSecondFailureIsTheAnswer()
    {
        await using var env = await Env.StartAsync([Failover("a", "b", "c")], ("a", ModelState.Ready), ("b", ModelState.Ready), ("c", ModelState.Ready));
        env.Respond = (_, _) => throw new HttpRequestException("connection refused");

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("upstream_unavailable", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(["a", "b"], env.Sent.Select(s => s.Host));
    }

    [Fact]
    public async Task WithOneReadyModel_ItsFailureIsTheAnswer()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Stopped));
        env.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("loading") });

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("loading", await response.Content.ReadAsStringAsync(Ct));
        Assert.Single(env.Sent);
    }

    [Fact]
    public async Task AnErrorTheModelAnswered_IsPassedOn_NotRetried()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        env.Respond = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("boom") });

        using var response = await env.ChatAsync("home");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("a", Assert.Single(env.Sent).Host);
    }

    [Fact]
    public async Task AFailureAfterTheAnswerStarted_IsNeverRetried()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        env.Respond = (_, _) =>
        {
            var content = new StreamContent(new BreaksAfterFirstChunk());
            content.Headers.ContentType = new("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        };

        // The client sees a broken answer (an exception or a short body, depending on the host); the point is b.
        await Record.ExceptionAsync(async () =>
        {
            using var response = await env.ChatAsync("home");
            await response.Content.ReadAsStringAsync(Ct);
        });

        Assert.Equal("a", Assert.Single(env.Sent).Host);
    }

    // ---- A change applies to the next request ----

    [Fact]
    public async Task ARequestInFlightStaysOnItsModel_WhenTheListChanges()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));
        var release = new TaskCompletionSource();
        env.Respond = async (host, _) =>
        {
            if (host == "a")
            {
                await release.Task;
            }

            return Json($$"""{"answered_by":"{{host}}"}""");
        };

        var running = env.ChatAsync("home");
        await env.WaitForSentAsync(1);
        env.Names.Current = [Failover("b")];
        using var next = await env.ChatAsync("home");
        release.SetResult();
        using var first = await running;

        Assert.Equal(["a", "b"], env.Sent.Select(s => s.Host));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("\"answered_by\":\"a\"", await first.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChangeOfAModelsState_AppliesToTheNextRequest()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Ready), ("b", ModelState.Ready));

        using var first = await env.ChatAsync("home");
        env.Set("a", ModelState.Failed);
        using var second = await env.ChatAsync("home");
        env.Set("a", ModelState.Ready);
        using var third = await env.ChatAsync("home");

        Assert.Equal(["a", "b", "a"], env.Sent.Select(s => s.Host));
    }

    // ---- "-nothink" ----

    [Fact]
    public async Task NoThinkOnAStableName_ResolvesTheNameFirst_ThenSwitchesThinkingOffOnTheTarget()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Ready));

        using var chat = await env.PostAsync("/v1/chat/completions", """{"model":"home-nothink","messages":[{"role":"user","content":"hi"}],"chat_template_kwargs":{"other":1}}""");
        using var completion = await env.PostAsync("/v1/completions", """{"model":"home-nothink","prompt":"hi"}""");

        Assert.Equal(HttpStatusCode.OK, chat.StatusCode);
        var sent = env.Sent.ToArray();
        using var chatBody = JsonDocument.Parse(sent[0].Body);
        Assert.Equal("qwen-b", chatBody.RootElement.GetProperty("model").GetString());
        Assert.False(chatBody.RootElement.GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean());
        Assert.Equal(1, chatBody.RootElement.GetProperty("chat_template_kwargs").GetProperty("other").GetInt32());
        using var completionBody = JsonDocument.Parse(sent[1].Body);
        Assert.Equal("qwen-b", completionBody.RootElement.GetProperty("model").GetString());
        Assert.False(completionBody.RootElement.TryGetProperty("chat_template_kwargs", out _));
    }

    [Fact]
    public async Task APlainStableName_LeavesThinkingAlone()
    {
        await using var env = await Env.StartAsync([Failover("a")], ("a", ModelState.Ready));

        using var response = await env.ChatAsync("home");

        using var body = JsonDocument.Parse(Assert.Single(env.Sent).Body);
        Assert.False(body.RootElement.TryGetProperty("chat_template_kwargs", out _));
        Assert.Equal("hi", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    // ---- The lists ----

    [Fact]
    public async Task V1Models_KeepsEveryRealModel_AndAddsEachStableName_Marked()
    {
        await using var env = await Env.StartAsync(
            [Failover("a", "b"), new StableName { Name = "spread", Models = ["b"], Mode = StableNameMode.Balance }], ("a", ModelState.Stopped), ("b", ModelState.Ready));

        using var response = await env.Client.GetAsync(new Uri("/v1/models", UriKind.Relative), Ct);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var data = document.RootElement.GetProperty("data").EnumerateArray().ToArray();

        Assert.Equal("list", document.RootElement.GetProperty("object").GetString());
        Assert.Equal(["qwen-b", "home", "spread"], data.Select(e => e.GetProperty("id").GetString()));
        Assert.All(data, e => Assert.Equal("model", e.GetProperty("object").GetString()));
        Assert.False(data[0].TryGetProperty("stable_name", out _));
        var home = data[1].GetProperty("stable_name");
        Assert.Equal("failover", home.GetProperty("mode").GetString());
        Assert.Equal(["qwen-a", "qwen-b"], home.GetProperty("models").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal("balance", data[2].GetProperty("stable_name").GetProperty("mode").GetString());
        // It describes the model that answers now (b), as a client choosing by capability expects.
        Assert.Equal(data[0].GetProperty("max_model_len").GetInt32(), data[1].GetProperty("max_model_len").GetInt32());
    }

    [Fact]
    public async Task V1Models_ListsAStableName_EvenWhenNothingBehindItIsReady()
    {
        await using var env = await Env.StartAsync([Failover("a")], ("a", ModelState.Stopped));

        using var response = await env.Client.GetAsync(new Uri("/v1/models", UriKind.Relative), Ct);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));

        Assert.Equal("home", Assert.Single(document.RootElement.GetProperty("data").EnumerateArray()).GetProperty("id").GetString());
    }

    [Fact]
    public async Task OllamaTags_ListTheStableName_WithTheModelBehindItAsParent_AndPsDoesNot()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Ready));

        using var tags = JsonDocument.Parse(await env.Client.GetStringAsync(new Uri("/api/tags", UriKind.Relative), Ct));
        using var ps = JsonDocument.Parse(await env.Client.GetStringAsync(new Uri("/api/ps", UriKind.Relative), Ct));

        var models = tags.RootElement.GetProperty("models").EnumerateArray().ToArray();
        Assert.Equal(["qwen-b", "home"], models.Select(m => m.GetProperty("name").GetString()));
        Assert.Equal("", models[0].GetProperty("details").GetProperty("parent_model").GetString());
        Assert.Equal("qwen-b", models[1].GetProperty("details").GetProperty("parent_model").GetString());
        Assert.Equal("qwen-b", Assert.Single(ps.RootElement.GetProperty("models").EnumerateArray()).GetProperty("name").GetString());
    }

    // ---- The Ollama API ----

    [Fact]
    public async Task OllamaChat_ResolvesTheStableName_WithOllamasLatestTag()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Ready));

        using var response = await env.PostAsync("/api/chat", """{"model":"home:latest","stream":false,"messages":[{"role":"user","content":"hi"}]}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = Assert.Single(env.Sent);
        Assert.Equal(("b", "/v1/chat/completions", "qwen-b"), (sent.Host, sent.Path, sent.Model));
        using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("Hello", answer.RootElement.GetProperty("message").GetProperty("content").GetString());
        Assert.Equal("qwen-b", Assert.Single(response.Headers.GetValues("X-MirbadLLM-Model")));
    }

    [Fact]
    public async Task OllamaEmbed_AndGenerate_ResolveTheStableName()
    {
        await using var env = await Env.StartAsync([Failover("a")], ("a", ModelState.Ready));
        env.Respond = (_, request) => Task.FromResult(Json(request.RequestUri!.AbsolutePath.EndsWith("embeddings", StringComparison.Ordinal)
            ? """{"object":"list","data":[{"object":"embedding","index":0,"embedding":[0.5,0.5]}],"model":"qwen-a","usage":{"prompt_tokens":1,"total_tokens":1}}"""
            : ChatAnswer));

        using var embed = await env.PostAsync("/api/embed", """{"model":"home","input":"text"}""");
        using var generate = await env.PostAsync("/api/generate", """{"model":"home","prompt":"hi","stream":false}""");

        Assert.Equal(HttpStatusCode.OK, embed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, generate.StatusCode);
        Assert.All(env.Sent, s => Assert.Equal("qwen-a", s.Model));
    }

    [Fact]
    public async Task OllamaShow_AndALoadRequest_DescribeTheModelBehindTheStableName()
    {
        await using var env = await Env.StartAsync([Failover("a", "b")], ("a", ModelState.Stopped), ("b", ModelState.Ready));

        using var show = await env.PostAsync("/api/show", """{"model":"home:latest"}""");
        using var load = await env.PostAsync("/api/generate", """{"model":"home"}""");

        Assert.Equal(HttpStatusCode.OK, show.StatusCode);
        Assert.Contains("\"capabilities\"", await show.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, load.StatusCode);
        Assert.Contains("\"done_reason\":\"load\"", await load.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Empty(env.Sent);
    }

    // ---- The picking rules alone (StableNameRouter.Pick) ----

    private static StableNameView View(StableName name, bool startsFirst, params (string Id, bool Ready)[] models) => new(
        name,
        [.. models.Select(m => new StableNameTarget(m.Id, new ModelEndpoint(m.Id, "qwen-" + m.Id, new Uri($"http://{m.Id}/"), m.Ready ? ModelState.Ready : ModelState.Stopped), m.Ready))],
        startsFirst);

    [Fact]
    public void Pick_KeepConversationOff_PlacesEveryRequestOnItsOwn()
    {
        using var router = new StableNameRouter(new RouterStats());
        var view = View(Balance(StableNameBalancing.RoundRobin, keep: false, "a", "b"), false, ("a", true), ("b", true));

        Assert.Equal(["a", "b", "a"], Enumerable.Range(0, 3).Select(_ => router.Pick(view, "same")!.ModelId));
    }

    [Fact]
    public void Pick_AKeptConversation_StaysWhereItMoved_WhenItsFirstModelComesBack()
    {
        using var router = new StableNameRouter(new RouterStats());
        var name = Balance(StableNameBalancing.RoundRobin, keep: true, "a", "b");

        Assert.Equal("a", router.Pick(View(name, false, ("a", true), ("b", true)), "c1")!.ModelId);
        Assert.Equal("b", router.Pick(View(name, false, ("a", false), ("b", true)), "c1")!.ModelId);
        Assert.Equal("b", router.Pick(View(name, false, ("a", true), ("b", true)), "c1")!.ModelId);
    }

    [Fact]
    public void Pick_LeastBusy_CountsRequestsInFlightAndWaiting()
    {
        var stats = new RouterStats();
        using var router = new StableNameRouter(stats);
        var view = View(Balance(StableNameBalancing.LeastBusy, keep: false, "a", "b", "c"), false, ("a", true), ("b", true), ("c", true));

        Assert.Equal("a", router.Pick(view)!.ModelId); // all idle: list order
        stats.RequestStarted("qwen-a");
        using var waiting = stats.BeginWaiting("qwen-b");
        Assert.Equal("c", router.Pick(view)!.ModelId);
        stats.RequestStarted("qwen-c");
        stats.RequestStarted("qwen-c");
        Assert.Equal("a", router.Pick(view)!.ModelId); // a and b have one each: list order
    }

    [Fact]
    public void Pick_Excluding_TakesTheNextAbleModel_InBothModes()
    {
        using var router = new StableNameRouter(new RouterStats());
        var models = new[] { ("a", true), ("b", false), ("c", true) };

        Assert.Equal("c", router.Pick(View(Failover("a", "b", "c"), false, models), exclude: "a")!.ModelId);
        Assert.Equal("c", router.Pick(View(Balance(StableNameBalancing.LeastBusy, keep: true, "a", "b", "c"), false, models), "c1", exclude: "a")!.ModelId);
        Assert.Null(router.Pick(View(Failover("a", "b"), true, ("a", true), ("b", false)), exclude: "a"));
    }

    [Fact]
    public void Pick_NothingAble_IsTheFirstModelOnlyWhenARequestStartsIt()
    {
        using var router = new StableNameRouter(new RouterStats());
        var name = Balance(StableNameBalancing.RoundRobin, keep: true, "a", "b");

        Assert.Equal("a", router.Pick(View(name, startsFirst: true, ("a", false), ("b", false)))!.ModelId);
        Assert.Null(router.Pick(View(name, startsFirst: false, ("a", false), ("b", false))));
    }

    [Fact]
    public void Describe_SaysWhichModelAnswersNowAndWhy()
    {
        var failover = Failover("a", "b");
        var balance = Balance(StableNameBalancing.LeastBusy, keep: true, "a", "b");

        Assert.Equal("qwen-b: first Ready", View(failover, false, ("a", false), ("b", true)).Describe());
        Assert.Equal("balancing over 2 Ready: qwen-a, qwen-b", View(balance, false, ("a", true), ("b", true)).Describe());
        Assert.Equal("qwen-b: the only one Ready", View(balance, false, ("a", false), ("b", true)).Describe());
        Assert.Equal("Nothing Ready: a request starts qwen-a", View(failover, true, ("a", false), ("b", false)).Describe());
        Assert.Equal("Nothing Ready: requests get 503", View(failover, false, ("a", false), ("b", false)).Describe());
    }

    [Fact]
    public void ConversationKey_IsTheStartOfTheConversation_OnChatAndCompletionsOnly()
    {
        static string? Key(string path, string json) => StableNameRouter.ConversationKey(path, Encoding.UTF8.GetBytes(json));
        const string Start = """{"role":"system","content":"S"},{"role":"user","content":"U"}""";

        string? key = Key("chat/completions", $$"""{"messages":[{{Start}}]}""");
        Assert.NotNull(key);
        Assert.Equal(key, Key("chat/completions", $$"""{"messages":[{{Start}},{"role":"assistant","content":"A"},{"role":"user","content":"U2"}],"temperature":1}"""));
        Assert.NotEqual(key, Key("chat/completions", """{"messages":[{"role":"system","content":"S"},{"role":"user","content":"other"}]}"""));
        Assert.NotEqual(key, Key("chat/completions", """{"messages":[{"role":"system","content":"other"},{"role":"user","content":"U"}]}"""));
        Assert.Null(Key("chat/completions", """{"messages":[]}"""));
        Assert.Null(Key("chat/completions", "not json"));

        Assert.Equal(Key("completions", $$"""{"prompt":"{{new string('p', 2000)}}A"}"""), Key("completions", $$"""{"prompt":"{{new string('p', 2000)}}B"}"""));
        Assert.NotEqual(Key("completions", """{"prompt":"one"}"""), Key("completions", """{"prompt":"two"}"""));
        Assert.Null(Key("embeddings", """{"input":"text"}"""));
    }

    // ---- Helpers ----

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class Names(IReadOnlyList<StableName> names) : IStableNames
    {
        public IReadOnlyList<StableName> Current { get; set; } = names;

        public IReadOnlyList<StableName> List() => Current;
    }

    /// <summary>A node-scoped window that pauses the model ids it lists.</summary>
    private sealed class PausedModels(MaintenanceState window) : IMaintenanceMode
    {
        public MaintenanceState? Current => window;

        public MaintenanceState? ForModel(string modelId) => window.PausedModelIds!.Contains(modelId) ? window : null;
    }

    private sealed class BreaksAfterFirstChunk : MemoryStream
    {
        private bool _sent;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent)
            {
                throw new IOException("The upstream connection broke.");
            }

            _sent = true;
            byte[] chunk = Encoding.UTF8.GetBytes("data: {\"first\":true}\n\n");
            chunk.CopyTo(buffer);
            return ValueTask.FromResult(chunk.Length);
        }
    }

    private sealed record SentRequest(string Host, string Path, string Body)
    {
        public string? Model => JsonDocument.Parse(Body).RootElement.GetProperty("model").GetString();
    }

    private sealed class Env : IAsyncDisposable
    {
        private readonly FakeModelEndpointResolver _resolver = new();

        public FakeModelRuntime Runtime { get; } = new();

        public FakeModelRegistry Registry { get; } = new();

        public Names Names { get; private set; } = null!;

        public ConcurrentQueue<SentRequest> Sent { get; } = new();

        /// <summary>The upstream's answer by host; default: a chat completion.</summary>
        public Func<string, HttpRequestMessage, Task<HttpResponseMessage>> Respond { get; set; } = (_, _) => Task.FromResult(Json(ChatAnswer));

        public WebApplication App { get; private set; } = null!;

        public HttpClient Client { get; private set; } = null!;

        public RouterStats Stats => App.Services.GetRequiredService<RouterStats>();

        public static Task<Env> StartAsync(StableName[] names, params (string Id, ModelState State)[] models) => StartAsync(names, models, null);

        public static async Task<Env> StartAsync(
            StableName[] names, (string Id, ModelState State)[] models, Action<IServiceCollection>? services = null, Action<MirbadLLMOptions>? options = null)
        {
            var env = new Env { Names = new Names(names) };
            foreach (var (id, state) in models)
            {
                env.Registry.Add(Env.Definition(id));
                env.Set(id, state);
            }

            var upstream = new FakeUpstreamHandler
            {
                Handler = async (request, ct) =>
                {
                    string body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
                    env.Sent.Enqueue(new SentRequest(request.RequestUri!.Host, request.RequestUri.AbsolutePath, body));
                    return await env.Respond(request.RequestUri.Host, request);
                },
            };
            env.App = await RouterHostFactory.CreateAsync(env._resolver, env.Runtime, options, s =>
            {
                RouterProxyTests.ConfigureUpstream(s, upstream);
                s.AddSingleton<IModelRegistry>(env.Registry);
                s.AddSingleton<IStableNames>(env.Names);
                services?.Invoke(s);
            });
            env.Client = env.App.GetTestClient();
            return env;
        }

        public static ModelDefinition Definition(string id) => new() { Id = id, ServedName = "qwen-" + id, ModelPath = id };

        public void Set(string id, ModelState state) => _resolver.Set(new ModelEndpoint(id, "qwen-" + id, new Uri($"http://{id}/"), state));

        public Task<HttpResponseMessage> PostAsync(string path, string json) =>
            Client.PostAsync(new Uri(path, UriKind.Relative), new StringContent(json, Encoding.UTF8, "application/json"), Ct);

        public Task<HttpResponseMessage> ChatAsync(string model, string? system = null, string user = "hi")
        {
            var messages = new List<object>();
            if (system is not null)
            {
                messages.Add(new { role = "system", content = system });
            }

            messages.Add(new { role = "user", content = user });
            return PostAsync("/v1/chat/completions", JsonSerializer.Serialize(new { model, messages }));
        }

        public async Task WaitForSentAsync(int count)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            while (Sent.Count < count)
            {
                Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for request {count} to reach its model.");
                await Task.Delay(10, Ct);
            }
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }
}
