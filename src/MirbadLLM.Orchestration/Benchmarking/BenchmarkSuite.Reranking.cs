using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed partial class BenchmarkSuite
{
    private static readonly string[] RerankDocuments =
    [
        "The longest river in South America is the Amazon.",
        "Canada's capital city is Ottawa.",
        "Water freezes at zero degrees Celsius at standard pressure.",
    ];

    private static readonly string[] RerankQueries =
    [
        "Which river in South America is longest?",
        "What is the capital of Canada?",
        "At what temperature does water freeze?",
    ];

    private async Task<BenchmarkResult> RunRerankingAsync(BenchmarkTarget target, IProgress<BenchmarkProgress>? progress, CancellationToken ct)
    {
        int repetitions = Math.Max(1, target.Repetitions ?? options.Runs);
        int total = 1 + repetitions * RerankQueries.Length;
        progress?.Report(new BenchmarkProgress("Rerank warm-up", 1, total));
        await RerankOnceAsync(target, "How many degrees Celsius is the freezing point of water?", 2, ct).ConfigureAwait(false);

        var trials = new List<RerankTrial>();
        var windows = new List<RunWindow>();
        for (int i = 0; i < total - 1; i++)
        {
            int relevant = i % RerankQueries.Length;
            string query = RerankQueries[relevant];
            progress?.Report(new BenchmarkProgress("Rerank relevance and latency", i + 2, total));
            var start = _time.GetUtcNow();
            try { trials.Add(await RerankOnceAsync(target, query, relevant, ct).ConfigureAwait(false)); }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or InvalidDataException or OperationCanceledException)
            {
                trials.Add(new(query, null, null, BenchmarkJobResults.PlainCause(ex)));
            }
            windows.Add(new RunWindow(start, _time.GetUtcNow()));
        }

        var noise = await EvaluateNoiseAsync(target, windows, ct).ConfigureAwait(false);
        return new BenchmarkResult([], null, new GuardrailResult(false, "Tool calls do not apply to reranking.", 0, 0, []),
            BuildNoise(target, noise.Windows.Select(w => w.SameMax - 1), noise), Repetitions: repetitions) { Reranking = trials };
    }

    private async Task<RerankTrial> RerankOnceAsync(BenchmarkTarget target, string query, int relevant, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.RequestTimeout);
        long started = Stopwatch.GetTimestamp();
        using var response = await Http(target).PostAsJsonAsync(new Uri(target.BaseUri, "v1/rerank"),
            new { model = target.ServedName, query, documents = RerankDocuments }, JsonOptions, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, timeout.Token).ConfigureAwait(false);
        var results = body;
        if (body.ValueKind == JsonValueKind.Object) body.TryGetProperty("results", out results);
        if (results.ValueKind != JsonValueKind.Array || results.GetArrayLength() != RerankDocuments.Length)
            throw new InvalidDataException("Expected one rerank result per document.");

        var seen = new HashSet<int>();
        var scores = new List<(int Index, double Score)>();
        string scoreField = target.Runtime == RuntimeKind.Sglang ? "score" : "relevance_score";
        foreach (var result in results.EnumerateArray())
        {
            if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("index", out var id) || id.ValueKind != JsonValueKind.Number ||
                !id.TryGetInt32(out int index) || index < 0 || index >= RerankDocuments.Length || !seen.Add(index) ||
                !result.TryGetProperty(scoreField, out var score) || score.ValueKind != JsonValueKind.Number ||
                !score.TryGetDouble(out double value) || !double.IsFinite(value))
                throw new InvalidDataException("Rerank results must contain distinct document indices and finite scores.");
            scores.Add((index, value));
        }

        int relevantRank = 1 + scores.OrderByDescending(x => x.Score).TakeWhile(x => x.Index != relevant).Count();
        return new(query, Stopwatch.GetElapsedTime(started).TotalSeconds, relevantRank);
    }
}
