using System.Text.RegularExpressions;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Guards the phase 0 style decision written at the top of <c>wwwroot/c.css</c>: every class is "c-", an element
/// rule only reaches inside ".c-ui", and the file adds no token and no colour of its own. With these three a rule
/// of option C cannot change a page that is not rebuilt, and the product keeps one set of tokens.
/// </summary>
public sealed partial class CStylesheetTests
{
    private static readonly string[] ProductClasses = ["icon", "icon--lg"];

    [Fact]
    public void EveryClassSelector_HasThePrefix()
    {
        var bad = Selectors()
            .SelectMany(s => ClassName().Matches(StripAttributes(s)).Select(m => (Selector: s, Name: m.Groups[1].Value)))
            .Where(x => !x.Name.StartsWith("c-", StringComparison.Ordinal) && !ProductClasses.Contains(x.Name))
            .Select(x => $".{x.Name} in \"{x.Selector}\"")
            .Distinct()
            .ToList();
        Assert.True(bad.Count == 0, "Class selectors without the c- prefix:\n" + string.Join("\n", bad));
    }

    [Fact]
    public void AnElementOnlySelector_ReachesOnlyInsideTheScope()
    {
        // "h2 { }" would restyle every page. Allowed: ":where(.c-ui) h2", a selector with a c- class, and :root
        // (which only defines --c- sizes).
        var bad = Selectors()
            .Where(s => s != ":root")
            .Where(s => !s.Contains(".c-", StringComparison.Ordinal))
            .ToList();
        Assert.True(bad.Count == 0, "Selectors that reach outside option C:\n" + string.Join("\n", bad));
    }

    [Fact]
    public void TheScopedElementRules_AddNoSpecificity()
    {
        // ".c-ui h2" would beat ".c-btn" on a link drawn as a button; ":where(.c-ui) h2" does not.
        var bare = Selectors().Where(s => BareScope().IsMatch(s) && !s.StartsWith(".c-ui *", StringComparison.Ordinal)).ToList();
        Assert.True(bare.Count == 0, "Element rules scoped with .c-ui in place of :where(.c-ui):\n" + string.Join("\n", bare));
    }

    [Fact]
    public void TheFile_DefinesNoTokenAndNoColourOfItsOwn()
    {
        string css = WithoutComments();
        Assert.DoesNotMatch(TokenDefinition(), css);
        var colours = ColourLiteral().Matches(css).Select(m => m.Value).Distinct().ToList();
        Assert.True(colours.Count == 0, "Colour literals (use the --ss-* tokens): " + string.Join(", ", colours));
        Assert.DoesNotContain("@font-face", css, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFile_IsLoadedAfterAppCss_AndBootstrapIsGone()
    {
        // Phase 8 took Bootstrap out: app.css carries the element base (its reboot) that c.css builds on.
        string app = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "Components", "App.razor"));
        int appCss = app.IndexOf("Assets[\"app.css\"]", StringComparison.Ordinal);
        int c = app.IndexOf("Assets[\"c.css\"]", StringComparison.Ordinal);
        Assert.True(appCss >= 0 && c > appCss, "App.razor must link app.css, then c.css.");
        Assert.DoesNotContain("bootstrap", app, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "wwwroot", "lib", "bootstrap")));

        // What option C relies on from that base: a control never falls back to the system font (BUILD-PHASE0 section 1).
        string appSheet = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "wwwroot", "app.css"));
        Assert.Contains("button, input, optgroup, select, textarea { margin: 0; font-family: inherit; font-size: inherit; line-height: inherit; }",
            appSheet, StringComparison.Ordinal);

        // Blazor writes these two classes itself (ValidationMessage, an Input* control whose field fails), so no markup
        // names them and a scan for unused classes cannot see them.
        Assert.Contains(".validation-message {", appSheet, StringComparison.Ordinal);
        Assert.Contains(".invalid {", appSheet, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDesignsParts_AreAllThere()
    {
        // A spot check that the port kept the kit: one class of each section of the design's c.css.
        string css = WithoutComments();
        foreach (string name in new[]
        {
            "c-btn--primary", "c-btn--confirm-danger", "c-why-off", "c-input", "c-seg", "c-switch", "c-topbar", "c-subnav", "c-page",
            "c-pagehead", "c-g", "c-s12", "c-w9", "c-col", "c-card", "c-ch", "c-cb--flush", "c-cf", "c-kv--2", "c-kpis", "c-figs", "c-kpi",
            "c-tbl--nw", "c-tools", "c-pager", "c-badge--failed", "c-st--idle", "c-chip", "c-tag--on", "c-meter", "c-fields", "c-savebar",
            "c-fitcheck", "c-ocard", "c-obar", "c-tabs", "c-stepper", "c-timeline", "c-callout--bad", "c-empty", "c-skel", "c-log",
            "c-dlg--wide", "c-drawer", "c-menu", "c-pop", "c-toast", "c-result", "c-secnav", "c-g--fill", "c-lock",
        })
        {
            Assert.Contains("." + name, css, StringComparison.Ordinal);
        }
    }

    private static List<string> Selectors()
    {
        // Rule heads: the text before each "{" that is not an at-rule and not inside @keyframes.
        string css = WithoutComments();
        var result = new List<string>();
        var stack = new Stack<string>();
        int start = 0;
        for (int i = 0; i < css.Length; i++)
        {
            char ch = css[i];
            if (ch == '{')
            {
                string head = css[start..i].Trim();
                bool atRule = head.StartsWith('@');
                bool inKeyframes = stack.Any(h => h.StartsWith("@keyframes", StringComparison.Ordinal));
                if (!atRule && !inKeyframes)
                {
                    result.AddRange(SplitTopLevel(head));
                }

                stack.Push(head);
                start = i + 1;
            }
            else if (ch == '}')
            {
                stack.Pop();
                start = i + 1;
            }
            else if (ch == ';' && stack.Count > 0 && !stack.Peek().StartsWith('@'))
            {
                start = i + 1;
            }
        }

        Assert.NotEmpty(result);
        return result;
    }

    private static IEnumerable<string> SplitTopLevel(string selectorList)
    {
        int depth = 0;
        int from = 0;
        for (int i = 0; i < selectorList.Length; i++)
        {
            char ch = selectorList[i];
            if (ch is '(' or '[')
            {
                depth++;
            }
            else if (ch is ')' or ']')
            {
                depth--;
            }
            else if (ch == ',' && depth == 0)
            {
                yield return selectorList[from..i].Trim();
                from = i + 1;
            }
        }

        yield return selectorList[from..].Trim();
    }

    private static string StripAttributes(string selector) => AttributeSelector().Replace(selector, "");

    private static string WithoutComments() => Comment().Replace(File.ReadAllText(Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "wwwroot", "c.css")), "");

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

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\.(-?[_a-zA-Z][\w-]*)")]
    private static partial Regex ClassName();

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex AttributeSelector();

    [GeneratedRegex(@"^\.c-ui\s+[a-z*]")]
    private static partial Regex BareScope();

    [GeneratedRegex(@"--ss-[\w-]+\s*:")]
    private static partial Regex TokenDefinition();

    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|\brgba?\(|\bhsla?\(")]
    private static partial Regex ColourLiteral();
}
