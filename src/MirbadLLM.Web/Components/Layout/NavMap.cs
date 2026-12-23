using System.Reflection;
using Microsoft.AspNetCore.Components;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Layout;

/// <summary>How much of the shell a page is drawn in.</summary>
public enum NavFrame
{
    /// <summary>The top bar and the second bar.</summary>
    App,

    /// <summary>The top bar only: the Error and Not found pages, which belong to no goal.</summary>
    Plain,

    /// <summary>No shell: Sign in.</summary>
    Bare,
}

/// <summary>What kind of object a page is about; its name is written at the right end of the second bar.</summary>
public enum NavSubject
{
    /// <summary>The page is a list or a tool, not one object.</summary>
    None,

    /// <summary>A model (its pages are Overview, Settings, Logs, Benchmark, Tune, and its saved runs).</summary>
    Model,

    /// <summary>A node.</summary>
    Node,

    /// <summary>A job on the Evidence Board.</summary>
    Job,
}

/// <summary>One page of a goal, a link in the second bar.</summary>
/// <param name="Key">Stable key ("models", "keys"), unique within its goal.</param>
/// <param name="Label">The name in the menu; the same name is the page's title.</param>
/// <param name="Href">The address, relative to the base (no leading slash).</param>
public sealed record NavItem(string Key, string Label, string Href);

/// <summary>A goal: a link in the top bar and the pages in the second bar under it.</summary>
/// <param name="Key">Stable key ("overview", "serve", "evaluate", "operate", "access", "account", "development").</param>
/// <param name="Label">The name in the top bar.</param>
/// <param name="Icon">The icon's name (<see cref="IconPaths"/>).</param>
/// <param name="Href">Where the goal's link leads, relative to the base.</param>
/// <param name="Items">The goal's pages, in menu order.</param>
/// <param name="InTopBar">False for Account (it is reached from the account menu) and for the development sample.</param>
public sealed record NavGoal(string Key, string Label, string Icon, string Href, IReadOnlyList<NavItem> Items, bool InTopBar = true);

/// <summary>An address that still works and now leads somewhere else in the menu.</summary>
/// <param name="Old">The old address, with its leading slash.</param>
/// <param name="Now">The address it is the same as today, with its leading slash.</param>
/// <param name="Name">The menu name of the page it opens ("Access › API keys").</param>
/// <param name="Keeps">What of the old address is carried over, as Not found prints it.</param>
public sealed record NavAlias(string Old, string Now, string Name, string Keeps = "nothing to keep");

/// <summary>Where an address sits in the menu.</summary>
/// <param name="Goal">The goal marked in the top bar; null for a page that belongs to no goal (Sign in, Error, Not found).</param>
/// <param name="Item">The page marked in the second bar; null when the goal is null.</param>
/// <param name="Frame">How much of the shell the page gets.</param>
/// <param name="Template">The route template that matched ("/models/{Id}/logs"); null when no route matched.</param>
/// <param name="Subject">The kind of object the page is about.</param>
/// <param name="SubjectId">That object's id, unescaped; null when <see cref="Subject"/> is None or the address carries no id.</param>
/// <param name="Rebuilt">True when the page draws option C itself (<see cref="RebuiltPageAttribute"/>): the layout then
/// gives it the bare frame; false for a page a later phase rebuilds, which the layout wraps in the old page frame.</param>
public sealed record NavPlace(NavGoal? Goal, NavItem? Item, NavFrame Frame, string? Template, NavSubject Subject, string? SubjectId, bool Rebuilt)
{
    /// <summary>True when a route of the product matched the address.</summary>
    public bool Found => Template is not null;
}

/// <summary>
/// The one menu of option C (redesign changes.md 0.1 and shell item 1; review XC-01, SH-02): five goals in the top
/// bar and each goal's pages in the second bar. Every routable page of the product has exactly one place here;
/// <c>NavMapTests</c> fails the build when a page has none or when the map names a route that does not exist.
/// <para>The sub-menus follow the design (<c>option-c/_src/build.py</c>, SUBNAV). One of the design's entries has no
/// route: Overview › System messages (a page of the design documents, not of the product). Operate › Add node is a page
/// since phase 6.</para>
/// </summary>
public static class NavMap
{
    /// <summary>Overview.</summary>
    public static readonly NavGoal Overview = new("overview", "Overview", "dashboard", "", [new("fleet", "Fleet now", "")]);

    /// <summary>Serve.</summary>
    public static readonly NavGoal Serve = new("serve", "Serve", "layers", "models",
    [
        new("models", "Models", "models"),
        new("new", "Add model", "models/new"),
        new("install", "Install from recipe", "models/install"),
        new("chat", "Playground", "chat"),
    ]);

    /// <summary>Evaluate. Its link opens the Summary (changes.md 4.28).</summary>
    public static readonly NavGoal Evaluate = new("evaluate", "Evaluate", "gauge", ObjectLinks.EvaluateSummary,
    [
        new("summary", "Summary", ObjectLinks.EvaluateSummary),
        new("run", "Run a suite", "benchmark-jobs"),
        new("evidence", "Evidence Board", "jobs"),
        new("library", "Results library", "benchmarks"),
        new("scenarios", "Scenarios", "scenarios"),
        new("reviews", "Reviews", "scenario-reviews"),
        new("saved", "Saved runs", "benchmark-history"),
        new("publish", "Publishing", "almanac-publisher"),
    ]);

