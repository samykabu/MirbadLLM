using System.Globalization;
using System.Text;
using System.Text.Json;


namespace MirbadLLM.Orchestration.Benchmarking;

internal sealed record ScenarioCatalog(Guid Revision, string Title, string Description, string Prompt, int OutputLimit)
{
    private static readonly ScenarioCatalog Invoice = new(new("f9548a1d-407f-4cae-8504-f1931eed4401"),
        "Read a bilingual invoice", "Extract seven fields from an Arabic–English invoice scan. Weighted accuracy, 10 points.",
        "Read the attached invoice. Return only JSON with invoice_id, issue_date, seller_vat_id, currency, subtotal, vat and total. Use ISO dates and decimal amounts. Preserve leading zeroes. Return null for unreadable fields.", 512);
    private static readonly ScenarioCatalog Ledger = new(new("f9548a1d-407f-4cae-8504-f1931eed4402"),
        "Reconcile two ledgers", "Identify discrepancies between Orders and Payments. Set F1 penalizes missing, wrong and duplicate answers.",
        "Reconcile the Orders and Payments sheets by order ID. Return only a JSON array with order_id, issue and delta_sar. Delta is net paid minus amount due. Use missing, duplicate or underpaid. Include only discrepancies.", 768);
    private static readonly ScenarioCatalog Policy = new(new("f9548a1d-407f-4cae-8504-f1931eed4403"),
        "Find the rule in force", "Compare 4096, 16384 and 65536 token windows. Three trials place the relevant revision early, midway and late. Actual input tokens are measured.",
        "For domestic travel on 15 April 2026, what nightly hotel cap applies? Return JSON with cap_sar, revision, section, earlier_status, later_status and a one-sentence explanation. For each status use superseded, current or future.", 256);
    internal static readonly ScenarioCatalog Game = new(new("f9548a1d-407f-4cae-8504-f1931eed4404"),
        "Build a playable reaction game", "Test offline load, delayed signal, early input, elapsed time and replay. Exercise keyboard and pointer. Rate clarity and playability in blind review.",
        """Create a self-contained index.html reaction timer. Let a player start a round, wait for a randomly delayed signal, then click, tap or press Space. Handle early attempts, show reaction time in milliseconds and allow replay. Use text as well as color. No external assets or network requests. Return JSON {"files":[{"name":"index.html","content":"..."}]}.""", 4096);
    private static readonly ScenarioCatalog Rules = new(new("f9548a1d-407f-4cae-8504-f1931eed4405"),
        "Infer the dispatch rule", "Infer an override and an inclusive threshold from eight examples. Predict six unseen cases. Predictions and evidence are scored separately.",
        "Infer the simplest rule. One yes/no flag can override one integer threshold. Return JSON with predictions (object keyed by parcel ID), urgent_label, express_min_kg (inclusive), zone_matters (boolean), evidence (two training IDs isolating the boundary), and an explanation. Unseen parcels (id,kg,urgent,zone): J,4,yes,east; K,3,no,west; L,5,no,west; M,2,yes,east; N,4,no,north; P,0,no,north.", 512);
    internal static IReadOnlyList<ScenarioCatalog> All { get; } = [Invoice, Ledger, Policy, Game, Rules];
    internal static ScenarioCatalog? Find(Guid revision) => All.FirstOrDefault(p => p.Revision == revision);

    internal IReadOnlyList<int> RecommendedWindows => this == Policy ? [4096, 16384, 65536] : this == Game ? [8192] : [4096];

    internal string PromptFor(int window, int repetition, string? question = null)
    {
        question ??= Prompt;
        int position = (repetition - 1) % 3;
        if (this == Rules)
        {
            string[] rows = ["A,3,no,east,Standard","B,4,no,east,Express","C,3,yes,east,Priority","D,6,yes,west,Priority",
                "E,2,no,west,Standard","F,4,no,west,Express","G,6,no,east,Express","H,1,yes,west,Priority"];
            int shift = position * 3;
            return question + "\nTraining rows (id,kg,urgent,zone,label):\n" + string.Join('\n', rows.Skip(shift).Concat(rows.Take(shift)));
        }
        if (this != Policy) return question;
        string[] sections = ["TR-01 §4 effective January 1, 2026: domestic hotel cap SAR 500.",
            "TR-03 §5 effective May 1, 2026: domestic hotel cap SAR 800."];
        const string applies = "TR-02 §4.2 supersedes TR-01 from April 1, 2026: domestic hotel cap SAR 650.";
        string[] filler = ["Retain a copy of the signed travel request.", "Send meeting invitations through the shared calendar.",
            "Return loan equipment to the regional office.", "Attach the agenda when requesting a meeting room."];
        int count = (Math.Min(window, 65536) - OutputLimit - 256) / 12;
        var packet = new StringBuilder(question).AppendLine();
        for (int i = 0; i <= count; i++)
        {
            if (i == position * count / 2) packet.AppendLine(applies);
            if (i == count / 3) packet.AppendLine(sections[0]);
            if (i == count * 2 / 3) packet.AppendLine(sections[1]);
            if (i < count) packet.AppendLine(filler[i % filler.Length]);
        }
        return packet.ToString();
    }

