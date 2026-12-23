using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Audit;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Multinode;
using MirbadLLM.UnitTests.Multinode.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Phase 8, runtime package: a model whose image tag now names another image than its recipe refresh pinned
/// (<see cref="ModelStatus.ImageChanged"/>). The attention list names it with its next step, and "Refresh the recipe image"
/// is the MCP tool's call (<see cref="MoveService.RefreshRecipeImageAsync"/>) behind its confirmation, over a real master and
/// fake agents (<see cref="MoveCluster"/>), with the MCP tool's audit line.
/// </summary>
public sealed class ImageChangedTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private const string Pinned = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Current = "sha256:fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    // ------------------------------------------------------------------ the attention list

    [Fact]
    public void AChangedImage_IsItsOwnAttentionItem_WithTheNextStep_BesideAFailure()
    {
        var model = new ModelDefinition { Id = "m1", ServedName = "Model One", ModelPath = "m1", Placement = new ModelPlacement("pc") };
        var change = new ImageChange(Pinned, Current);
        var snapshot = new LiveSnapshot(Now, LiveNeeds.Models | LiveNeeds.Statuses, [model],
            new Dictionary<string, ModelStatus> { ["m1"] = new("m1", ModelState.Failed, Error: "boom") { ImageChanged = change } }, null,
            new Dictionary<string, ModelKpis>(), null, null, null);

        var status = FleetStatus.Build(snapshot, [], [], null);

        // A failed model with a changed image is two items, each with its own way out; the image one comes after the models.
        Assert.Equal([AttentionKind.Model, AttentionKind.Image], status.Attention.Select(a => a.Kind));
        var item = Assert.Single(status.AttentionOf(AttentionKind.Image));
        Assert.Equal(("m1", "Model One", "Image changed", "pc"), (item.Id, item.Name, item.Reason, item.NodeId));
        Assert.Equal("Pinned sha256:0123456789ab…, now sha256:fedcba987654…. A start is refused until the recipe image is refreshed.", item.Detail);
        Assert.Equal(Tone.Busy, AttentionWords.ToneOf(item));
        Assert.Equal("Model One needs its recipe image refreshed", AttentionWords.Sentence(item));
        var action = Assert.Single(AttentionWords.Actions(item));
        Assert.Equal(("Refresh the recipe image", ObjectLinks.Model("m1")), (action.Label, action.Href));
        Assert.Equal(2, status.AttentionCount);
    }

    [Fact]
    public void ShortId_KeepsTwelveHexDigits_AndLeavesAShortIdWhole()
    {
        Assert.Equal("sha256:0123456789ab…", ImageChangeWords.ShortId(Pinned));
        Assert.Equal("sha256:abc", ImageChangeWords.ShortId("sha256:abc"));
        Assert.Equal("0123456789ab…", ImageChangeWords.ShortId("0123456789abcdef"));
    }

    // ------------------------------------------------------------------ Refresh the recipe image

    [Fact]
    public async Task Refresh_AsksFirst_ThenSendsTheMcpCall_AuditsIt_AndReportsTheEndAndThePin()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        var placed = recipe.Model with
        {
            InstallRecipeId = recipe.Id,
            Placement = new ModelPlacement(MoveCluster.Target),
            Container = recipe.Model.Container! with { PinnedImageId = Pinned },
        };
        await using var cluster = await MoveCluster.StartAsync(WithTensorFold, WithTensorFold, [], placed);
        cluster.Pc.AddImage(recipe.LocalImage!);
        await using var master = await cluster.StartMasterAsync();
        var runner = master.Get<AgentOperationRunner>();
        var audit = new ListAuditLog();
        using var ctx = Context(master, audit);
        ImageChangedCallout.PollEvery = TimeSpan.FromMilliseconds(100);

        var cut = ctx.Render<ImageChangedCallout>(p => p
            .Add(x => x.Model, placed).Add(x => x.Change, new ImageChange(Pinned, Current)));

        // The start refusal's own words, and nothing sent on load.
        string refusal = cut.Find("[data-testid=image-changed-refusal]").TextContent;
        Assert.Contains($"its image {recipe.LocalImage} changed on node '{MoveCluster.Target}'", refusal, StringComparison.Ordinal);
        Assert.EndsWith("Refresh the recipe image, or pin the new one.", refusal, StringComparison.Ordinal);
        Assert.Empty(await runner.ListOpenReferencesAsync(Ct));

        // Opened and closed: nothing changes.
        var button = cut.Find("[data-testid=image-changed-refresh]");
        Assert.Equal("dialog", button.GetAttribute("aria-haspopup"));
        button.Click();
        Assert.Equal("true", cut.Find("[data-testid=image-refresh-dialog]").GetAttribute("data-open"));
        Assert.Contains("pins the new image", cut.Find("[data-testid=image-refresh-consequence]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=image-refresh-dialog-close]").Click();
        Assert.Equal("false", cut.Find("[data-testid=image-refresh-dialog]").GetAttribute("data-open"));
        Assert.Empty(await runner.ListOpenReferencesAsync(Ct));
        Assert.Empty(audit.Records);

        cut.Find("[data-testid=image-changed-refresh]").Click();
        cut.Find("[data-testid=confirm-image-refresh]").Click();

        cut.WaitForAssertion(() => Assert.Contains($"{recipe.LocalImage} refreshed on {MoveCluster.Target} and pinned.",
            cut.Find("[data-testid=image-refresh-result]").TextContent, StringComparison.Ordinal), Wait);
        var line = Assert.Single(audit.Records);
        Assert.Equal(("agent." + OperationKinds.ImagePull, placed.Id, MoveCluster.Target, AuditResults.Accepted),
            (line.Action, line.ModelId, line.NodeId, line.Result));
        Assert.StartsWith("admin:", line.Actor, StringComparison.Ordinal);
        Assert.StartsWith("Console recipe image refresh ", line.Detail, StringComparison.Ordinal);
        string operationId = line.Detail!["Console recipe image refresh ".Length..].Split(' ')[0];
        var reference = await runner.GetReferenceAsync(operationId, Ct);
        Assert.Equal(line.Actor, AuditOwners.ActorOf(reference?.Owner)); // the operator, as the MCP tool records it
        Assert.Contains($"Refresh of {recipe.LocalImage} sent to {MoveCluster.Target}.", ctx.Services.GetRequiredService<Toasts>().Entries.Select(t => t.Outcome.Text));

        // The refresh pinned the image it built; the model kept its state (stopped, same placement).
        var tag = (await master.Client(MoveCluster.Target).ListImagesAsync(Ct)).Single(i => i.Ref == recipe.LocalImage);
        var stored = (await master.Models.GetAsync(placed.Id, Ct))!;
        Assert.Equal((tag.Id, MoveCluster.Target), (stored.Container!.PinnedImageId, stored.Placement?.NodeId));
        Assert.Null(await master.Client(MoveCluster.Target).GetRuntimeAsync(placed.Id, Ct));
    }

    [Fact]
    public async Task Refresh_OfAModelNotFromARecipe_IsRefusedInTheDialog_AndNothingIsAudited()
    {
        var model = MoveCluster.Model("plain", "plain-weights") with { Container = new ContainerRuntimeSettings { Image = "vllm:x", PinnedImageId = Pinned } };
        await using var cluster = await MoveCluster.StartAsync(WithTensorFold, WithTensorFold, [], model);
        await using var master = await cluster.StartMasterAsync();
        var audit = new ListAuditLog();
        using var ctx = Context(master, audit);

        var cut = ctx.Render<ImageChangedCallout>(p => p
            .Add(x => x.Model, model).Add(x => x.Change, new ImageChange(Pinned, Current)));
        cut.Find("[data-testid=image-changed-refresh]").Click();
        cut.Find("[data-testid=confirm-image-refresh]").Click();

        cut.WaitForAssertion(() => Assert.Equal("The recipe image was not refreshed: Model 'plain' was not installed from a recipe.",
            cut.Find("[data-testid=image-refresh-dialog-refusal]").TextContent.Trim()), Wait);
        Assert.Equal("true", cut.Find("[data-testid=image-refresh-dialog]").GetAttribute("data-open"));
        Assert.Empty(audit.Records);
        Assert.Empty(cut.FindAll("[data-testid=image-refresh-result]"));
    }

    [Fact]
    public void NoChange_DrawsNothing()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<ImageChangedCallout>(p => p
            .Add(x => x.Model, new ModelDefinition { Id = "m", ServedName = "m", ModelPath = "m" }));

        Assert.Empty(cut.FindAll("[data-testid=image-changed]"));
        Assert.Empty(cut.FindAll("[data-testid=image-refresh-result]"));
    }

    [Fact]
    public async Task LeavingThePage_CancelsAndDisposesTheTokenSource()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<ImageChangedCallout>(p => p
            .Add(x => x.Model, new ModelDefinition { Id = "m", ServedName = "m", ModelPath = "m" }).Add(x => x.Change, new ImageChange(Pinned, Current)));
        var source = (CancellationTokenSource)typeof(ImageChangedCallout)
            .GetField("_gone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(cut.Instance)!;

        await ctx.DisposeComponentsAsync();

        Assert.True(source.IsCancellationRequested);
        Assert.Throws<ObjectDisposedException>(() => source.Token);
    }

    private static FakeAgentOptions WithTensorFold(FakeAgentOptions o) => o with
    {
        Features = [.. o.Features, AgentFeatures.DownloadsHfNative, .. AgentFeatures.RecipeBuilds],
        ExtraRuntimes = [new RuntimeCapability { Kind = RuntimeKind.TensorFold, Delivery = LaunchDelivery.Container, Available = true }],
    };

    /// <summary>A bUnit context over the master's own services, with a signed-in admin and a recording audit log.</summary>
    private static BunitContext Context(MoveMaster master, IAuditLog audit)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin");
        auth.SetClaims([.. TestAdmin.User.Claims]);
        ctx.Services.AddSingleton(master.Moves);
        ctx.Services.AddSingleton(audit);
        ctx.Services.AddSingleton(TimeProvider.System);
        ctx.Services.AddScoped(_ => new Toasts { Lifetime = TimeSpan.FromHours(1) }); // read after the refresh ends
        return ctx;
    }

    private sealed class ListAuditLog : IAuditLog
    {
        public List<AuditRecord> Records { get; } = [];

        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            lock (Records)
            {
                Records.Add(record);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AuditRecord>>([.. Records]);
    }
}
