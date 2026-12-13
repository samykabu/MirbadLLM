using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Models list on a fleet of several nodes (option C's screen "serve"): the room for a new model, what a row says
/// about a node that is not serving, a model on no node or on a node the master does not know, a crash, and the
/// states that name what hides the rows or what was not read.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    private static string Words(IRenderedComponent<Models> cut, string testId) =>
        string.Join(' ', cut.Find($"[data-testid={testId}]").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Models_FreeForANewModel_IsTheMostRoomOneNodeHas_AfterItsReserve()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            var cut = ctx.Render<Models>();

            // dgx (unified): 80.5 GiB available less its 8 GiB reserve. pc's freest GPU has 15 less 2: smaller.
            Assert.Equal(("72.5", "GiB", "on dgx, after its reserve"),
                (Words(cut, "models-kpi-free-value"), Words(cut, "models-kpi-free-unit"), Words(cut, "models-kpi-free-detail")));
        }

        // With dgx nearly full the most room is one GPU of the discrete node, named with its index.
        var registry = new ListOnlyNodeRegistry(
            Record("dgx", "DGX Spark"),
            Record("pc", "Office PC", reserve: 4, gpuReserves: new Dictionary<string, double> { ["GPU-a"] = 1, ["GPU-b"] = 2 }));
        using var tight = Context([Model("qwen", "dgx")], cache: new FakeNodeStatusCache(Dgx(available: 12), Pc()), registry: registry);

        var tightCut = tight.Render<Models>();

        Assert.Equal(("13.0", "on pc GPU 1, after its reserve"), (Words(tightCut, "models-kpi-free-value"), Words(tightCut, "models-kpi-free-detail")));
    }

    [Fact]
    public void Models_FreeForANewModel_SaysSo_WhenNoNodeSentAMemoryReading()
    {
        using var ctx = Context([Model("qwen", null)]);

        var cut = ctx.Render<Models>();

        Assert.Equal(("—", "no node sent a memory reading"), (Words(cut, "models-kpi-free-value"), Words(cut, "models-kpi-free-detail")));
    }

    [Fact]
    public void Models_ARowSaysWhenItsNodeIsNotServing_HasNoNode_OrIsOnANodeTheMasterDoesNotKnow()
    {
        var models = new[] { Model("qwen", "dgx"), Model("coder", "pc"), Model("orphan", null), Model("lost", "ghost") };
        var (ctx, _, _) = TwoNodes(pc: Pc(NodeState.Offline), models: models);
        using (ctx)
        {
            var cut = ctx.Render<Models>();

            // The node's state word is under the node while it is not Online; an Online node has none.
            var offline = cut.Find("[data-testid=models-node-state-coder]");
            Assert.Equal("Offline", offline.TextContent);
            Assert.Contains("c-bad-t", offline.ClassName, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=models-node-state-qwen]"));

            // On no node: it cannot start, so the row offers the step that comes first.
            Assert.Contains("not placed", Words(cut, "models-row-orphan"), StringComparison.Ordinal);
            Assert.Equal(ObjectLinks.ModelPlacement("orphan"), cut.Find("[data-testid=place-orphan]").GetAttribute("href"));
            Assert.Empty(cut.FindAll("[data-testid=start-orphan]"));

            // On a node that was removed: said in words, with Move in place of Start.
            Assert.Contains("the master has no such node", Words(cut, "models-node-lost"), StringComparison.Ordinal);
            Assert.Contains("cannot start there", Words(cut, "models-row-lost"), StringComparison.Ordinal);
            Assert.Equal(ObjectLinks.ModelPlacement("lost"), cut.Find("[data-testid=move-lost]").GetAttribute("href"));
            Assert.Empty(cut.FindAll("[data-testid=start-lost]"));
        }
    }

    [Fact]
    public void Models_NoMatch_NamesTheNodeAndTheTag_AndEachButtonClearsOneOfThem()
    {
        var models = new[] { Model("seer", "dgx", tags: [ModelTags.Vision]), Model("plain", "pc") };
        var (ctx, _, _) = TwoNodes(models: models);
        using (ctx)
        {
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models?node=pc&tags=vision");

            var cut = ctx.Render<Models>();

            Assert.Contains($"Nothing matches the filters on pc with the tag {ModelTags.Label(ModelTags.Vision)}. The filters hide 2 models.",
                Words(cut, "models-filter-empty"), StringComparison.Ordinal);
            Assert.Equal("Showing 0 of 2", Words(cut, "models-showing"));
            Assert.Empty(cut.FindAll("[data-testid=models-clear-find]")); // nothing typed, so nothing to clear

            cut.ClickAt("[data-testid=models-clear-node]");
            Assert.Equal(["seer"], RowIds(cut));
            ctx.JSInterop.VerifyFocusAsyncInvoke(); // the button went away with its filter: the find box has the focus

            cut.ClickAt("[data-testid=models-node-filter-pc]");
            cut.ClickAt("[data-testid=models-clear-tags]");
            Assert.Equal(["plain"], RowIds(cut));
        }
    }

    [Fact]
    public void Models_WhenTheNodeListWasNotRead_SaysSoInPlainWords_AndKeepsTheModels()
    {
        using var ctx = Context([Model("qwen", "dgx")], cache: new FakeNodeStatusCache(Dgx()), registry: new UnreadableNodeRegistry());

        var cut = ctx.Render<Models>();

        Assert.Contains("The node list was not read", Words(cut, "models-nodes-error"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=models-nodes-read-again]"));
        Assert.DoesNotContain("secret", cut.Markup, StringComparison.Ordinal); // never the exception's text
        Assert.Equal(["qwen"], RowIds(cut));
    }

    [Fact]
    public void Models_ACrash_IsSaidUnderTheState_WhileItStartsAgain_AndOnceItGaveUp()
    {
        var recovery = new ModelRecoveryState(Options.Create(new MirbadLLMOptions { DataPath = string.Empty, CrashRestartLimit = 2 }));
        recovery.RecordCrash("dgx", "again", "boom");
        recovery.RecordCrash("dgx", "gone", "boom");
        recovery.RecordCrash("dgx", "gone", "boom");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("again", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-7)));
        runtime.SetStatus(new ModelStatus("gone", ModelState.Failed, Error: "Cause: boom"));
        using var ctx = Context([Model("again", "dgx"), Model("gone", "dgx")], runtime);
        ctx.Services.AddSingleton(recovery);

        var cut = ctx.Render<Models>();

        // The product's two sentences (UiFormat.CrashNote), in the line under the state.
        Assert.Equal(UiFormat.CrashNote(recovery.CrashRestartOf("again")!)!.TrimEnd('.'), Words(cut, "crash-again"), ignoreCase: true);
        Assert.Contains("restarting", Words(cut, "crash-again"), StringComparison.Ordinal);
        Assert.Contains("automatic restarts paused", Words(cut, "crash-gone"), StringComparison.Ordinal);
        Assert.Equal("failed", cut.Find("[data-testid=models-row-gone]").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-testid=stop-again]")); // a start can be stopped
    }

    private sealed class UnreadableNodeRegistry : INodeRegistry
    {
        public Task<IReadOnlyList<NodeRecord>> ListAsync(CancellationToken ct = default) =>
            Task.FromException<IReadOnlyList<NodeRecord>>(new IOException("secret path nodes.json is locked"));

        public Task<NodeRecord?> GetAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task UpsertAsync(NodeRecord node, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<NodeRecord?> UpdateAsync(string id, Func<NodeRecord, NodeRecord> update, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> RevokeAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<JoinTokenIssue> CreateJoinTokenAsync(string nodeId, TimeSpan lifetime, JoinTokenPurpose purpose, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<JoinTokenConsumption> TryConsumeJoinTokenAsync(string token, string nodeId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<JoinTokenRecord>> ListJoinTokensAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