    /// <summary>Operate.</summary>
    public static readonly NavGoal Operate = new("operate", "Operate", "nodes", "nodes",
    [
        new("nodes", "Nodes", "nodes"),
        new("add", "Add node", ObjectLinks.AddNode),
        new("services", "Services", "services"),
        new("backup", "Backups", "backup"),
        new("restore", "Restore", ObjectLinks.Restore),
        new("releases", "Releases", "releases"),
    ]);

    /// <summary>Access.</summary>
    public static readonly NavGoal Access = new("access", "Access", "key", "access",
    [
        new("connect", "Connect", "access"),
        new("keys", "API keys", "access/keys"),
        new("tokens", "Tokens", "access/tokens"),
        new("mcp", "MCP", "access/mcp"),
    ]);

    /// <summary>The account: reached from the account menu, not from the top bar.</summary>
    public static readonly NavGoal Account = new("account", "Account", "user", "profile", [new("profile", "Admin profile", "profile")], InTopBar: false);

    /// <summary>The development sample of the option C parts (<c>/dev/kit</c>, Development only).</summary>
    public static readonly NavGoal Development = new("development", "Development", "layers", "dev/kit", [new("kit", "Option C parts", "dev/kit")], InTopBar: false);

    /// <summary>Every goal; the five of the top bar first, in menu order.</summary>
    public static readonly IReadOnlyList<NavGoal> Goals = [Overview, Serve, Evaluate, Operate, Access, Account, Development];

    /// <summary>The five goals of the top bar, in order.</summary>
    public static readonly IReadOnlyList<NavGoal> TopBar = [.. Goals.Where(g => g.InTopBar)];

    /// <summary>Old addresses that still work (Not found lists them).</summary>
    public static readonly IReadOnlyList<NavAlias> Aliases =
    [
        new("/monitoring", "/", "Overview", "the node and the model in the address"),
        new("/connect", "/access", "Access › Connect"),
        new("/keys", "/access/keys", "Access › API keys"),
        new("/backup?tab=restore", "/restore", "Operate › Restore"),
    ];

    private sealed record Route(string Template, NavGoal? Goal, string? ItemKey, NavFrame Frame = NavFrame.App, NavSubject Subject = NavSubject.None, string? SubjectQuery = null)
    {
        public string[] Segments { get; } = Split(Template);
    }

    // A sub-menu entry that is a view of another entry's route: it is current when the address carries this query pair.
    // "/backup?tab=restore" is the old Restore tab: the Backups page sends it on to "/restore".
    private static readonly (string Template, string Key, string Value, string ItemKey)[] QueryItems = [("/backup", "tab", "restore", "restore")];

    private static readonly Route[] Routes =
    [
        new("/", Overview, "fleet"),
        new("/monitoring", Overview, "fleet"),

        new("/models", Serve, "models"),
        new("/models/new", Serve, "new"),
        new("/models/install", Serve, "install"),
        new("/models/{Id}", Serve, "models", Subject: NavSubject.Model),
        new("/models/{Id}/settings", Serve, "models", Subject: NavSubject.Model),
        new("/models/{Id}/overview", Serve, "models", Subject: NavSubject.Model),
        new("/models/{Id}/logs", Serve, "models", Subject: NavSubject.Model),
        new("/models/{Id}/benchmark", Serve, "models", Subject: NavSubject.Model),
        new("/models/{Id}/tune", Serve, "models", Subject: NavSubject.Model),
        new("/chat", Serve, "chat"),

        new("/evaluate", Evaluate, "summary"),
        new("/benchmark-jobs", Evaluate, "run"),
        new("/jobs", Evaluate, "evidence", Subject: NavSubject.Job, SubjectQuery: "job"),
        new("/benchmarks", Evaluate, "library"),
        new("/scenarios", Evaluate, "scenarios"),
        new("/scenario-reviews", Evaluate, "reviews"),
        new("/benchmark-history", Evaluate, "saved"),
        new("/benchmark-history/{ModelId}", Evaluate, "saved", Subject: NavSubject.Model),
        new("/almanac-publisher", Evaluate, "publish"),

        new("/nodes", Operate, "nodes"),
        new("/nodes/{Id}", Operate, "nodes", Subject: NavSubject.Node),
        new("/add-node", Operate, "add"),
        new("/services", Operate, "services"),
        new("/backup", Operate, "backup"),
        new("/restore", Operate, "restore"),
        new("/releases", Operate, "releases"),

        new("/access", Access, "connect"),
        new("/connect", Access, "connect"),
        new("/access/keys", Access, "keys"),
        new("/keys", Access, "keys"),
        new("/access/tokens", Access, "tokens"),
        new("/access/mcp", Access, "mcp"),

        new("/profile", Account, "profile"),
        new("/dev/kit", Development, "kit"),

        new("/login", null, null, NavFrame.Bare),
        new("/Error", null, null, NavFrame.Plain),
        new("/not-found", null, null, NavFrame.Plain),
    ];

