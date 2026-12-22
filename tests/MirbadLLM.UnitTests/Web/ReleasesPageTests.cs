using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Pki;
using MirbadLLM.UnitTests.Multinode;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000 // underscore test names; the context owns what it renders.

/// <summary>
/// Releases rebuilt in option C (phase 7, changes.md 7.20 to 7.24; OP-08, OP-09, D-21): a paged list beside the notes of one
/// release, search and kind kept in the address, a commit id of any length, a build not in the notes, the agents behind.
/// </summary>
public sealed class ReleasesPageTests : IAsyncDisposable
{
    private static readonly CertificateAuthority Ca = CertificateAuthority.Create();
    private readonly BunitContext _ctx = new();

    public ValueTask DisposeAsync() => _ctx.DisposeAsync();

    private static ReleaseEntry Entry(int number, string commit, int day, string title = "A change", string[]? added = null, string[]? fix = null, string? url = null) => new()
    {
        Number = number, Title = title, Commit = commit, MergedAt = new DateTimeOffset(2026, 12, day, 18, 20, 0, TimeSpan.Zero),
        Added = added ?? [], Fixed = fix ?? [], Url = url,
    };

    [Fact]
    public void ACommitIdOfAnyLength_IsPrintedSafely_AndPullRequestIsOffWithItsReasonWithoutALink()
    {
        _ctx.Services.AddSingleton(new ReleaseNotes(
        [
            Entry(69, "", 4, "Page the job history", fix: ["Paged."]),
            Entry(70, "a1b2c", 5, "Keep the NAS password", fix: ["Kept."]),
            Entry(74, "3d085e2aaaaaaaaa", 9, "Capture suite settings", added: ["Typed."], url: "https://github.com/x/y/pull/74"),
        ]));

        var cut = _ctx.Render<Releases>();

        Assert.Contains("#70 · a1b2c · 5 Dec 18:20", cut.Find("[data-testid=release-70] small").TextContent, StringComparison.Ordinal);
        Assert.Contains("#69 · no commit id · 4 Dec 18:20", cut.Find("[data-testid=release-69] small").TextContent, StringComparison.Ordinal);
        Assert.Contains("#74 · 3d085e2 ·", cut.Find("[data-testid=release-74] small").TextContent, StringComparison.Ordinal);

        // The newest is chosen first: its pull request opens in a new tab.
        var pr = cut.Find("[data-testid=releases-pr]");
        Assert.Equal(("https://github.com/x/y/pull/74", "_blank"), (pr.GetAttribute("href"), pr.GetAttribute("target")));
        // The notes in option C: each kind is a tag with its count, each line ends with its pull request.
        Assert.Equal("Added 1", cut.Find("[data-testid=release-74-notes-added] .c-tag").TextContent);
        Assert.Equal("Typed. #74", cut.Find("[data-testid=release-74-notes-added] li").TextContent);

        cut.Find("[data-testid=release-69]").Click();
        Assert.Equal("Release #69", cut.Find("[data-testid=releases-notes] h2").TextContent);
        Assert.StartsWith("no commit id", cut.Find("[data-testid=releases-notes] .c-note").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=releases-pr]").HasAttribute("disabled"));
        Assert.Equal("the notes carry no link for it", cut.Find("[data-testid=releases-pr-why]").TextContent);
        Assert.Equal(("a1b2c", "no commit id", "no commit id", "3d085e2"), (Releases.Commit("a1b2c"), Releases.Commit(""), Releases.Commit(null), Releases.Commit("3d085e2aaaa")));
    }