    internal string? Grade(string output)
    {
        if (this == Game) return null;
        try
        {
            using var doc = ParseAnswer(output);
            var root = doc.RootElement;
            if (this == Ledger)
            {
                if (root.ValueKind != JsonValueKind.Array) return "F1 0% (expected an array)";
                var expected = new HashSet<(string, string, decimal)> { ("O-03", "missing", -80), ("O-07", "duplicate", 45), ("O-11", "underpaid", -10) };
                int hits = 0, n = root.GetArrayLength();
                foreach (var row in root.EnumerateArray())
                    if (Amount(row, "delta_sar") is decimal d && expected.Remove((Field(row, "order_id"), Field(row, "issue"), d))) hits++;
                return FormattableString.Invariant($"F1 {200.0 * hits / (3 + n):0.##}% · {hits} correct of {n} reported, 3 expected");
            }
            if (this == Invoice)
            {
                string date = Field(root, "issue_date");
                string[] formats = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "yyyy/M/d"];
                bool dateOk = DateOnly.TryParseExact(date.Replace(" ", "", StringComparison.Ordinal), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) && parsed == new DateOnly(2026, 4, 17);
                int score = (Field(root, "invoice_id") == "INV-0048" ? 2 : 0) + (Field(root, "seller_vat_id") == "310000000000003" ? 2 : 0)
                    + (Amount(root, "total") == 276 ? 2 : 0) + (dateOk ? 1 : 0) + (Amount(root, "subtotal") == 240 ? 1 : 0) + (Amount(root, "vat") == 36 ? 1 : 0)
                    + (Field(root, "currency").ToUpperInvariant() is "SAR" or "ر.س" or "ريال سعودي" or "﷼" ? 1 : 0);
                return $"{score}/10 weighted invoice points";
            }
            if (this == Policy)
            {
                int score = (Amount(root, "cap_sar") == 650 ? 1 : 0) + (Field(root, "revision") == "TR-02" ? 1 : 0) + (Field(root, "section").TrimStart('§', ' ') == "4.2" ? 1 : 0)
                    + (Field(root, "earlier_status") == "superseded" && Field(root, "later_status") == "future" && Field(root, "explanation").Length > 0 ? 1 : 0);
                return $"{score}/4 policy points";
            }
            string[] ids = ["J", "K", "L", "M", "N", "P"], labels = ["Priority", "Standard", "Express", "Priority", "Express", "Standard"];
            var predictions = Value(root, "predictions");
            int correct = ids.Where((id, i) => Field(predictions, id).Equals(labels[i], StringComparison.OrdinalIgnoreCase)).Count();
            var evidence = Value(root, "evidence");
            var pair = evidence.ValueKind == JsonValueKind.Array ? evidence.EnumerateArray().Select(x => x.ToString()).ToArray() : [];
            int reasoning = (Field(root, "urgent_label").Equals("priority", StringComparison.OrdinalIgnoreCase) ? 1 : 0) + (Amount(root, "express_min_kg") == 4 ? 1 : 0)
                + (Value(root, "zone_matters").ValueKind == JsonValueKind.False ? 1 : 0) + (pair.Length == 2 && pair.Contains("A") && pair.Contains("B") ? 1 : 0);
            return $"{correct}/6 predictions · {reasoning}/4 rule and evidence";
        }
        catch (JsonException) { return "0 · invalid JSON"; }
    }

    private static JsonDocument ParseAnswer(string output)
    {
        try { return JsonDocument.Parse(output); }
        catch (JsonException)
        {
            // Accept one fenced answer with optional commentary. Multiple answers are ambiguous.
            using var reader = new StringReader(output);
            var body = new StringBuilder();
            bool opened = false, closed = false;
            while (reader.ReadLine() is { } line)
            {
                var marker = line.Trim();
                if (!marker.StartsWith("```", StringComparison.Ordinal))
                {
                    if (opened && !closed) body.AppendLine(line);
                }
                else if (!opened && (marker == "```" || marker.Equals("```json", StringComparison.OrdinalIgnoreCase)))
                    opened = true;
                else if (opened && !closed && marker == "```")
                    closed = true;
                else throw;
            }
            if (!closed) throw;
            return JsonDocument.Parse(body.ToString());
        }
    }

    private static JsonElement Value(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value) ? value : default;

    private static string Field(JsonElement obj, string name) =>
        string.Concat((Value(obj, name).ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? "" : Value(obj, name).ToString()).Trim().Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c));

    private static decimal? Amount(JsonElement obj, string name) =>
        decimal.TryParse(Field(obj, name).Replace('٫', '.').Replace('٬', ','), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null;

    internal async Task<IReadOnlyList<ScenarioInput>> InstallInputsAsync(Func<ScenarioInput, ScenarioInputData, Task> save, CancellationToken ct)
    {
        var inputs = new List<ScenarioInput>();
        async Task Add(string id, string resource, string name, string mode, string selection)
        {
            using var stream = typeof(ScenarioCatalog).Assembly.GetManifestResourceStream("scenario." + resource) ?? throw new FileNotFoundException(resource);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct).ConfigureAwait(false);
            var bytes = buffer.ToArray();
            var input = new ScenarioInput(Guid.Parse(id), name, mode, selection);
            var prepared = await ScenarioInputs.PrepareAsync(name, bytes, mode, selection, ct).ConfigureAwait(false);
            await save(input, new(bytes, prepared)).ConfigureAwait(false);
            inputs.Add(input);
        }
        if (this == Invoice) await Add("bedce77e-a7b4-4025-a745-151a53403401", "invoice.png", "invoice.png", "image", "").ConfigureAwait(false);
        if (this == Ledger)
        {
            await Add("bedce77e-a7b4-4025-a745-151a53403402", "ledgers.xlsx", "orders.xlsx", "worksheet", "Orders!A1:B13").ConfigureAwait(false);
            await Add("bedce77e-a7b4-4025-a745-151a53403403", "ledgers.xlsx", "payments.xlsx", "worksheet", "Payments!A1:C13").ConfigureAwait(false);
        }
        return inputs;
    }
}