    private static readonly Lazy<HashSet<string>> RebuiltTemplates = new(() => ReadRebuilt(typeof(NavMap).Assembly));

    /// <summary>Every route template the map knows, as written in the pages' <c>@page</c> lines.</summary>
    public static IEnumerable<string> Templates => Routes.Select(r => r.Template);

    /// <summary>
    /// The place of an address. <paramref name="address"/> is an absolute URI, or a path with or without its leading
    /// slash, with or without a query. An address no route matches gets the place of Not found: no goal, the plain
    /// frame, <see cref="NavPlace.Found"/> false.
    /// </summary>
    public static NavPlace Find(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        (string path, string query) = SplitAddress(address);
        string[] segments = Split(path);

        Route? best = null;
        int bestLiterals = -1;
        foreach (var route in Routes)
        {
            if (Matches(route.Segments, segments, out int literals) && literals > bestLiterals)
            {
                best = route;
                bestLiterals = literals;
            }
        }

        if (best is null)
        {
            return new NavPlace(null, null, NavFrame.Plain, null, NavSubject.None, null, IsRebuilt("/not-found"));
        }

        string? itemKey = best.ItemKey;
        foreach (var view in QueryItems)
        {
            if (view.Template == best.Template && string.Equals(QueryValue(query, view.Key), view.Value, StringComparison.OrdinalIgnoreCase))
            {
                itemKey = view.ItemKey;
            }
        }

        string? objectId = best.Subject == NavSubject.None ? null
            : best.SubjectQuery is { } key ? QueryValue(query, key)
            : ParameterValue(best.Segments, segments);
        return new NavPlace(best.Goal, best.Goal?.Items.FirstOrDefault(i => i.Key == itemKey), best.Frame, best.Template, best.Subject,
            string.IsNullOrEmpty(objectId) ? null : objectId, IsRebuilt(best.Template));
    }

    /// <summary>True when the page of <paramref name="template"/> carries <see cref="RebuiltPageAttribute"/>.</summary>
    public static bool IsRebuilt(string template) => RebuiltTemplates.Value.Contains(template);

    /// <summary>
    /// The words at the right end of the second bar: "Serve / Models", or "Serve / Models / example-8b-instruct" with
    /// <paramref name="objectName"/>. The last part is the one a reader prints in bold; a goal with one page that has
    /// the goal's own name is written once.
    /// </summary>
    public static IReadOnlyList<string> Trail(NavPlace place, string? objectName = null)
    {
        ArgumentNullException.ThrowIfNull(place);
        var parts = new List<string>(3);
        if (place.Goal is { } goal)
        {
            parts.Add(goal.Label);
            if (place.Item is { } item && item.Label != goal.Label)
            {
                parts.Add(item.Label);
            }
        }

        if (!string.IsNullOrWhiteSpace(objectName))
        {
            parts.Add(objectName);
        }

        return parts;
    }

    private static HashSet<string> ReadRebuilt(Assembly assembly)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in assembly.GetTypes())
        {
            if (type.GetCustomAttribute<RebuiltPageAttribute>() is not { } mark)
            {
                continue;
            }

            foreach (var route in type.GetCustomAttributes<RouteAttribute>())
            {
                if (mark.Templates.Count == 0 || mark.Templates.Contains(route.Template, StringComparer.OrdinalIgnoreCase))
                {
                    set.Add(route.Template);
                }
            }
        }

        return set;
    }

    private static (string Path, string Query) SplitAddress(string address)
    {
        string rest = address;
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            rest = uri.PathAndQuery;
        }

        int hash = rest.IndexOf('#', StringComparison.Ordinal);
        if (hash >= 0)
        {
            rest = rest[..hash];
        }

        int mark = rest.IndexOf('?', StringComparison.Ordinal);
        return mark < 0 ? (rest, "") : (rest[..mark], rest[(mark + 1)..]);
    }

    private static string[] Split(string path) => path.Split('/', StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string[] template, string[] segments, out int literals)
    {
        literals = 0;
        if (template.Length != segments.Length)
        {
            return false;
        }

        for (int i = 0; i < template.Length; i++)
        {
            if (IsParameter(template[i]))
            {
                continue;
            }

            if (!string.Equals(template[i], segments[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            literals++;
        }

        return true;
    }

    private static bool IsParameter(string segment) => segment.StartsWith('{') && segment.EndsWith('}');

    private static string? ParameterValue(string[] template, string[] segments)
    {
        for (int i = 0; i < template.Length; i++)
        {
            if (IsParameter(template[i]))
            {
                return Uri.UnescapeDataString(segments[i]);
            }
        }

        return null;
    }

    private static string? QueryValue(string query, string key)
    {
        foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=', StringComparison.Ordinal);
            string name = eq < 0 ? pair : pair[..eq];
            if (string.Equals(Uri.UnescapeDataString(name), key, StringComparison.OrdinalIgnoreCase))
            {
                return eq < 0 ? "" : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            }
        }

        return null;
    }
}
