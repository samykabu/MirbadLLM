using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// UI redesign (2026-10-15, option C 2026-12): the Overview shows one row per node in its Nodes card and no model
/// cards; the Models list carries each model's node (a link), GPUs and runtime, with the same node scope control the
/// Dashboard had (<c>?node=</c>).
/// </summary>
public sealed partial class DashboardGroupingTests
{
    // ---------- Overview ----------

    [Fact]
    public void Overview_VitalsComeFirst_AndAScopedNodeKeepsItsReadyModelLinksAndUnknownRates()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();
            Assert.True(cut.Markup.IndexOf("data-testid=\"kpi-strip\"", StringComparison.Ordinal)
                < cut.Markup.IndexOf("data-testid=\"node-groups\"", StringComparison.Ordinal));
            // Nothing is behind a fold (KIT rule 1). The three Next links are in the second bar since phase 9 (V3:
            // DashboardGroupingTests.SubNavScope); the page has none of its own.
            Assert.Empty(cut.FindAll("details"));
            Assert.Empty(cut.FindAll("[data-testid=overview-next]"));

            // Scoped to a node, its Ready models are listed with their rates; one without a reading is a dash.
            OverviewScope.To(cut, "dgx");
            cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=host-ready-here]")));
            var here = cut.Find("[data-testid=host-ready-here]");
            Assert.Equal("models/qwen/overview", here.QuerySelector("a")!.GetAttribute("href"));
            Assert.Equal("—", here.QuerySelector(".c-num")!.TextContent);
        }
    }

    [Fact]
    public void Overview_OneRowPerNode_WhatNeedsALookFirst_WithoutModelCards()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();

            // The node that waits for approval is listed, first; then "DGX Spark" < "Office PC". Revoked and "not placed" are no rows.
            Assert.Equal(["node-group-new", "node-group-dgx", "node-group-pc"], GroupIds(cut));
            Assert.Contains("Pending approval", cut.Find("[data-testid=node-group-state-new]").TextContent, StringComparison.Ordinal);
            // A node with no reading is one line: its name, its state and Review (phase 9, common change 24).
            Assert.Equal("true", cut.Find("[data-testid=node-group-new]").GetAttribute("data-short"));
            Assert.Equal(("Review", "nodes/new"), (cut.Find("[data-testid=node-group-open-new]").TextContent, cut.Find("[data-testid=node-group-open-new]").GetAttribute("href")));
            // The card's note is the verdict's node sentence (VerdictWords.NodeSentence), then how many nodes report memory.
            Assert.Equal("2 online · 1 awaiting approval · 2 of 2 nodes report memory · scope a node for its history", cut.Find("[data-testid=node-groups] .c-note").TextContent);
            // The tour points at the first bar: the first node that can hold a model.
            Assert.NotNull(cut.Find("[data-testid=node-group-dgx] [data-tour=overview-headroom]"));
            Assert.Single(cut.FindAll("[data-tour=overview-headroom]"));
            Assert.Equal("nodes/dgx", cut.Find("[data-testid=node-group-link-dgx]").GetAttribute("href"));
            Assert.Equal("online", cut.Find("[data-testid=node-group-state-pc]").GetAttribute("data-state"));
            Assert.NotNull(cut.Find("[data-testid=node-group-state-pc] svg")); // colour + icon + text
            Assert.Contains("1 Ready of 2", cut.Find("[data-testid=node-group-summary-dgx]").TextContent, StringComparison.Ordinal);
            // The verdict counts the models and the nodes (phase 9, V3: no Ready tile, no node count in a page head).
            Assert.StartsWith("3 Ready", cut.Find("[data-testid=overview-verdict-counts]").TextContent.Trim(), StringComparison.Ordinal);
            Assert.Equal("Nodes: 2 online · 1 awaiting approval", cut.Find("[data-testid=overview-verdict-nodes]").TextContent);

            // Headroom only: no model cards, no page-level bar, a link to the full list instead (once, in the Models head).
            Assert.Empty(cut.FindAll("article.model-card"));
            Assert.Empty(cut.FindAll("[data-testid=memory-bar]"));
            Assert.Equal("models", cut.Find("[data-testid=model-table-all]").GetAttribute("href"));
            Assert.Equal("Overview", cut.Find("[data-testid=overview-title]").TextContent);
        }
    }

    [Fact]
    public void Overview_OfflineNode_RowSaysLastSeen_WithoutABar()
    {
        var (ctx, _, _) = TwoNodes(Pc(NodeState.Offline, ["No contact for 15 s (3 missed heartbeats)."], Now.AddSeconds(-75)) with { Memory = null });
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();

            // No reading (phase 9, common change 24): one line, its name, its state and Open node, no dashes and no
            // "last known" text, not a bar of zeros; its cause is told in Needs you.
            var pc = cut.Find("[data-testid=node-group-pc]");
            Assert.Equal("true", pc.GetAttribute("data-stale"));
            Assert.Equal("true", pc.GetAttribute("data-short"));
            Assert.Contains("Offline", cut.Find("[data-testid=node-group-state-pc]").TextContent, StringComparison.Ordinal);
            Assert.Equal("Open node", cut.Find("[data-testid=node-group-open-pc]").TextContent);
            Assert.DoesNotContain("—", pc.TextContent, StringComparison.Ordinal);
            Assert.DoesNotContain("last known", pc.TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=node-pc-memory-bar]"));
            Assert.StartsWith("No contact for 15 s", cut.Find("[data-testid=needs-you-cause-node-pc]").TextContent, StringComparison.Ordinal);
            Assert.Null(cut.Find("[data-testid=node-group-dgx]").GetAttribute("data-stale"));
            // What needs a look comes first, and the offline node is on the Needs you list with its cause.
            Assert.Equal(["node-group-new", "node-group-pc", "node-group-dgx"], GroupIds(cut));
            Assert.Contains("Office PC is Offline", Words(cut.Find("[data-testid=needs-you-node-pc]").TextContent), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Overview_DegradedAndDrainingNodes_KeepTheirRowsLive()
    {
        var (ctx, cache, _) = TwoNodes();
        using (ctx)
        {
            cache.Set(Dgx(draining: true), Pc(NodeState.Degraded, ["Docker is unreachable."]));
            var cut = ctx.Render<Dashboard>();

            Assert.NotNull(cut.Find("[data-testid=node-pc-memory-bar]"));
            Assert.Null(cut.Find("[data-testid=node-group-pc]").GetAttribute("data-stale"));
        }
    }

    [Fact]
    public void Overview_SingleNode_HasOneRow_AndNoScopeControl()
    {
        using var ctx = Context([Model("qwen", "dgx", budget: 36), Model("gemma", "dgx", budget: 20)], cache: new FakeNodeStatusCache(Dgx()),
            registry: new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("gone") with { Revoked = true }));

        var cut = ctx.Render<Dashboard>();

        Assert.Equal(["node-group-dgx"], GroupIds(cut));
        Assert.Empty(cut.FindAll("[data-testid=scope-track]"));
        Assert.Equal("1 node online · Nothing needs you", cut.Find("[data-testid=overview-verdict-calm]").TextContent);
        // With one node its card carries its name and platform, the bar's parts are printed, and nothing is "scoped".
        var card = cut.Find("[data-testid=node-groups]");
        Assert.Equal("DGX Spark", card.QuerySelector("h2")!.TextContent);
        Assert.Equal("linux · unified · last 15 min", card.QuerySelector(".c-note")!.TextContent);
        Assert.Contains("Reserve 8.0", cut.Find("[data-testid=node-dgx-memory-legend]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("whole fleet", cut.Find("[data-testid=needs-you] .c-note").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Overview_NodeWithoutModels_KeepsItsRow_WithHeadroom()
    {
        var (ctx, _, _) = TwoNodes(models: [Model("qwen", "dgx")]);
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();

            Assert.Equal(["node-group-new", "node-group-dgx", "node-group-pc"], GroupIds(cut));
            Assert.NotNull(cut.Find("[data-testid=node-pc-memory-bar]"));
            Assert.Equal("no model placed", Words(cut.Find("[data-testid=node-group-summary-pc]").TextContent));
        }
    }

    [Fact]
    public void Overview_NodeStates_FollowTheCache_OnTheNextRefresh()
    {
        var (ctx, cache, _) = TwoNodes();
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();
            Assert.Null(cut.Find("[data-testid=node-group-pc]").GetAttribute("data-stale"));

            cache.Set(Dgx(), Pc(NodeState.Offline));
            cut.WaitForAssertion(
                () => Assert.Equal("true", cut.Find("[data-testid=node-group-pc]").GetAttribute("data-stale")),
                TimeSpan.FromSeconds(15));
            Assert.Contains("Offline", cut.Find("[data-testid=node-group-state-pc]").TextContent, StringComparison.Ordinal);
        }
    }

    // ---------- Models: node, GPUs, runtime and the node scope ----------

    [Fact]
    public void Models_ShowEachModelsNode_GpusAndRuntime()
    {
        var models = new[]
        {
            Model("qwen", "dgx", budget: 36),
            Model("coder", "pc", budget: 12, gpus: ["GPU-a", "GPU-b"]) with { Runtime = RuntimeKind.LlamaCpp },
            Model("small", "pc", budget: 8, gpus: ["GPU-b"]),
            Model("orphan", null, budget: 4),
            Model("lost", "ghost"),
        };
        var (ctx, _, _) = TwoNodes(models: models);
        using (ctx)
        {
            var cut = ctx.Render<Models>();

            var qwen = cut.Find("[data-testid=models-node-qwen]");
            Assert.Equal("nodes/dgx", qwen.QuerySelector("a")!.GetAttribute("href"));
            Assert.Equal("dgx", qwen.QuerySelector("a")!.TextContent); // by its id, as on the model's page (changes 2.27); it was the display name
            Assert.Contains("GPUs 0, 1", cut.Find("[data-testid=models-node-coder]").TextContent, StringComparison.Ordinal);
            Assert.Contains("GPU 1", cut.Find("[data-testid=models-node-small]").TextContent, StringComparison.Ordinal);
            Assert.Contains("llama.cpp", cut.Find("[data-testid=models-row-coder]").TextContent, StringComparison.Ordinal);
            Assert.Contains("vLLM", cut.Find("[data-testid=models-row-qwen]").TextContent, StringComparison.Ordinal);
            Assert.Contains("Not placed", cut.Find("[data-testid=models-node-orphan]").TextContent, StringComparison.Ordinal);
            // A placement on a node the master does not know: its id, no link.
            Assert.Null(cut.Find("[data-testid=models-node-lost]").QuerySelector("a"));
            Assert.Contains("ghost", cut.Find("[data-testid=models-node-lost]").TextContent, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Models_NodeScope_FromTheUrl_ShowsOnlyThatNode_AndAllNodesClearsIt()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            var nav = ctx.Services.GetRequiredService<NavigationManager>();
            nav.NavigateTo("?node=pc");

            var cut = ctx.Render<Models>();

            Assert.Equal(["coder", "small"], RowIds(cut));
            // Option C: a segmented control, one pressed button; each choice says how many models it holds.
            Assert.Equal("Node", cut.Find("[data-testid=models-node-filter][role=group]").GetAttribute("aria-label"));
            Assert.Equal("true", cut.Find("[data-testid=models-node-filter-pc]").GetAttribute("aria-pressed"));
            Assert.Equal("pc · 2", cut.Find("[data-testid=models-node-filter-pc]").TextContent.Trim());
            Assert.Equal("Showing 2 of 5", cut.Find("[data-testid=models-showing]").TextContent.Trim());

            cut.ClickAt("[data-testid=models-node-filter-all]");

            Assert.Equal(5, RowIds(cut).Length);
            Assert.DoesNotContain("node=", nav.Uri, StringComparison.Ordinal);

            cut.ClickAt("[data-testid=models-node-filter-_unplaced]");

            Assert.Equal(["orphan"], RowIds(cut));
            Assert.EndsWith("?node=_unplaced", nav.Uri, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Models_NodeScope_UnknownNodeInTheUrl_IsIgnored()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("?node=nope");

            var cut = ctx.Render<Models>();

            Assert.Equal(5, RowIds(cut).Length);
            Assert.Equal("true", cut.Find("[data-testid=models-node-filter-all]").GetAttribute("aria-pressed"));
        }
    }

    [Fact]
    public void Models_NodeScope_IsASelect_WithMoreThanFourChoices()
    {
        var nodes = new[] { Simple("a", "Alpha"), Simple("b", "Bravo"), Simple("c", "Charlie"), Simple("d", "Delta"), Simple("e", "Echo") };
        using var ctx = Context([Model("m1", "a"), Model("m2", "e")], cache: new FakeNodeStatusCache(nodes));

        var cut = ctx.Render<Models>();

        Assert.Empty(cut.FindAll("[data-testid=models-node-filter] button"));
        Assert.Equal(6, cut.FindAll("[data-testid=models-node-filter-select] option").Count); // All nodes + five
        cut.ChangeAt("[data-testid=models-node-filter-select]", "e");

        Assert.Equal(["m2"], RowIds(cut));
    }

    [Fact]
    public void Models_NodeScope_IsHidden_WithOneNode()
    {
        using var ctx = Context([Model("qwen", "dgx")], cache: new FakeNodeStatusCache(Dgx()));

        var cut = ctx.Render<Models>();

        Assert.Empty(cut.FindAll("[data-testid=models-node-filter]"));
    }

    [Fact]
    public void Models_FindBox_MatchesServedNameIdOrNodeName_AndIsTheSlashShortcutTarget()
    {
        var (ctx, _, _) = TwoNodes();
        using (ctx)
        {
            var cut = ctx.Render<Models>();
            var find = cut.Find("[data-testid=models-filter]");
            Assert.True(find.HasAttribute("data-shortcut-filter"));

            find.Input("office");
            Assert.Equal(["coder", "small"], RowIds(cut));

            cut.Find("[data-testid=models-filter]").Input("GEM");
            Assert.Equal(["gemma"], RowIds(cut));

            cut.Find("[data-testid=models-filter]").Input("zzz");
            // No match replaces the table; its buttons clear what hides the models.
            Assert.Contains("Nothing matches \"zzz\"", cut.Find("[data-testid=models-filter-empty]").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=models-table]"));
            cut.ClickAt("[data-testid=models-clear-find]");
            Assert.Equal(5, RowIds(cut).Length);
        }
    }
}
