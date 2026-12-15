using System.Reflection;
using System.Text.RegularExpressions;
using MirbadLLM.Web;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The model editor's help table (changes.md new 9, review MO-13; B 30): every field of the editor, as phase5/fields.md
/// lists them by <c>data-testid</c>, has What it is, Why it matters and an Example, and no help text names one installation.
/// </summary>
public sealed partial class ModelFieldHelpTests
{
    [Fact]
    public void EveryFieldOfTheEditor_HasAHelpEntry()
    {
        var rows = FieldRows();
        Assert.True(rows.Count >= 245, $"phase5/fields.md should list at least the 245 rows of both field files (found {rows.Count}).");

        var missing = rows
            .Where(row => !row.TestIds.Any(HasHelp))
            .Select(row => $"{row.Number} {row.Field} ({string.Join(", ", row.TestIds)})")
            .ToList();

        Assert.True(missing.Count == 0, "Fields without help:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void EveryHelpText_HasAllThreeParts()
    {
        foreach (var (field, help) in AllTexts())
        {
            Assert.False(string.IsNullOrWhiteSpace(help.What), field + ": What");
            Assert.False(string.IsNullOrWhiteSpace(help.Why), field + ": Why");
            Assert.False(string.IsNullOrWhiteSpace(help.Example), field + ": Example");
        }
    }

    [Fact]
    public void NoHelpText_NamesOneInstallation()
    {
        // B 30: "the DGX", "the GB10", "spike S1", "this box", the Phase 0 measurements and the checkpoints of one machine.
        string[] words = ["DGX", "GB10", "spike S1", "this box", "Phase 0", "Ornith", "office PC", "Mac mini", "sm121", "pc-office"];
        var found = AllTexts()
            .SelectMany(t => words.Where(w => $"{t.Help.What} {t.Help.Why} {t.Help.Example}".Contains(w, StringComparison.OrdinalIgnoreCase))
                .Select(w => $"{t.Field}: {w}"))
            .ToList();

        Assert.True(found.Count == 0, string.Join("\n", found));
    }

    [Fact]
    public void Tags_HelpCarriesTheTenBuiltInTagDescriptions()
    {
        string example = ModelFieldHelp.Tags.Example;
        foreach (string tag in new[] { "Chat", "Reasoning", "Tool calling", "Vision", "Multimodal", "Embedding", "Reranker", "Code", "Speculative", "Planner" })
        {
            Assert.Contains(tag + ":", example, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheFiveSharedSettings_HaveOneHelpWhateverTheRuntime()
    {
        Assert.Same(ModelFieldHelp.ContextPerRequest, ModelFieldHelp.ByField["field-max-model-len"]);
        Assert.Same(ModelFieldHelp.ContextPerRequest, ModelFieldHelp.ByField["field-basalt-context"]);
        Assert.Same(ModelFieldHelp.ConcurrentRequests, ModelFieldHelp.ByField["field-max-num-seqs"]);
        Assert.Same(ModelFieldHelp.ConcurrentRequests, ModelFieldHelp.ByField["field-basalt-slots"]);
        Assert.Same(ModelFieldHelp.KvCacheType, ModelFieldHelp.ByField["field-kv-cache-dtype"]);
    }

    private static IEnumerable<(string Field, FieldHelpText Help)> AllTexts() =>
        new[] { typeof(ModelFieldHelp), typeof(LlamaCppFieldHelp), typeof(MlxFieldHelp) }
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(FieldHelpText))
                .Select(f => ($"{type.Name}.{f.Name}", (FieldHelpText)f.GetValue(null)!)));

    /// <summary>An exact id, or an id with a variable part ("placement-runtime-&lt;vllm/llamacpp&gt;") whose fixed start matches a key's.</summary>
    private static bool HasHelp(string testId) =>
        ModelFieldHelp.ByField.ContainsKey(testId) ||
        (testId.Contains('<', StringComparison.Ordinal) && ModelFieldHelp.ByField.Keys.Any(key =>
            key.Contains('<', StringComparison.Ordinal) &&
            string.Equals(key[..key.IndexOf('<', StringComparison.Ordinal)], testId[..testId.IndexOf('<', StringComparison.Ordinal)], StringComparison.Ordinal)));

    private sealed record FieldRow(string Number, string Field, IReadOnlyList<string> TestIds);

    /// <summary>The numbered rows of the three tables of phase5/fields.md: number, field name, the backticked ids of the control column.</summary>
    private static List<FieldRow> FieldRows()
    {
        string path = Path.Combine(RepoRoot(), "docs", "design", "2026-12-redesign", "option-c", "phase5", "fields.md");
        var rows = new List<FieldRow>();
        foreach (string line in File.ReadLines(path))
        {
            var cells = line.Replace("\\|", "/", StringComparison.Ordinal).Split('|');
            if (cells.Length < 6 || !RowNumber().IsMatch(cells[1].Trim()))
            {
                continue;
            }

            // Columns: # | Runtime | (Tab / card) | Field | Control and data-testid | ... ; the field-list tables of Add model
            // and the extra fields have no Tab column, so the control column is the first one holding a backticked id.
            int control = Array.FindIndex(cells, 2, c => Ticked().IsMatch(c));
            if (control < 0)
            {
                continue;
            }

            var ids = Ticked().Matches(cells[control]).Select(m => m.Groups[1].Value).ToList();
            rows.Add(new FieldRow(cells[1].Trim(), cells[control - 1].Trim(), ids));
        }

        return rows;
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("MirbadLLM.slnx not found above the test binaries.");
    }

    [GeneratedRegex(@"^[NX]?\d+$")]
    private static partial Regex RowNumber();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex Ticked();
}
