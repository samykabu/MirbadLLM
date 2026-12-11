using System.Text.RegularExpressions;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The components use <see cref="ObjectLinks"/> for every object address (redesign changes.md 0.2, review XC-02), so a
/// destination changes in one place.
/// </summary>
public sealed partial class ObjectLinksUsageTests
{
    /// <summary>
    /// No component builds one of these addresses by hand, so a destination can change in <see cref="ObjectLinks"/> alone.
    /// (Route templates, the list pages "models" and "nodes", and "models/new" are not object addresses.)
    /// </summary>
    [Fact]
    public void NoComponent_BuildsAnObjectAddressByHand()
    {
        string components = Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "Components");
        var offenders = new List<string>();
        foreach (string file in Directory.EnumerateFiles(components, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f => !f.EndsWith("ObjectLinks.cs", StringComparison.Ordinal)))
        {
            int number = 0;
            foreach (string line in File.ReadLines(file))
            {
                number++;
                if (HandBuiltAddress().IsMatch(line))
                {
                    offenders.Add($"{Path.GetRelativePath(components, file)}:{number}: {line.Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0, "Use ObjectLinks for these addresses:\n" + string.Join("\n", offenders));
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

    /// <summary>An interpolated "models/{…", "nodes/{…", "benchmark-history/{…" or any "jobs?job=" inside a string.</summary>
    [GeneratedRegex("""["'`](models|nodes|benchmark-history)/\{|jobs\?job=|models\?model=""")]
    private static partial Regex HandBuiltAddress();
}
