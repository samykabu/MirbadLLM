using Bunit;
using Microsoft.AspNetCore.Components.Web;
using MirbadLLM.Core;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Components.Widgets;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview's widgets of redesign option C, each rendered on its own: the small trend line, the (i) help, the
/// Signal chart, the history chart in both looks, Fleet totals, Service level and the model readout.
/// </summary>
public sealed class OverviewWidgetsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 11, 14, 0, 0, TimeSpan.Zero);

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    // ---------- TrendLine ----------

    [Fact]
    public void TrendLine_DrawsNothingForFewerThanTwoSamples_SoANumberIsNeverDecoratedWithANonTrend()
    {
        using var ctx = Context();

        Assert.Equal("", ctx.Render<TrendLine>(p => p.Add(x => x.Values, [])).Markup.Trim());
        Assert.Equal("", ctx.Render<TrendLine>(p => p.Add(x => x.Values, [null, 5.0, null])).Markup.Trim());
    }

    [Fact]
    public void TrendLine_BreaksAtAGap_AndSaysLowHighAndLatestInWords()
    {
        using var ctx = Context();

        var cut = ctx.Render<TrendLine>(p => p
            .Add(x => x.Values, [10.0, 20.0, null, 40.0, 30.0])
            .Add(x => x.Label, "Generation trend, last 15 min")
            .Add(x => x.Color, "var(--ss-cat-2)")
            .Add(x => x.TestId, "trend"));

        var svg = cut.Find("[data-testid=trend]");
        Assert.Equal("img", svg.GetAttribute("role"));
        Assert.Equal("Generation trend, last 15 min: low 10, high 40, latest 30", svg.GetAttribute("aria-label"));
        string path = svg.QuerySelector("path")!.GetAttribute("d")!;
        Assert.Equal(2, path.Count(c => c == 'M')); // the gap starts a new stroke, never a line across it
        Assert.StartsWith("M0,", path, StringComparison.Ordinal);
        Assert.Contains("L100,", path, StringComparison.Ordinal);
        Assert.Equal("stroke:var(--ss-cat-2)", svg.QuerySelector("path")!.GetAttribute("style"));
    }

    [Fact]
    public void TrendLine_OfALongWindow_DrawsAtMostSixtyOneSteps_AndEndsOnTheNewestSample()
    {
        using var ctx = Context();
        var values = Enumerable.Range(0, 1800).Select(i => (double?)i).ToList();

        var cut = ctx.Render<TrendLine>(p => p.Add(x => x.Values, values));

        string path = cut.Find("path").GetAttribute("d")!;
        Assert.InRange(path.Split(' ').Length, 2, 61);
        Assert.EndsWith("L100,1", path, StringComparison.Ordinal); // x = 100 (newest), y = 1 (the highest value)
    }

    // ---------- HelpTip ----------

    [Fact]
    public void HelpTip_IsANamedButton_ThatOpensItsText_AndEscClosesIt()
    {
        using var ctx = Context();
        var cut = ctx.Render<HelpTip>(p => p.Add(x => x.Topic, "Signal chart").Add(x => x.Right, true).Add(x => x.TestId, "help").AddChildContent("The area stacks tokens."));

        var button = cut.Find("[data-testid=help]");
        Assert.Equal("Help: Signal chart", button.GetAttribute("aria-label"));
        Assert.Equal("false", button.GetAttribute("aria-expanded"));
        // The text is in the page whether open or not, tied to the button for a screen reader.
        var tip = cut.Find("[data-testid=help-panel]");
        Assert.Equal(tip.Id, button.GetAttribute("aria-describedby"));
        Assert.Equal("The area stacks tokens.", tip.TextContent);
        Assert.DoesNotContain("c-open", cut.Find(".c-help").ClassList);
        Assert.Contains("c-help--r", cut.Find(".c-help").ClassList);

        button.Click();
        Assert.Contains("c-open", cut.Find(".c-help").ClassList);
        Assert.Equal("true", cut.Find("[data-testid=help]").GetAttribute("aria-expanded"));

        cut.Find(".c-help").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.DoesNotContain("c-open", cut.Find(".c-help").ClassList);
    }

    // ---------- SignalChart ----------

    [Fact]
    public void SignalChart_StacksTheModels_PrintsNowAverageAndPeak_AndMarksAGpuCellAboveEightyPercent()
    {
        using var ctx = Context();
        var data = SignalChart.Build(4,
            [new("coder", "var(--ss-cat-2)", [40, 60, null, 62]), new("chat", "var(--ss-cat-1)", [30, 30, 30, 48]), new("gone", "var(--ss-cat-3)", [20, null, null, null])],
            [new("node-a", [10, 85, null, 40])]);

        var cut = ctx.Render<SignalChart>(p => p.Add(x => x.Data, data).Add(x => x.WindowLabel, "15 min").Add(x => x.ColumnSeconds, 5));

        // The axis top is a round number above the highest total (62 + 48 = 110).
        Assert.Equal(200, data.Max);
        Assert.Equal("200", cut.Find("[data-testid=signal-max]").TextContent);
        Assert.Contains("stacked per model, last 15 min", cut.Find("[data-testid=signal-chart]").GetAttribute("aria-label"), StringComparison.Ordinal);
        // Under the chart: each model with its colour and its figures.
        // "now" is the newest reading: a model whose samples stopped three steps ago has none, whatever it ran at before.
        Assert.Equal(["62", "54", "62", "48", "34.5", "48", "—", "20", "20"], cut.FindAll("[data-testid=signal-legend] .c-num").Select(n => n.TextContent));
        Assert.Equal("color:var(--ss-cat-2)", cut.Find("[data-testid=signal-legend] .c-sw").GetAttribute("style"));
        // The strip: one cell per column, the one above 80 % marked, the moment without a reading empty.
        var heat = cut.Find("[data-testid=signal-heat]");
        Assert.Equal("GPU use per node, one cell per 5 s, marked above 80 %", heat.GetAttribute("aria-label"));
        var cells = heat.QuerySelectorAll(".c-cells i");
        Assert.Equal(4, cells.Length);
        Assert.Equal("--p:10", cells[0].GetAttribute("style"));
        Assert.Contains("c-hot", cells[1].ClassList);
        Assert.Equal("--p:0", cells[2].GetAttribute("style"));
        // The same numbers as a table for a screen reader.
        Assert.Equal(["coder, tok/s", "chat, tok/s", "gone, tok/s", "node-a, GPU %"], cut.FindAll("[data-testid=signal-table] tbody th").Select(th => th.TextContent));
    }

    [Fact]
    public void SignalChart_WithNothingToPlot_SaysWhy_AndOffersTheNextStep_ButKeepsTheGpuStrip()
    {
        using var ctx = Context();
        var data = SignalChart.Build(4, [], [new("node-b · GPU 0", [20, 22, 24, 21])]);

        var cut = ctx.Render<SignalChart>(p => p.Add(x => x.Data, data)
            .Add(x => x.EmptyTitle, "No generation to plot").Add(x => x.EmptyText, "The Ready model is an embedding model.")
            .Add(x => x.EmptyAction, "Open Models").Add(x => x.EmptyHref, "models"));

        var empty = cut.Find("[data-testid=signal-empty]");
        Assert.Contains("No generation to plot", empty.TextContent, StringComparison.Ordinal);
        Assert.Contains("The Ready model is an embedding model.", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal("models", empty.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=signal-chart]"));
        Assert.NotNull(cut.Find("[data-testid=signal-heat]"));
    }

    [Fact]
    public void SignalChart_MarksWhereReadingsBegin_OnTheFullScaleOfTheWindow_AndListsTheGpusUnderThePlot()
    {
        using var ctx = Context();
        // Five columns; the first reading of any series is in the third (the master started part way through the window).
        var data = SignalChart.Build(5, [new("chat", "var(--ss-cat-1)", [null, null, 30, 40, 50])], [new("demo-pc · GPU 0", [null, null, 20, 30, 40])]);

        var cut = ctx.Render<SignalChart>(p => p.Add(x => x.Data, data).Add(x => x.WindowLabel, "15 min").Add(x => x.ColumnSeconds, 5));

        Assert.Equal(0.5, cut.Instance.BeginFraction);
        Assert.Equal("150", cut.Find("[data-testid=signal-begin-mark]").GetAttribute("x1"));
        var label = cut.Find("[data-testid=signal-begin]");
        Assert.Equal("readings begin", label.TextContent);
        Assert.Equal("left:50%", label.GetAttribute("style"));
        Assert.Contains("on the full scale of the window. Readings begin part way through the window.", cut.Find("[data-testid=signal-chart]").GetAttribute("aria-label"), StringComparison.Ordinal);
        // The GPU strips sit in the plot, on the chart's time axis, and their figures are listed beside the models'.
        Assert.NotNull(cut.Find(".c-ov-plot [data-testid=signal-heat]"));
        Assert.Equal(["40 %", "30 %", "40 %"], cut.FindAll("[data-testid=signal-gpu-legend] .c-num").Select(n => n.TextContent));
        // A swatch marks only a model drawn in the chart (common change 29): the GPU's row is its name and figures.
        Assert.Equal("demo-pc · GPU 0", cut.Find("[data-testid=signal-gpu-legend] .c-clip").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=signal-gpu-legend] .c-sw"));
        Assert.Single(cut.FindAll("[data-testid=signal-legend] .c-sw"));

        // Readings from the window's left edge: no mark.
        var full = SignalChart.Build(3, [new("chat", "var(--ss-cat-1)", [10, 20, 30])], []);
        var whole = ctx.Render<SignalChart>(p => p.Add(x => x.Data, full).Add(x => x.WindowLabel, "15 min"));
        Assert.Null(whole.Instance.BeginFraction);
        Assert.Empty(whole.FindAll("[data-testid=signal-begin-mark], [data-testid=signal-begin], [data-testid=signal-gpu-legend]"));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(7, 10)]
    [InlineData(110, 200)]
    [InlineData(480, 500)]
    [InlineData(1000, 1000)]
    public void SignalChart_AxisTopIsARoundNumber(double total, double expected) =>
        Assert.Equal(expected, SignalChart.NiceCeiling(total));

    // ---------- LineChart: both looks ----------

    private static List<LineChartSeries> TwoLines() =>
    [
        new("Running", "var(--ss-series-1)", [new(T0, 2), new(T0.AddSeconds(5), 3)]),
        new("Waiting", "var(--ss-series-2)", [new(T0, 0), new(T0.AddSeconds(5), 1)]),
    ];

    [Fact]
    public void LineChart_InsideARebuiltPage_DrawsThePlotWithItsAxis_TheKeyUnderIt_AndHelpAsTheInfoButton()
    {
        using var ctx = Context();

        var cut = ctx.Render<LineChart>(p => p
            .Add(x => x.Title, "Running · waiting").Add(x => x.Unit, "requests").Add(x => x.Series, TwoLines())
            .Add(x => x.Help, "Requests the engine holds.").Add(x => x.Note, "From the engine's counters."));

        var chart = cut.Find("[data-testid='line-chart-running-·-waiting']");
        Assert.Equal("group", chart.GetAttribute("role"));
        Assert.Equal("Running · waiting", chart.QuerySelector("b")!.TextContent);
        Assert.Contains("requests", chart.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("figure.chart")); // not the classic figure
        // The axis carries the top and the bottom of what is drawn.
        Assert.Equal(["3", "0"], chart.QuerySelectorAll(".c-ax span").Select(s => s.TextContent));
        // The second line is dashed, in the plot and in the key, so colour is not the only way to tell them apart.
        var paths = chart.QuerySelectorAll("svg.c-chart path");
        Assert.Equal(2, paths.Length);
        Assert.DoesNotContain("c-dash", paths[0].ClassList);
        Assert.Contains("c-dash", paths[1].ClassList);
        var key = chart.QuerySelectorAll(".c-legend > span");
        Assert.Equal(["Running 3", "Waiting 1"], key.Select(k => string.Join(' ', k.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
        Assert.Contains("c-dash", key[1].QuerySelector("line")!.ClassList);
        // Help is the (i) button; the note is a line under the plot; the table repeats the numbers.
        Assert.Equal("Help: Running · waiting", chart.QuerySelector(".c-help button")!.GetAttribute("aria-label"));
        Assert.Contains("Requests the engine holds.", chart.QuerySelector(".c-tip")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("From the engine's counters.", chart.TextContent, StringComparison.Ordinal);
        Assert.Equal(2, chart.QuerySelectorAll(".c-sr table tbody tr").Length);
        Assert.Contains("Running 3 requests · Waiting 1 requests", chart.QuerySelectorAll("rect title")[^1].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void LineChart_InsideARebuiltPage_WithNoSamples_SaysWhatIsMissing()
    {
        using var ctx = Context();

        var cut = ctx.Render<LineChart>(p => p
            .Add(x => x.Title, "TTFT p95").Add(x => x.Unit, "s").Add(x => x.Series, [new LineChartSeries("TTFT p95", "red", [])])
            .Add(x => x.EmptyText, "No requests finished in the last 15 min"));

        Assert.Equal("No requests finished in the last 15 min", cut.Find("[data-testid=line-chart-ttft-p95-empty]").TextContent);
        Assert.Empty(cut.FindAll("svg.c-chart"));
    }

    [Fact]
    public void LineChart_OutsideAScope_DrawsTheSamePlot()
    {
        // Phase 8: the classic figure is gone, so a chart rendered with no CPage or CScope around it is option C's too.
        using var ctx = Context();

        var cut = ctx.Render<LineChart>(p => p.Add(x => x.Title, "Throughput").Add(x => x.Unit, "tok/s").Add(x => x.Series, TwoLines()));

        var chart = cut.Find("[data-testid=line-chart-throughput]");
        Assert.Equal("Throughput", chart.QuerySelector("b")!.TextContent);
        Assert.Contains("tok/s", chart.TextContent, StringComparison.Ordinal);
        Assert.Equal(2, chart.QuerySelectorAll("svg.c-chart path").Length);
        Assert.Empty(cut.FindAll("figure.chart, .chart-line"));
    }

    // ---------- Fleet totals ----------

    // Noon UTC: the same day in every time zone the tests run in (the date is the controller's local time).
    private static readonly DateTimeOffset Since = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FleetTotals_PrintEachFigureWithItsUnit_AndSayWhatIsNotCounted()
    {
        using var ctx = Context();
        var now = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

        var cut = ctx.Render<FleetStatsPanel>(p => p
            .Add(x => x.Requests, 1_840_000L).Add(x => x.TokensToday, 9_600_000d).Add(x => x.CrashFree, TimeSpan.FromDays(2.4)).Add(x => x.CrashedEver, true)
            .Add(x => x.CountingSince, Since).Add(x => x.Routed, 133_823L).Add(x => x.Failed, 2_007L).Add(x => x.Now, now));

        Assert.Equal("Fleet totals", cut.Find("h2").TextContent);
        Assert.Equal("whole fleet · never scoped", cut.Find(".c-note").TextContent);
        string Part(string id, string part) => cut.Find($"[data-testid=fleet-{id}-{part}]").TextContent;
        string Tile(string id) => $"{Part(id, "value")}|{Part(id, "unit")}|{Part(id, "detail")}";
        Assert.Equal("1.84|M req|since 3 Nov", Tile("requests"));
        // XC-09: the one date format, whole, in the tooltip; the tile has room for its day only.
        Assert.Equal($"since {UiFormat.ShortDate(Since, now)}", cut.Find("[data-testid=fleet-requests-detail]").GetAttribute("title"));
        Assert.StartsWith("since 3 Nov ", cut.Find("[data-testid=fleet-requests-detail]").GetAttribute("title"), StringComparison.Ordinal);
        Assert.Equal("9.6|M|today", Tile("tokens-today"));
        Assert.Equal("1.5|%|of 133,823", Tile("failed"));
        Assert.Equal("2|days|since a crash", Tile("crash-free"));
        Assert.Contains("the failed share of the requests routed since the master started", cut.Find(".c-ovt-figs").GetAttribute("aria-label"), StringComparison.Ordinal);

        // A host that does not count, and a router that has routed nothing: a dash with the reason, never a zero.
        var none = ctx.Render<FleetStatsPanel>(p => p.Add(x => x.Now, now));
        Assert.Equal("—", none.Find("[data-testid=fleet-requests-value]").TextContent);
        Assert.Equal("not counted", none.Find("[data-testid=fleet-requests-detail]").TextContent);
        Assert.False(none.Find("[data-testid=fleet-requests-detail]").HasAttribute("title"));

        // Another year: the year shows, in the line and in the tooltip.
        var lastYear = ctx.Render<FleetStatsPanel>(p => p.Add(x => x.CountingSince, Since).Add(x => x.Now, now.AddYears(1)));
        Assert.Equal("since 3 Nov 2026", lastYear.Find("[data-testid=fleet-requests-detail]").TextContent);
        Assert.Equal("—", none.Find("[data-testid=fleet-failed-value]").TextContent);
        Assert.Equal("none routed", none.Find("[data-testid=fleet-failed-detail]").TextContent);
        Assert.Equal("—", none.Find("[data-testid=fleet-crash-free-value]").TextContent);
    }

    [Theory]
    [InlineData(40, "< 1", "min")]
    [InlineData(90 * 60, "1", "h")]
    [InlineData(26 * 3600, "1", "day")]
    [InlineData(11 * 86400, "11", "days")]
    public void FleetTotals_CrashFree_IsAWholeNumberWithItsUnit(int seconds, string value, string unit)
    {
        using var ctx = Context();

        var cut = ctx.Render<FleetStatsPanel>(p => p.Add(x => x.CrashFree, TimeSpan.FromSeconds(seconds)));

        Assert.Equal(value, cut.Find("[data-testid=fleet-crash-free-value]").TextContent);
        Assert.Equal(unit, cut.Find("[data-testid=fleet-crash-free-unit]").TextContent);
        Assert.Equal("no crash yet", cut.Find("[data-testid=fleet-crash-free-detail]").TextContent);
    }

    // ---------- Service level ----------

    [Fact]
    public void ServiceLevel_SaysWhereEachLevelStandsInAWord_NeverByColourAlone()
    {
        using var ctx = Context();
        List<ServiceLevelPanel.Bar> bars =
        [
            new("availability", "Availability", "Ready of not Stopped", "5 / 5", 1.0),
            new("errors", "Error budget", "under 2 % failed", "50 % left", 0.5),
            new("latency", "Latency", "TTFT p95 under 1 s", "2.4 s", 0.2),
            new("other", "Other", "nothing to measure", "—", null),
        ];

        var cut = ctx.Render<ServiceLevelPanel>(p => p.Add(x => x.Bars, bars).Add(x => x.Note, "15 min · no failure for 6 min").Add(x => x.Help, "What the bars count."));

        Assert.Equal("15 min · no failure for 6 min", cut.Find(".c-note").TextContent);
        Assert.Equal(["on target", "watch", "below target", "not measured"], bars.Select(b => cut.Find($"[data-testid=slo-{b.Key}-word]").TextContent));
        Assert.All(bars, b => Assert.NotNull(cut.Find($"[data-testid=slo-{b.Key}-word] svg")));
        Assert.Equal(["c-ok", "c-busy", "c-bad"], cut.FindAll(".c-meter i").Select(i => i.ClassName));
        Assert.Equal("width:20%", cut.Find("[data-testid=slo-latency-bar] i").GetAttribute("style"));
        Assert.Empty(cut.FindAll("[data-testid=slo-other-bar] i")); // not measured: an empty bar, not a full or a zero one
        Assert.Equal("Latency: 2.4 s, below target", cut.Find("[data-testid=slo-latency-bar]").GetAttribute("aria-label"));
        Assert.Equal("What the bars count.", cut.Find("[data-testid=slo-help-panel]").TextContent);
    }

    [Fact]
    public void ServiceLevel_HasThreeRows_InTheOverviewsWords_AndSaysWhyLatencyHasNoValue()
    {
        using var ctx = Context();
        var bars = ServiceLevelPanel.BarsFor(ready: 4, shouldRun: 6, errorBudgetLeft: 1.0, errorBudgetPercent: 2, ttftP95Seconds: null, ttftTargetMs: 1000);

        var cut = ctx.Render<ServiceLevelPanel>(p => p.Add(x => x.Bars, bars).Add(x => x.Help, ServiceLevelPanel.HelpFor(2, 1000)));

        string Text(string id) => cut.Find($"[data-testid={id}]").TextContent.Trim();
        string Row(string key) => $"{Text($"slo-{key}")} | {Text($"slo-{key}-value")} | {Text($"slo-{key}-word")}";
        Assert.Equal("Availability · Ready of not Stopped | 4 / 6 | watch", Row("availability"));
        Assert.Equal("Error budget · target under 2 % failed | 100 % left | on target", Row("errors"));
        Assert.Equal("Latency · target First token p95 under 1 s | — | no latency samples", Row("latency"));
        Assert.Equal("Latency: —, no latency samples", cut.Find("[data-testid=slo-latency-bar]").GetAttribute("aria-label"));
        // "TTFT" no longer appears on the card (common change 19); the card is never stretched to a neighbour (26).
        Assert.DoesNotContain("TTFT", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("c-ov-fix", cut.Find("[data-testid=service-level]").ClassList);
        Assert.Equal("750 ms", ServiceLevelPanel.TargetText(750));
    }

    // ---------- the model readout ----------

    private static ModelKpis Kpis(double generated, double prompt, double kv = 0.31, LatencyStats? ttft = null) => new(
        Load: new ModelMetrics(3, 0, kv, generated, prompt),
        RequestsPerMinute: 14,
        TimeToFirstToken: ttft,
        InterTokenLatency: null,
        EndToEndLatency: null,
        QueueTime: null,
        PrefixCacheHitRate: 0.64,
        SpecDecodeAcceptanceRate: null,
        PreemptionsPerMinute: 0,
        FinishedByReasonPerMinute: new Dictionary<string, double> { ["stop"] = 13, ["length"] = 1 },
        ToolCallsPerMinute: 3);

    [Fact]
    public void Readout_OfAnEmbeddingModel_LeadsWithItsInputRate_AndWarnsAboveFivePercentFailed()
    {
        using var ctx = Context();
        var view = new ModelReadout.View("embed-small", "example-embed-small", "var(--ss-cat-5)", "node-b GPU 0 · llama.cpp", "Ready", "state-ready", "ready",
            Pooling: true, Kpis(0, 1840, double.NaN, new LatencyStats(0.012, 0.03)), null, new RouterModelStats("example-embed-small", 1000, 60, 0), null, RestartPending: true);

        var cut = ctx.Render<ModelReadout>(p => p.Add(x => x.Model, view).Add(x => x.WindowLabel, "15 min"));

        Assert.Equal("example-embed-small", cut.Find("h2").TextContent);
        Assert.Contains("node-b GPU 0 · llama.cpp", cut.Find("[data-testid=model-where-embed-small]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Input", cut.Find("[data-testid=readout-rate] .c-k").TextContent);
        Assert.Equal("1840", cut.Find("[data-testid=readout-rate-value]").TextContent);
        Assert.Equal("none: embedding model", cut.Find("[data-testid=kpi-gen-tps-embed-small]").TextContent);
        // What the runtime does not report reads "not reported", in the bar and in the list.
        Assert.Contains("not reported", cut.Find("[data-testid=stamina-embed-small]").TextContent, StringComparison.Ordinal);
        Assert.Contains("97 % left", cut.Find("[data-testid=stamina-embed-small]").TextContent, StringComparison.Ordinal); // 30 ms against 1 s
        Assert.Equal("12 / 30 ms", cut.Find("[data-testid=kpi-ttft-embed-small]").TextContent);
        // The page's words (phase 9): First token and Running · queued, never TTFT or "waiting".
        Assert.Equal("Running · queued", cut.Find("[data-testid=readout-load] .c-k").TextContent);
        Assert.DoesNotContain("TTFT", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("waiting", string.Concat(cut.Nodes.Select(n => n.TextContent)), StringComparison.Ordinal);
        Assert.Equal("stop 13 · length 1 /min", cut.Find("[data-testid=kpi-finish-embed-small]").TextContent);
        // A latency the engine did not measure is said in words, never as a pair of dashes (missed.md 20).
        Assert.Equal(3, cut.FindAll("dd").Count(d => d.TextContent == "not measured")); // inter-token, end to end, queue
        Assert.DoesNotContain("— / —", cut.Markup, StringComparison.Ordinal);
        // 60 of 1,000 failed since the master started: said with the mark it crossed and the way to the logs.
        var errors = cut.Find("[data-testid=readout-errors]");
        Assert.Contains("6.0 % of its requests failed since the master started", errors.TextContent, StringComparison.Ordinal);
        Assert.Equal("models/embed-small/logs", errors.QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("A restart is pending", cut.Find("[data-testid=readout-restart-pending]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Readout_WithNoModel_IsClosed_AndHoldsNoPlace()
    {
        using var ctx = Context();

        var cut = ctx.Render<ModelReadout>(p => p.Add(x => x.Model, null));

        Assert.Equal("true", cut.Find("[data-testid=model-readout]").GetAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("[data-testid=model-readout] header, [data-testid=model-readout] footer"));
    }
}