public sealed partial class BenchmarkStore
{
    private static readonly SemaphoreSlim SuiteInstall = new(1);
    public async Task InstallScenarioSuiteAsync(CancellationToken ct = default)
    {
        await SuiteInstall.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            string directory = Path.Combine(_root, "scenario-revisions");
            string archive = Path.Combine(_root, "scenario-archive");
            var missing = ScenarioCatalog.All.Where(preset =>
                !File.Exists(Path.Combine(directory, $"{preset.Revision:N}.json")) &&
                !File.Exists(Path.Combine(archive, $"{preset.Revision:N}"))).ToArray();
            if (missing.Length == 0) return;

            var existing = (await ReadAllAsync<ScenarioRevision>(directory, ct).ConfigureAwait(false)).Select(revision => revision.Id).ToHashSet();
            string inputDirectory = Path.Combine(_root, "scenario-inputs");
            foreach (var preset in missing)
            {
                if (existing.Contains(preset.Revision)) continue;
                var inputs = await preset.InstallInputsAsync((input, data) =>
                    File.Exists(Path.Combine(inputDirectory, $"{input.Id:N}.json"))
                        ? Task.CompletedTask
                        : WriteAsync(inputDirectory, input.Id.ToString("N"), data, ct), ct).ConfigureAwait(false);
                ReviewCriterion[]? rubric = preset == ScenarioCatalog.Game ? [
                    new("Functional checks","One check passes","Three checks pass","All five checks pass"),
                    new("Clarity","Cannot tell what to do","Cues require interpretation","Cues and feedback are immediately clear"),
                    new("Playability","Cannot complete a round","Playable with hesitation","Keyboard and pointer rounds work smoothly")] : null;
                var revision = new ScenarioRevision(preset.Revision, preset.Revision, DateTimeOffset.UtcNow, preset.Title, preset.Description, preset.Prompt, inputs, null, rubric);
                await WriteAsync(directory, preset.Revision.ToString("N"), revision, ct).ConfigureAwait(false);
            }
        }
        finally { SuiteInstall.Release(); }
    }
}
