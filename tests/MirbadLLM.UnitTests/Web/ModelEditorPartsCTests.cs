using Bunit;
using Microsoft.AspNetCore.Components;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.ModelEditor;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Phase 5 "parts": the model editor's own components, which draw only option C (phase 8 removed their old form). The page-level
/// behaviour (save parity, the old editor) stays covered by ModelEditorSaveParityTests and the ModelEditor* suites.
/// </summary>
public sealed class ModelEditorPartsCTests
{
    private const string GpuA = "GPU-aaaa-0000-0000-0000-000000000000";
    private const string GpuB = "GPU-bbbb-0000-0000-0000-000000000000";

    private static BunitContext NewContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    /// <summary>Renders <typeparamref name="T"/> alone, with no page around it.</summary>
    private static IRenderedComponent<T> RenderC<T>(BunitContext ctx, Action<ComponentParameterCollectionBuilder<T>> parameters)
        where T : IComponent => ctx.Render(parameters);

    private static RuntimeCapability Rt(RuntimeKind kind, LaunchDelivery delivery = LaunchDelivery.Container) =>
        new() { Kind = kind, Delivery = delivery, Available = true, Versions = [] };

    private static PlacementNode Node(string id, IReadOnlyList<RuntimeCapability> runtimes, IReadOnlyList<GpuCapability>? gpus = null, bool draining = false,
        string? accelerator = null) =>
        new(ListOnlyNodeRegistry.Node(id) with
        {
            Approved = true,
            Draining = draining,
            LastCapabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range,
                AgentVersion = "1.3.0",
                Os = new NodeOsInfo("linux", "Linux", "6.8"),
                Arch = "x86_64",
                Memory = new NodeMemoryInfo(gpus is { Count: > 0 } ? MemoryModel.Discrete : MemoryModel.Unified, 64),
                Features = [],
                Gpus = gpus ?? [],
                Runtimes = runtimes,
                Accelerator = accelerator,
            },
        }, null);

    private static GpuCapability Gpu(int index, string uuid) =>
        new() { Index = index, Uuid = uuid, Name = "NVIDIA GeForce RTX 4060 Ti", MemoryTotalGiB = 16 };

    // ---- setting names and help (B 20, new 9) ----

    [Fact]
    public void FieldHelp_C_DrawsTheLabelWithUnit_AndAnInfoButtonWithWhatWhyExample()
    {
        using var ctx = NewContext();
        var cut = RenderC<FieldHelp>(ctx, p => p
            .Add(x => x.Label, SettingNames.ContextPerRequest).Add(x => x.Unit, "tokens").Add(x => x.For, "f1").Add(x => x.Help, ModelFieldHelp.ContextPerRequest));

        var label = cut.Find("label[for=f1]");
        Assert.Equal("f1-label", label.Id);
        Assert.Equal("tokens", label.QuerySelector("small")!.TextContent);
        var button = cut.Find("[data-testid=info-toggle-f1]");
        Assert.Equal("f1-help", button.GetAttribute("popovertarget"));
        Assert.Equal("Help: Context per request", button.GetAttribute("aria-label"));
        string tip = cut.Find("[data-testid=info-panel-f1]").TextContent;
        Assert.Contains("What it is", tip, StringComparison.Ordinal);
        Assert.Contains("Why it matters", tip, StringComparison.Ordinal);
        Assert.Contains("Example", tip, StringComparison.Ordinal);
    }

    [Fact]
    public void FieldHelp_ForAControlWithItsOwnText_IsASpanLabel_ThatKeepsTheHelp()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<FieldHelp>(p => p.Add(x => x.Label, "Context").Add(x => x.For, "f1").Add(x => x.ShowLabel, false)
            .Add(x => x.Help, ModelFieldHelp.ContextPerRequest));

        Assert.Empty(cut.FindAll("label"));
        Assert.Equal("f1-label", cut.Find("span.c-lbl").Id);
        Assert.Equal("f1-help", cut.Find("[data-testid=info-toggle-f1]").GetAttribute("popovertarget"));
        Assert.Contains("Why it matters", cut.Find("[data-testid=info-panel-f1]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".field-head, .help-popover"));
    }

    [Fact]
    public void EditorSwitch_IsACheckboxWithTheSwitchRole_SoFormsAndDriversKeepWorking()
    {
        using var ctx = NewContext();
        bool? changed = null;
        var cut = ctx.Render<EditorSwitch>(p => p
            .Add(x => x.Id, "s1").Add(x => x.TestId, "s1").Add(x => x.Checked, false)
            .Add(x => x.CheckedChanged, v => changed = v).AddChildContent("Keep serving"));

        var input = cut.Find("[data-testid=s1]");
        Assert.Equal("checkbox", input.GetAttribute("type"));
        Assert.Equal("switch", input.GetAttribute("role"));
        Assert.Contains("c-switch", cut.Find("[data-testid=s1-switch]").ClassList);
        input.Change(true);
        Assert.True(changed);
    }

    // ---- fit check (new 10) ----

    [Theory]
    [InlineData(true, false, "true", "Fits on pc-office now.")]
    [InlineData(false, false, "false", "Does not fit on pc-office right now.")]
    [InlineData(null, false, "unknown", "No fresh reading from pc-office.")]
    [InlineData(true, true, "too-small", "the budget is too small")]
    public void FitCheck_SaysTheVerdictForTheNode(bool? fits, bool tooSmall, string state, string text)
    {
        using var ctx = NewContext();
        var fit = new NodeFitResult { NodeId = "pc-office", Model = MemoryModel.Discrete, NeedGiB = 12, Fits = fits, Message = "" };
        var cut = ctx.Render<FitCheck>(p => p.Add(x => x.NodeId, "pc-office").Add(x => x.Fit, fit).Add(x => x.BudgetTooSmall, tooSmall));

        var box = cut.Find("[data-testid=placement-fit]");
        Assert.Contains("c-fitcheck", box.ClassList);
        Assert.Equal(state, box.GetAttribute("data-fits"));
        Assert.Contains(text, box.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Fits on pc-office: needs 12 GiB, 40 GiB free.", "Needs 12 GiB, 40 GiB free.")]
    [InlineData("Does not fit on pc-office now: needs 12 GiB, 8 GiB free.", "Needs 12 GiB, 8 GiB free.")]
    [InlineData("Fits on pc-office on GPU 0, GPU 1: needs 12 GiB.", "On GPU 0, GPU 1: needs 12 GiB.")]
    [InlineData("Fit on pc-office unknown: no fresh reading.", "No fresh reading.")]
    [InlineData("Fits on mac: needs 12 GiB.", "Fits on mac: needs 12 GiB.")]
    [InlineData("Something else.", "Something else.")]
    public void FitCheck_NamesTheNodeOnce(string message, string detail)
    {
        // The verdict line already names the node; the planner's message would name it again.
        Assert.Equal(detail, FitCheck.Detail(message, "pc-office"));
    }

    // ---- runtime picker (D-26, MO-15, B 21) ----

    [Fact]
    public void RuntimePicker_C_BeforeANode_ListsAllSevenRuntimes_WhatTheyLoad_AndWhereTheyRun()
    {
        using var ctx = NewContext();
        var nodes = new[]
        {
            Node("spark", [Rt(RuntimeKind.Vllm), Rt(RuntimeKind.Sglang)]),
            Node("mac", [Rt(RuntimeKind.Mlx, LaunchDelivery.Process)]),
        };
        var cut = RenderC<RuntimePicker>(ctx, p => p.Add(x => x.Nodes, nodes).Add(x => x.ShowWithoutNode, true).Add(x => x.IsNew, true));

        Assert.Equal(7, cut.FindAll("[data-testid=placement-runtime-table] tbody tr").Count);
        Assert.Contains("spark", cut.Find("[data-testid=placement-runtime-row-vllm]").TextContent, StringComparison.Ordinal);
        Assert.Contains("mac", cut.Find("[data-testid=placement-runtime-row-mlx]").TextContent, StringComparison.Ordinal);
        Assert.Contains("no node", cut.Find("[data-testid=placement-runtime-row-nim]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimePicker_C_WithANode_OffersOnlyItsRuntimes_VllmOnlyWhenReported_AndNamesTheOthersNodes()
    {
        using var ctx = NewContext();
        var mac = Node("mac", [Rt(RuntimeKind.Mlx, LaunchDelivery.Process)]);
        var spark = Node("spark", [Rt(RuntimeKind.Vllm), Rt(RuntimeKind.Sglang)]);
        RuntimeKind? picked = null;
        var cut = RenderC<RuntimePicker>(ctx, p => p
            .Add(x => x.Node, mac).Add(x => x.Nodes, new[] { mac, spark }).Add(x => x.IsNew, true)
            .Add(x => x.Runtime, RuntimeKind.Mlx).Add(x => x.RuntimeChanged, k => picked = k));

        var cards = cut.FindAll("[data-testid=placement-runtime] button.c-ocard");
        Assert.Single(cards);
        Assert.Equal("placement-runtime-mlx", cards[0].GetAttribute("data-testid"));
        Assert.Equal("true", cards[0].GetAttribute("aria-pressed"));
        Assert.Empty(cut.FindAll("[data-testid=placement-runtime-vllm]"));
        Assert.Contains("vLLM on spark", cut.Find("[data-testid=placement-runtime-hint]").TextContent, StringComparison.Ordinal);
        Assert.Null(picked);

        Assert.False(RuntimePicker.OffersC(mac, RuntimeKind.Vllm));
        Assert.True(RuntimePicker.OffersC(spark, RuntimeKind.Vllm));
    }

    [Fact]
    public void RuntimePicker_C_WhenANodeChangeClearsTheRuntime_SaysSo_AndNamesTheNewNodesRuntimes()
    {
        using var ctx = NewContext();
        var spark = Node("spark", [Rt(RuntimeKind.Vllm), Rt(RuntimeKind.Sglang)]);
        Assert.Equal(RuntimeKind.Mlx, RuntimePicker.ClearedBy(spark, RuntimeKind.Mlx));
        Assert.Null(RuntimePicker.ClearedBy(spark, RuntimeKind.Sglang));

        RuntimeKind? picked = null;
        var cut = RenderC<RuntimePicker>(ctx, p => p
            .Add(x => x.Node, spark).Add(x => x.Nodes, new[] { spark }).Add(x => x.IsNew, true)
            .Add(x => x.Runtime, RuntimeKind.Mlx).Add(x => x.ClearedFrom, RuntimeKind.Mlx).Add(x => x.RuntimeChanged, k => picked = k));

        string callout = cut.Find("[data-testid=placement-runtime-cleared]").TextContent;
        Assert.Contains("spark does not run MLX", callout, StringComparison.Ordinal);
        Assert.Contains("vLLM or SGLang", callout, StringComparison.Ordinal);
        Assert.All(cut.FindAll("button.c-ocard"), b => Assert.Equal("false", b.GetAttribute("aria-pressed")));

        cut.Find("[data-testid=placement-runtime-sglang]").Click();
        Assert.Equal(RuntimeKind.Sglang, picked);
    }

    [Fact]
    public void RuntimePicker_C_OnSettings_ShowsTheFixedRuntime_AndTheNodesOtherRuntimes()
    {
        using var ctx = NewContext();
        var spark = Node("spark", [Rt(RuntimeKind.Vllm), Rt(RuntimeKind.Sglang)]);
        var cut = RenderC<RuntimePicker>(ctx, p => p.Add(x => x.Node, spark).Add(x => x.IsNew, false).Add(x => x.Runtime, RuntimeKind.Vllm));

        Assert.Equal("vLLM", cut.Find("[data-testid=placement-runtime-vllm]").TextContent);
        string hint = cut.Find("[data-testid=placement-runtime-hint]").TextContent;
        Assert.Contains("spark also runs SGLang", hint, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("button.c-ocard"));
    }

    [Fact]
    public void RuntimePicker_C_WhenDockerDidNotAnswer_SaysSoInsteadOfAnEmptyList_AndSettingsKeepsTheModelsRuntime()
    {
        // The agent reports every container runtime as not available when Docker did not answer (RuntimeCapabilityContributor).
        using var ctx = NewContext();
        var down = Node("spark", [Rt(RuntimeKind.Vllm) with { Available = false }, Rt(RuntimeKind.Sglang) with { Available = false }]);
        Assert.True(down.DockerDidNotAnswer);
        Assert.False(Node("spark", [Rt(RuntimeKind.Vllm), Rt(RuntimeKind.Sglang) with { Available = false }]).DockerDidNotAnswer);
        Assert.False(Node("mac", [Rt(RuntimeKind.Mlx, LaunchDelivery.Process) with { Available = false }]).DockerDidNotAnswer);

        var add = RenderC<RuntimePicker>(ctx, p => p.Add(x => x.Node, down).Add(x => x.Nodes, new[] { down }).Add(x => x.IsNew, true));
        Assert.Empty(add.FindAll("[data-testid=placement-runtime] button.c-ocard"));
        Assert.Equal("Docker on spark did not answer at its last report; runtimes in containers show again when it does.",
            add.Find("[data-testid=placement-runtime-none] .c-ct").TextContent.Trim());

        // A native runtime still offered: its card, and the Docker sentence in the hint.
        var pc = Node("pc", [Rt(RuntimeKind.Vllm) with { Available = false }, Rt(RuntimeKind.LlamaCpp, LaunchDelivery.Process)]);
        var mixed = RenderC<RuntimePicker>(ctx, p => p.Add(x => x.Node, pc).Add(x => x.Nodes, new[] { pc }).Add(x => x.IsNew, true));
        Assert.Equal("placement-runtime-llamacpp", Assert.Single(mixed.FindAll("[data-testid=placement-runtime] button.c-ocard")).GetAttribute("data-testid"));
        Assert.Contains("Docker on pc did not answer", mixed.Find("[data-testid=placement-runtime-docker]").TextContent, StringComparison.Ordinal);

        // Settings: the model's own runtime stays named, said as not available, with Docker as the reason.
        var settings = RenderC<RuntimePicker>(ctx, p => p.Add(x => x.Node, down).Add(x => x.IsNew, false).Add(x => x.Runtime, RuntimeKind.Sglang));
        Assert.Equal("SGLang", settings.Find("[data-testid=placement-runtime-sglang]").TextContent);
        Assert.Equal("not available on spark", settings.Find("[data-testid=placement-runtime-unavailable]").TextContent.Trim());
        Assert.Contains("Docker on spark did not answer at its last report", settings.Find("[data-testid=placement-runtime-hint]").TextContent, StringComparison.Ordinal);
    }

    // ---- GPU picker (new 10) ----

    [Fact]
    public void GpuPicker_C_PutsEachGpusBudgetOnItsRow_ForALlamaCppSplit()
    {
        using var ctx = NewContext();
        IReadOnlyList<double?>? budgets = null;
        var cut = RenderC<GpuPicker>(ctx, p => p
            .Add(x => x.Gpus, new[] { Gpu(0, GpuA), Gpu(1, GpuB) })
            .Add(x => x.Selected, new[] { GpuA, GpuB })
            .Add(x => x.Node, "pc-office").Add(x => x.TestId, "placement-gpus")
            .Add(x => x.AllowUnequal, true).Add(x => x.Runtime, RuntimeKind.LlamaCpp)
            .Add(x => x.TotalBudgetGiB, 15)
            .Add(x => x.BudgetsChanged, b => budgets = b));

        var row = cut.Find($"[data-testid=placement-gpus-option-{GpuA}]");
        Assert.Contains("c-me-gpu", row.ClassList);
        var input = row.QuerySelector("[data-testid=placement-gpus-budget-0]")!;
        Assert.Equal("Budget of GPU 0, GiB", input.GetAttribute("aria-label"));
        Assert.NotNull(cut.Find($"[data-testid=placement-gpus-option-{GpuB}] [data-testid=placement-gpus-budget-1]"));
        Assert.Equal("checkbox", cut.Find($"[data-testid=placement-gpus-check-{GpuA}]").GetAttribute("type"));
        // The UUID is written short, as the design does, and stays whole in its tooltip.
        var uuid = row.QuerySelector($"[title='{GpuA}']")!;
        Assert.Equal("GPU-aaaa…00", uuid.TextContent);

        input.Change("6");
        Assert.NotNull(budgets);
        Assert.Equal(6, budgets![0]);
    }

    [Fact]
    public void GpuPicker_C_HasNoBudgetInputs_ForOneGpuOrVllm()
    {
        using var ctx = NewContext();
        var cut = RenderC<GpuPicker>(ctx, p => p
            .Add(x => x.Gpus, new[] { Gpu(0, GpuA), Gpu(1, GpuB) }).Add(x => x.Selected, new[] { GpuA, GpuB })
            .Add(x => x.Node, "pc-office").Add(x => x.TestId, "placement-gpus"));

        Assert.Empty(cut.FindAll("[data-testid^=placement-gpus-budget-]"));
    }

    // ---- placement section ----

    [Fact]
    public void PlacementSection_C_OnSettings_IsAPlacementCard_WithMoveAndUnplaceInItsHead_AndTheKeepServingSwitch()
    {
        using var ctx = NewContext();
        var spark = Node("spark", [Rt(RuntimeKind.Vllm)]);
        var cut = RenderC<PlacementSection>(ctx, p => p
            .Add(x => x.Nodes, new[] { spark, Node("mac", [Rt(RuntimeKind.Mlx, LaunchDelivery.Process)]) })
            .Add(x => x.NodeId, "spark").Add(x => x.MovesAvailable, true).Add(x => x.KeepServing, true)
            .Add(x => x.Fit, new NodeFitResult { NodeId = "spark", Model = MemoryModel.Unified, NeedGiB = 30, Fits = true, Message = "" }));

        var card = cut.Find("[data-testid=placement-section]");
        Assert.Contains("c-card", card.ClassList);
        Assert.Contains("spark", cut.Find("[data-testid=placement-node-id]").TextContent, StringComparison.Ordinal);
        Assert.Equal("dialog", cut.Find("[data-testid=move-button]").GetAttribute("aria-haspopup"));
        Assert.NotNull(cut.Find("[data-testid=unplace-button]"));
        var keep = cut.Find("[data-testid=field-keep-serving]");
        Assert.Equal("switch", keep.GetAttribute("role"));
        Assert.True(keep.HasAttribute("checked"));
        Assert.NotNull(cut.Find("[data-testid=placement-fit]"));
    }

    [Fact]
    public void PlacementSection_C_OnAVulkanNode_SaysLlamaCppRunsThroughVulkan_AndTheEstimateIsCalibratedOnCuda()
    {
        // cov 9: the Vulkan note under the GPUs and in the llama.cpp estimate's footer; a CUDA node has neither.
        using var ctx = NewContext();
        var amd = Node("amd-box", [Rt(RuntimeKind.LlamaCpp, LaunchDelivery.Process)], [Gpu(0, GpuA)], accelerator: NodeAccelerators.Vulkan);
        var cut = RenderC<PlacementSection>(ctx, p => p
            .Add(x => x.Nodes, new[] { amd, Node("cuda-box", [Rt(RuntimeKind.LlamaCpp)], [Gpu(0, GpuB)]) })
            .Add(x => x.NodeId, "amd-box").Add(x => x.Runtime, RuntimeKind.LlamaCpp).Add(x => x.GpuUuids, new[] { GpuA }));

        Assert.StartsWith("amd-box runs llama.cpp through Vulkan (experimental, not yet verified on AMD or Intel hardware).",
            cut.Find("[data-testid=placement-gpus-vulkan]").TextContent.Trim(), StringComparison.Ordinal);

        cut.Render(p => p.Add(x => x.NodeId, "cuda-box").Add(x => x.GpuUuids, new[] { GpuB }));
        Assert.Empty(cut.FindAll("[data-testid=placement-gpus-vulkan]"));

        var estimate = new GgufMemoryEstimate { WeightsGiB = 4, KvGiB = 2, ComputeGiB = 1, CudaContextGiB = 0.5, BudgetGiB = 8.3 };
        var section = RenderC<LlamaCppSection>(ctx, p => p
            .Add(x => x.Form, new LlamaCppForm { ContextSize = 8192, Parallel = 1 }).Add(x => x.Part, EditorCard.Estimate)
            .Add(x => x.Estimate, estimate).Add(x => x.Vulkan, true));

        Assert.StartsWith("Calibrated on CUDA. This node runs llama.cpp through Vulkan (experimental)",
            section.Find("[data-testid=llama-estimate-vulkan]").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains("Backend context", section.Find("[data-testid=llama-estimate]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GpuPicker_C_AGpuNoLongerOnTheNode_StaysTicked_WithAWarningAndWhatToDo()
    {
        // cov 16 on the option C form: the missing GPU keeps its row; unticking it drops it from the selection.
        using var ctx = NewContext();
        IReadOnlyList<string> selected = [GpuA, "GPU-gone"];
        var cut = RenderC<GpuPicker>(ctx, p => p
            .Add(x => x.Gpus, new[] { Gpu(0, GpuA), Gpu(1, GpuB) }).Add(x => x.Selected, selected)
            .Add(x => x.SelectedChanged, s => selected = s)
            .Add(x => x.Node, "pc-office").Add(x => x.TestId, "placement-gpus"));

        var row = cut.Find("[data-testid=placement-gpus-missing-GPU-gone]");
        Assert.Contains("c-me-gpu", row.ClassList);
        string text = System.Text.RegularExpressions.Regex.Replace(row.TextContent, @"\s+", " ").Trim();
        Assert.Contains("no longer on pc-office", text, StringComparison.Ordinal);
        Assert.Contains("GPU-gone was removed or replaced. Untick it and pick another GPU.", text, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=placement-gpus-check-GPU-gone]").HasAttribute("checked"));

        cut.Find("[data-testid=placement-gpus-check-GPU-gone]").Change(false);

        Assert.Equal([GpuA], selected);
    }

    [Fact]
    public void PlacementSection_C_WithShowFitOff_LeavesTheFitCheckToThePage()
    {
        using var ctx = NewContext();
        var spark = Node("spark", [Rt(RuntimeKind.Vllm)]);
        var cut = RenderC<PlacementSection>(ctx, p => p
            .Add(x => x.Nodes, new[] { spark }).Add(x => x.NodeId, "spark").Add(x => x.ShowFit, false)
            .Add(x => x.Fit, new NodeFitResult { NodeId = "spark", Model = MemoryModel.Unified, NeedGiB = 30, Fits = true, Message = "" }));

        Assert.Empty(cut.FindAll("[data-testid=placement-fit]"));
    }

    [Fact]
    public void PlacementSection_C_ForANewModel_ShowsTheNodesAsCards_AndADrainingNodeSaysWhy()
    {
        using var ctx = NewContext();
        string? chosen = null;
        var cut = RenderC<PlacementSection>(ctx, p => p
            .Add(x => x.IsNew, true)
            .Add(x => x.Nodes, new[] { Node("spark", [Rt(RuntimeKind.Vllm)]), Node("old", [Rt(RuntimeKind.Vllm)], draining: true) })
            .Add(x => x.NodeIdChanged, id => chosen = id));

        var draining = cut.Find("[data-testid=node-option-old]");
        Assert.Equal("true", draining.GetAttribute("aria-disabled"));
        Assert.Contains("draining", cut.Find("#why-node-old").TextContent, StringComparison.Ordinal);
        draining.Click();
        Assert.Null(chosen);

        cut.Find("[data-testid=node-option-spark]").Click();
        Assert.Equal("spark", chosen);
        Assert.Empty(cut.FindAll("[data-testid=move-button]"));
    }

    // ---- llama.cpp and MLX sections (B 20, new 6, new 7) ----

    [Fact]
    public void LlamaCppSection_C_UsesTheUnifiedNames_WithTheFlagsAsHints_AndSwitches()
    {
        using var ctx = NewContext();
        var form = new LlamaCppForm { ContextSize = 8192, Parallel = 2, Embedding = true };
        var cut = RenderC<LlamaCppSection>(ctx, p => p.Add(x => x.Form, form).Add(x => x.MemoryBudgetGiB, 10));

        string markup = cut.Markup;
        foreach (string name in new[] { SettingNames.MemoryBudget, SettingNames.ContextPerRequest, SettingNames.ConcurrentRequests, SettingNames.KvCacheType })
        {
            Assert.Contains(name, markup, StringComparison.Ordinal);
        }

        Assert.Contains("-c 16384", cut.Find("#field-llama-context-hint").TextContent, StringComparison.Ordinal);
        Assert.Equal("switch", cut.Find("[data-testid=field-llama-embedding]").GetAttribute("role"));
        Assert.Equal("switch", cut.Find("[data-testid=field-llama-autostart]").GetAttribute("role"));
        // An embedding model has no separate batch: the field is off and says why.
        Assert.True(cut.Find("[data-testid=field-llama-batch]").HasAttribute("disabled"));
        Assert.Contains("c-why-off", cut.Find("#field-llama-batch-hint").ClassList);
        Assert.DoesNotContain("spike", markup, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LlamaCppSection_C_DrawsOnlyThePartAsked()
    {
        using var ctx = NewContext();
        var cut = RenderC<LlamaCppSection>(ctx, p => p.Add(x => x.Part, EditorCard.Server));

        Assert.NotNull(cut.Find("[data-testid=llamacpp-server]"));
        Assert.Empty(cut.FindAll("[data-testid=llamacpp-memory]"));
        Assert.Empty(cut.FindAll("[data-testid=field-llama-autostart]"));
    }

    [Fact]
    public void LlamaCppSection_AllCards_EstimateHint_NamesNoInstallation()
    {
        using var ctx = NewContext();
        var estimate = new GgufMemoryEstimate { WeightsGiB = 4, KvGiB = 1, ComputeGiB = 0.5, CudaContextGiB = 0.5, BudgetGiB = 6 };
        var cut = ctx.Render<LlamaCppSection>(p => p.Add(x => x.Estimate, estimate));

        Assert.NotNull(cut.Find("[data-testid=llamacpp-estimate]"));
        Assert.Empty(cut.FindAll("section.form-section"));
        Assert.DoesNotContain("spike", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RTX 5060", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void MlxSection_C_UsesTheUnifiedNames_TurnsOffWhatDoesNotApply_AndSwitchesRemoteCode()
    {
        using var ctx = NewContext();
        var form = new MlxForm { KvBits = "4", TrustRemoteCode = true };
        var cut = RenderC<MlxSection>(ctx, p => p.Add(x => x.Form, form).Add(x => x.MemoryBudgetGiB, 6).Add(x => x.NodeId, "mac"));

        Assert.Contains(SettingNames.ConcurrentRequests, cut.Markup, StringComparison.Ordinal);
        Assert.Contains(SettingNames.SpeculativeDecoding, cut.Markup, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=mlx-parallel]").HasAttribute("disabled"));
        Assert.Contains("c-why-off", cut.Find("#mlx-parallel-hint").ClassList);
        Assert.True(cut.Find("[data-testid=mlx-draft-tokens]").HasAttribute("disabled"));
        Assert.Contains("Off until a draft folder is set", cut.Find("#mlx-draft-tokens-hint").TextContent, StringComparison.Ordinal);
        Assert.Equal("switch", cut.Find("[data-testid=mlx-trust-remote-code]").GetAttribute("role"));
        Assert.Contains("on mac", cut.Find("[data-testid=mlx-trust-remote-code-warning]").TextContent, StringComparison.Ordinal);
        Assert.Equal("switch", cut.Find("[data-testid=mlx-autostart]").GetAttribute("role"));
        Assert.NotNull(cut.Find("[data-testid=mlx-estimate-none]"));
    }

    // ---- GGUF picker ----

    [Fact]
    public void GgufPicker_C_ListsTheVariantsAsATableWithARadioEach_AndTheirFit()
    {
        using var ctx = NewContext();
        string? chosen = null;
        var variants = new[]
        {
            new GgufVariant("Q4_K_M", [new RepoFile("m-Q4_K_M.gguf", 5L << 30)], 5L << 30),
            new GgufVariant("Q8_0", [new RepoFile("m-Q8_0.gguf", 9L << 30)], 9L << 30),
        };
        var cut = RenderC<GgufPicker>(ctx, p => p
            .Add(x => x.Variants, variants).Add(x => x.SelectedVariant, "Q4_K_M")
            .Add(x => x.Rooms, new[] { new GgufGpuRoom("GPU 0", 8, 1) })
            .Add(x => x.SelectedVariantChanged, v => chosen = v));

        Assert.Contains("c-tbl", cut.Find("[data-testid=gguf-variants]").ClassList);
        Assert.True(cut.Find("[data-testid=gguf-variant-q4-k-m-radio]").HasAttribute("checked"));
        Assert.Equal("true", cut.Find("[data-testid=gguf-variant-q4-k-m-fit] li").GetAttribute("data-fits"));
        Assert.Equal("false", cut.Find("[data-testid=gguf-variant-q8-0-fit] li").GetAttribute("data-fits"));
        cut.Find("[data-testid=gguf-variant-q8-0-radio]").Change(true);
        Assert.Equal("Q8_0", chosen);
    }

    [Fact]
    public void GgufPicker_C_FolderShape_ReadsTheHeader()
    {
        using var ctx = NewContext();
        int reads = 0;
        var cut = RenderC<GgufPicker>(ctx, p => p
            .Add(x => x.Folder, "models/m").Add(x => x.File, "m.gguf")
            .Add(x => x.OnRead, () => reads++).Add(x => x.Error, "The file is not a GGUF."));

        cut.Find("[data-testid=gguf-read-button]").Click();
        Assert.Equal(1, reads);
        Assert.Contains("not a GGUF", cut.Find("[data-testid=gguf-error]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=info-toggle-field-gguf-file]"));
    }

    [Fact]
    public void GgufPicker_C_FolderShape_WritesTheHeaderAsOneLine_WithEachValueFindable()
    {
        using var ctx = NewContext();
        var summary = new MirbadLLM.Agent.Contracts.GgufSummary
        {
            Folder = "models/m", File = "m-Q4_K_M.gguf", GgufVersion = 3, Architecture = "qwen3", BlockCount = 36, ContextLength = 40960,
            TensorBytes = 4_000_000_000, FileBytes = 4_100_000_000,
        };
        var cut = RenderC<GgufPicker>(ctx, p => p.Add(x => x.Folder, "models/m").Add(x => x.File, "m-Q4_K_M.gguf").Add(x => x.Summary, summary));

        var line = cut.Find("[data-testid=gguf-summary]");
        Assert.Equal("P", line.TagName); // one hint line, not a table (the design's Source card)
        Assert.Equal("m-Q4_K_M.gguf", cut.Find("[data-testid=gguf-summary-file]").TextContent);
        Assert.Equal("qwen3", cut.Find("[data-testid=gguf-summary-arch]").TextContent);
        Assert.Equal("36", cut.Find("[data-testid=gguf-summary-layers]").TextContent);
        Assert.Equal("40,960 tokens", cut.Find("[data-testid=gguf-summary-context]").TextContent);
        Assert.Equal("none (chat model)", cut.Find("[data-testid=gguf-summary-pooling]").TextContent);
    }

    [Fact]
    public void GgufPicker_C_WithTheGpuRowsBeside_NamesTheGpuAndTheNeedOnly()
    {
        // Phase 6 (KIT rules 1 and 4): on Settings the Placement card's GPU rows already give each GPU's free memory and
        // reserve, so the Source card's fit line names the GPU and the GGUF's need, with its verdict.
        using var ctx = NewContext();
        var summary = new MirbadLLM.Agent.Contracts.GgufSummary
        {
            Folder = "models/m", File = "m.gguf", GgufVersion = 3, Architecture = "qwen3", BlockCount = 36, TensorBytes = 1, FileBytes = 1,
        };
        var estimate = new GgufMemoryEstimate { WeightsGiB = 4, KvGiB = 3, ComputeGiB = 1, CudaContextGiB = 0.45, BudgetGiB = 8.86 };
        GgufGpuRoom[] rooms = [new("GPU 0 · NVIDIA GeForce RTX 5060 Ti · 16.0 GiB", 10.9, 2.5), new("GPU 1 · NVIDIA GeForce RTX 5060 Ti · 16.0 GiB", 5, 2.5)];
        IRenderedComponent<GgufPicker> Render(bool beside) => RenderC<GgufPicker>(ctx, p => p.Add(x => x.Folder, "models/m").Add(x => x.File, "m.gguf")
            .Add(x => x.Summary, summary).Add(x => x.Estimate, estimate).Add(x => x.Rooms, rooms).Add(x => x.RoomsBeside, beside));

        var lines = Render(beside: true).FindAll("[data-testid=gguf-fit] li").Select(l => l.TextContent.Trim()).ToList();
        Assert.Equal(["GPU 0: the GGUF estimate needs 8.9 GiB · fits", "GPU 1: the GGUF estimate needs 8.9 GiB · does not fit"], lines);

        // Add model's Checkpoint step has no GPU rows beside it: the line keeps the GPU's name, free memory and reserve.
        Assert.Contains("10.9 GiB free after the 2.5 GiB reserve", Render(beside: false).Find("[data-testid=gguf-fit] li").TextContent, StringComparison.Ordinal);
    }
}
