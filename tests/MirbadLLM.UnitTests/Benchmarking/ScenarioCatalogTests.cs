using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class ScenarioCatalogTests
{
    [Fact]
    public async Task InstallIsRepeatableAndAttachesReviewedFiles()
    {
        var ct = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = root.FullName }));
            await Task.WhenAll(store.InstallScenarioSuiteAsync(ct), store.InstallScenarioSuiteAsync(ct));
            var revisions = await store.ScenarioRevisionsAsync(ct);
            Assert.Equal(5, revisions.Count);
            var workbook = revisions.Single(r => r.Title == "Reconcile two ledgers");
            var sheets = workbook.Inputs!;
            Assert.Equal(2, sheets.Count);
            var orders = await store.ReadInputAsync(sheets[0], ct);
            var payments = await store.ReadInputAsync(sheets[1], ct);
            Assert.Equal(orders.Original, payments.Original);
            Assert.Contains("due_sar", orders.Prepared.Text);
            Assert.Contains("paid_sar", payments.Prepared.Text);
            var invoice = revisions.Single(r => r.Title == "Read a bilingual invoice");
            Assert.StartsWith("data:image/png;base64,", (await store.ReadInputAsync(Assert.Single(invoice.Inputs!), ct)).Prepared.ImageUrl);
            var edited = await store.SaveRevisionAsync(workbook.Id, "My reconciliation", "Private description", "Private prompt", ct);
            var custom = await store.SaveRevisionAsync(null, "My custom scenario", "Private description", "Private prompt", ct);
            store.ArchiveScenario(invoice.Id);

            // A partial restore can retain newer revisions or archive markers without the original revisions.
            File.Delete(Path.Combine(root.FullName, "scenario-revisions", $"{workbook.Revision:N}.json"));
            File.Delete(Path.Combine(root.FullName, "scenario-revisions", $"{invoice.Revision:N}.json"));
            await store.InstallScenarioSuiteAsync(ct);
            revisions = await store.ScenarioRevisionsAsync(ct);
            Assert.Equal(5, revisions.Count);
            Assert.Equal(edited, Assert.Single(revisions, revision => revision.Id == workbook.Id));
            Assert.Contains(custom, revisions);
            Assert.DoesNotContain(revisions, revision => revision.Id == invoice.Id);
            Assert.False(File.Exists(Path.Combine(root.FullName, "scenario-revisions", $"{invoice.Revision:N}.json")));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ScoresOneFencedAnswerWithCommentary()
    {
        var ledger = ScenarioCatalog.All[1];
        const string answer = """[{"order_id":"O-03","issue":"missing","delta_sar":-80}]""";
        string wrapped = $"My analysis\r\n```JSON\r\n{answer}\r\n```\r\nDone.";
        Assert.Equal(ledger.Grade(answer), ledger.Grade(wrapped));
        Assert.Equal(ledger.Grade(answer), ledger.Grade($"```\n{answer}\n```"));
        Assert.Equal("0 · invalid JSON", ledger.Grade(wrapped + "\n" + wrapped));
        Assert.Equal("0 · invalid JSON", ledger.Grade($"```json\n{answer}"));
        Assert.Equal("0 · invalid JSON", ledger.Grade("```json\n[broken]\n```"));
    }

    [Fact]
    public void ScoresFollowTheApprovedKeys()
    {
        var presets = ScenarioCatalog.All;
        Assert.StartsWith("10/10", presets[0].Grade("""{"invoice_id":"INV-0048","issue_date":"١٧/٠٤/٢٠٢٦","seller_vat_id":"310000000000003","currency":"SAR","subtotal":240,"vat":36,"total":"٢٧٦٫٠٠"}"""));
        Assert.StartsWith("F1 50%", presets[1].Grade("""[{"order_id":"O-03","issue":"missing","delta_sar":-80},{"order_id":"O-11","issue":"underpaid","delta_sar":-10},{"order_id":"O-03","issue":"missing","delta_sar":-80},{},{}]"""));
        Assert.StartsWith("4/4", presets[2].Grade("""{"cap_sar":650,"revision":"TR-02","section":"§4.2","earlier_status":"superseded","later_status":"future","explanation":"Only the April revision applies."}"""));
        Assert.Equal("6/6 predictions · 4/4 rule and evidence", presets[4].Grade("""{"predictions":{"J":"Priority","K":"Standard","L":"Express","M":"Priority","N":"Express","P":"Standard"},"urgent_label":"Priority","express_min_kg":4,"zone_matters":false,"evidence":["B","A"]}"""));
        foreach (var preset in presets.Where(p => p != ScenarioCatalog.Game))
        {
            Assert.StartsWith("0", preset.Grade("invalid"));
            Assert.NotNull(preset.Grade("{}"));
        }
        var policy = presets[2];
        int Position(int trial) => policy.PromptFor(4096, trial).IndexOf("TR-02", StringComparison.Ordinal);
        Assert.True(Position(1) < Position(2) && Position(2) < Position(3));
        Assert.True(policy.PromptFor(65536, 1).Length > policy.PromptFor(16384, 1).Length);
        Assert.StartsWith("Edited question", policy.PromptFor(4096, 1, "Edited question"));
        Assert.Contains("TR-02", policy.PromptFor(4096, 1, "Edited question"));
        Assert.NotEqual(presets[4].PromptFor(4096, 1), presets[4].PromptFor(4096, 2));
    }
}