    [Fact]
    public void NotesWithAShortOrMissingCommit_AreLoaded_AndNeverMatchABuild()
    {
        string path = Path.Combine(Path.GetTempPath(), "mirbadllm-notes-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, """
            {"entries": [
              {"number": 69, "title": "No commit", "mergedAt": "2026-12-04T10:48:00Z", "commit": null, "changed": ["Paged."]},
              {"number": 70, "title": "Short", "mergedAt": "2026-12-05T14:02:00Z", "commit": "a1b2c", "fixed": ["Kept."]},
              {"number": 74, "title": "Full", "mergedAt": "2026-12-09T18:20:00Z", "commit": "3d085e2aaaaaaaaa", "added": ["Typed."]}]}
            """);
        try
        {
            var notes = ReleaseNotes.Load(path);
            Assert.True(notes.Available);
            Assert.Equal([69, 70, 74], notes.Entries.Select(e => e.Number));
            Assert.Equal("", notes.Entries[0].Commit);
            Assert.Null(notes.Find("a1b2c00"));
            Assert.Equal(74, notes.Find("3d085e2")!.Number);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TheKindAndTheSearch_AreReadFromTheAddress_AndWrittenBackToIt()
    {
        _ctx.Services.AddSingleton(new ReleaseNotes(
        [
            Entry(1, "1111111aaaa", 1, "Nodes report disk", added: ["Free space of the model folder."]),
            Entry(2, "2222222aaaa", 2, "Agent updates", fix: ["One node at a time."]),
            Entry(3, "3333333aaaa", 3, "Backups keep files", fix: ["Keeps 14 backup files."]),
        ]));
        var nav = _ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/releases?kind=fixed&q=backup");

        var cut = _ctx.Render<Releases>();

        // The search reads note lines as well as titles; the kind keeps its choice from the address.
        Assert.Equal("true", cut.Find("[data-testid=releases-kind-fixed]").GetAttribute("aria-pressed"));
        Assert.Equal("backup", cut.Find("[data-testid=releases-find]").GetAttribute("value"));
        Assert.Equal("release-3", Assert.Single(cut.FindAll("[data-testid=releases-list] button")).GetAttribute("data-testid"));
        Assert.Equal("1 of 3 match", cut.Find("[data-testid=releases-list-card] .c-note").TextContent);

        cut.Find("[data-testid=releases-kind-added]").Click();
        Assert.Contains("kind=added", nav.Uri, StringComparison.Ordinal);
        cut.Find("[data-testid=releases-find]").Input("model folder");
        Assert.Contains("q=model%20folder", nav.Uri, StringComparison.Ordinal);
        Assert.Equal("release-1", Assert.Single(cut.FindAll("[data-testid=releases-list] button")).GetAttribute("data-testid"));

        // No match: its own state with the next step; Clear the search takes q out of the address.
        cut.Find("[data-testid=releases-find]").Input("basalt arm");
        Assert.Equal("No release matches \"basalt arm\"", cut.Find("[data-testid=releases-no-match] h2, [data-testid=releases-no-match] h3").TextContent.Trim());
        cut.Find("[data-testid=releases-clear-search]").Click();
        Assert.DoesNotContain("q=", nav.Uri, StringComparison.Ordinal);
        Assert.Single(cut.FindAll("[data-testid=releases-list] button")); // still Added only

        cut.Find("[data-testid=release-1]").Click();
        Assert.Contains("release=1", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void ABuildNotInTheNotes_IsAStateOfItsOwn_AndNoRowIsRunningOrNotDeployed()
    {
        _ctx.Services.AddSingleton(new ReleaseNotes([Entry(1, "1111111aaaa", 1), Entry(2, "2222222aaaa", 2)]));

        var cut = _ctx.Render<Releases>();

        string? rev = ProductVersion.RevisionOf(ProductVersion.Controller);
        Assert.Equal(rev is null ? "this build does not know its commit, so it is in no release" : $"commit {Releases.Commit(rev)} is not in these notes",
            cut.Find("[data-testid=releases-running-detail]").TextContent);
        Assert.Equal("unknown: the build is not in the notes", cut.Find("[data-testid=releases-newer-detail]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=releases-current]"));
        Assert.DoesNotContain("Not deployed yet", cut.Find("[data-testid=releases-list]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=releases-unavailable]"));
    }

    [Fact]
    public void TheRunningBuild_IsTheFirstFigure_ItsRowIsRunning_AndANewerOneIsNotDeployedYet()
    {
        string? rev = ProductVersion.RevisionOf(ProductVersion.Controller);
        if (rev is null)
        {
            return; // a test build without its commit cannot be in notes (ProductVersion.SameBuild says nothing)
        }

        _ctx.Services.AddSingleton(new ReleaseNotes([Entry(1, "1111111aaaa", 1), Entry(2, rev + "00", 2), Entry(3, "3333333aaaa", 3)]));

        var cut = _ctx.Render<Releases>();

        Assert.StartsWith("#2 · ", cut.Find("[data-testid=releases-running-detail]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1", cut.Find("[data-testid=releases-newer-value]").TextContent);
        Assert.Equal("Running", cut.Find("[data-testid=release-2] [data-testid=releases-current]").TextContent.Trim());
        Assert.Contains("Not deployed yet", cut.Find("[data-testid=release-3]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Release #2", cut.Find("[data-testid=releases-notes] h2").TextContent); // the running one is chosen first
    }

    [Fact]
    public void TheAgentsBehind_AreCounted_AndEachHasALineWithItsNodeAndTheUpdateOnNodes()
    {
        string? rev = ProductVersion.RevisionOf(ProductVersion.Controller);
        if (rev is null)
        {
            return; // without its commit the master compares no builds (Nodes shows none outdated either)
        }

        var cache = new FakeStatusCache();
        foreach (var (id, version, state) in new[]
        {
            ("demo-dgx", "1.0.0+" + rev, NodeState.Online), ("demo-edge", "1.0.0+4f0c2a9d81be", NodeState.Online),
            ("demo-dark", "1.0.0+3c9d1e07b5a2", NodeState.Offline), ("demo-new", "1.0.0+3c9d1e07b5a2", NodeState.PendingApproval),
        })
        {
            cache.Nodes[id] = new NodeLiveStatus { NodeId = id, NodeUid = id + "-uid", State = state, AgentVersion = version };
        }

        var admin = new NodeAdminService(new FakeNodeRegistry(), new FakeModelRegistry(), Ca, Options.Create(new NodeApiOptions()),
            Options.Create(new MirbadLLM.Web.Enrollment.EnrollmentOptions()), TimeProvider.System, NullLogger<NodeAdminService>.Instance, cache: cache);
        _ctx.Services.AddSingleton<INodeStatusCache>(cache);
        _ctx.Services.AddSingleton(admin);
        _ctx.Services.AddSingleton(new ReleaseNotes([Entry(1184, "4f0c2a9d81be3f5a", 11), Entry(1190, rev + "00", 18)]));

        var cut = _ctx.Render<Releases>();

        // The figure: 1 of 3 (the pending node is not compared, as on Nodes).
        Assert.Equal(("1", "of 3"), (cut.Find("[data-testid=releases-agents-figure-value]").TextContent, cut.Find("[data-testid=releases-agents-figure-unit]").TextContent));
        Assert.Equal("2 outdated", cut.Find("[data-testid=releases-agents-state]").TextContent.Trim());
        var edge = cut.Find("[data-testid=releases-agent-demo-edge]");
        Assert.Equal("nodes/demo-edge", edge.QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("(#1184, merged 11 Dec 18:20)", edge.TextContent, StringComparison.Ordinal);
        Assert.Equal("nodes", cut.Find("[data-testid=releases-agent-demo-edge-update]").GetAttribute("href"));
        var dark = cut.Find("[data-testid=releases-agent-demo-dark]");
        Assert.Contains("a build not in these notes", dark.TextContent, StringComparison.Ordinal);
        Assert.Contains("It cannot be updated from here now; its page says why", dark.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=releases-agent-demo-new]"));
        Assert.Empty(cut.FindAll("[data-testid=releases-agent-demo-dgx]"));
    }

    [Fact]
    public void TheListIsPaged_SevenRowsFirst_AndThePageIsKeptInTheAddress()
    {
        _ctx.Services.AddSingleton(new ReleaseNotes([.. Enumerable.Range(1, 12).Select(n => Entry(n, $"{n:D7}aaaa", n))]));
        var nav = _ctx.Services.GetRequiredService<NavigationManager>();

        var cut = _ctx.Render<Releases>();

        Assert.Equal(7, cut.FindAll("[data-testid=releases-list] button").Count);
        Assert.Equal("1–7 of 12 releases", cut.Find("[data-testid=releases-pager-range]").TextContent);
        cut.Find("[data-testid=releases-pager-next]").Click();
        Assert.Equal(5, cut.FindAll("[data-testid=releases-list] button").Count);
        Assert.Contains("page=2", nav.Uri, StringComparison.Ordinal);
    }
}
