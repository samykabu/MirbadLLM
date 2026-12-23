using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using MirbadLLM.Agent;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;
using MirbadLLM.Web.Demo;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The demo states of option C's phase 7 (deploy/demo/demo.sh): backups, restoring, restored, releases, unlisted, access
/// and updatefail. Each is behind its own word, uses fake values only, and acts through the product's own calls or the
/// Development seed (<see cref="DevSeedOptions"/>), never on a real file.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    [Fact]
    public void DemoBackups_TheBackupFile_IsAProductBackup_WhoseRestoreShowsEveryOutcome()
    {
        string script = Script();
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        BackupDocument backup = BackupService.Parse(File.ReadAllBytes(RepoFile("deploy", "demo", "backups", "fleet.json")));
        Assert.Null(backup.Secrets);
        Assert.All(backup.Models, m => Assert.StartsWith("fake-", m.Id, StringComparison.Ordinal));

        // The copies carry the names of daily runs of this host (the page reads the date from the name), and the master's
        // backup directory is where the script writes them; backups makes it read-only, so the seed's run fails.
        Assert.Equal("demo", backup.HostName);
        Assert.Contains("restore=\"mirbadllm-backup-demo-$stamp.json\"", script, StringComparison.Ordinal);
        Assert.True(BackupDirectory.IsBackupFileName("mirbadllm-backup-demo-20261221-030000.json"));
        Assert.Contains("! has backups || chmod a-w \"$ROOT/backups\"", script, StringComparison.Ordinal);
        Assert.Contains("if has backups; then settings+=(MirbadLLM__DevSeed__BackUp=true); fi", script, StringComparison.Ordinal);

        // The restore the seed starts: every model, each on the node of the same id; the outcomes the page then shows.
        var request = DevSeed.RestoreRequest(backup, ["demo-dgx", "demo-pc"]);
        Assert.Equal(backup.Models.Count, request.ModelIds.Count);
        string[] calm = [.. Regex.Match(script, @"^MODELS=""([^""]+)""$", RegexOptions.Multiline).Groups[1].Value.Split(' ').Select(m => m.Split(':')[0])];
        Assert.Contains("fake-chat-small", calm); // kept: already here
        Assert.Equal("old-pc", backup.Models.Single(m => m.Id == "fake-legacy").Placement!.NodeId); // restored unplaced: no such node
        Assert.DoesNotContain(request.Targets!, t => t.ModelId == "fake-legacy");
        var pcGpus = FakeOf("demo-pc").Gpus.Select(g => g.Uuid).ToList();
        Assert.DoesNotContain(backup.Models.Single(m => m.Id == "fake-vision-old").Placement!.GpuUuids!.Single(), pcGpus); // not restored
        Assert.True(backup.Models.Single(m => m.Id == "fake-translator").AutoStart); // started
        var big = backup.Models.Single(m => m.Id == "fake-big");
        Assert.Equal(big.ModelPath, big.Sources.Single().Folder); // downloads: no such folder on demo-pc
        Assert.All(backup.Models.Where(m => m.Placement?.NodeId == "demo-pc" && m.Id != "fake-vision-old"),
            m => Assert.All(m.Placement!.GpuUuids!, g => Assert.Contains(g, pcGpus)));
        Assert.Equal($"{root}/demo-pc/models", DemoAgent("demo-pc", root).ModelsRoot);

        // The restore is given to the master's last start only, which the restore states force.
        Assert.Contains("${restore:+MirbadLLM__DevSeed__Restore=$restore}", script, StringComparison.Ordinal);
        Assert.Contains("if has attention || has password || has restoring || has restored; then", script, StringComparison.Ordinal);

        // D4: with access, the restore picks the saved token huggingface (by name), so Tokens lists the running restore.
        Assert.Contains("  access_token=MirbadLLM__DevSeed__RestoreToken=huggingface\n", script, StringComparison.Ordinal);
        Assert.Contains("${restore:+${access_token:-}}", script, StringComparison.Ordinal);
    }

    [Fact]
    public void DemoRestoring_FakeBigDownloadsForHours_AndRestoredForSeconds_OnDemoPcOnly()
    {
        string script = Script();
        TimeSpan Time(string state) => TimeSpan.Parse(
            Regex.Match(script, $@"if has {state}; then pc_settings\+=\(MIRBADLLM_AGENT_DevFakeRuntime__DownloadTime=([0-9:]+)\); fi").Groups[1].Value,
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(Time("restoring") >= TimeSpan.FromHours(1));
        Assert.InRange(Time("restored"), TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
        foreach (string node in (string[])["demo-dgx", "demo-pc", "demo-edge", "demo-bad", "demo-dark"])
        {
            Assert.Null(FakeOf(node).DownloadTime);
        }
    }

    [Fact]
    public void DemoReleases_TheNotesListTheRunningBuildAndTheAgentsBuilds_AndUnlistedDropsOnlyTheRunningOne()
    {
        string script = Script();
        string template = File.ReadAllText(RepoFile("deploy", "demo", "release-notes.json")).ReplaceLineEndings("\n");
        Assert.Contains("COPY --chown=1654:1654 deploy/release-notes.json /app/release-notes.json",
            Stage(File.ReadAllText(RepoFile("deploy", "Dockerfile")).ReplaceLineEndings("\n"), "demo"), StringComparison.Ordinal);
        Assert.Contains("sed \"s/\\\"RUNNING\\\"/\\\"$revision\\\"/\" \"$HERE/release-notes.json\"", script, StringComparison.Ordinal);
        Assert.Contains("sed '/\"RUNNING\"/d' \"$HERE/release-notes.json\"", script, StringComparison.Ordinal);

        const string revision = "0123456789ab";
        ReleaseNotes listed = Load(template.Replace("\"RUNNING\"", $"\"{revision}\"", StringComparison.Ordinal));
        ReleaseNotes unlisted = Load(string.Join('\n', template.Split('\n').Where(l => !l.Contains("\"RUNNING\"", StringComparison.Ordinal))));
        Assert.True(listed.Available && unlisted.Available);
        var running = listed.Find(revision);
        Assert.NotNull(running);
        Assert.Contains(listed.Entries, e => e.MergedAt > running.MergedAt); // a newer one, not deployed yet
        Assert.Null(unlisted.Find(revision));
        Assert.Equal(listed.Entries.Count - 1, unlisted.Entries.Count);

        // The builds the other states' agents run are releases of the notes.
        foreach (string node in new[] { "demo-edge", "demo-rack", "demo-bad", "demo-dark" })
        {
            string? agentBuild = ProductVersion.RevisionOf(AgentVersion(node));
            Assert.NotNull(unlisted.Find(agentBuild));
            Assert.True(unlisted.Find(agentBuild)!.MergedAt < running.MergedAt);
        }

        // The preview scripts build these states' image with its commit, as for operate.
        Assert.Contains("for state in operate releases updatefail; do", File.ReadAllText(RepoFile("tools", "ui-check", "preview.sh")), StringComparison.Ordinal);
        Assert.Contains("@('operate', 'releases', 'updatefail')", File.ReadAllText(RepoFile("tools", "ui-check", "preview.ps1")), StringComparison.Ordinal);

        ReleaseNotes Load(string json)
        {
            string path = Path.Combine(Path.GetTempPath(), $"mirbad-notes-{Guid.NewGuid():N}.json");
            File.WriteAllText(path, json);
            try { return ReleaseNotes.Load(path); }
            finally { File.Delete(path); }
        }
    }

    [Fact]
    public void DemoAccess_KeysThroughTheApi_TokensThroughTheSeed_FakeValuesOnly_NoneInALog()
    {
        string script = Script();
        string block = Regex.Match(script, @"^if has access; then\n(  step .*?)^fi$", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value;
        Assert.NotEmpty(block);

        // The seed's tokens, bound as the master binds its environment: valid in Development only, fake values.
        IConfiguration seed = new ConfigurationBuilder().AddInMemoryCollection(
            Regex.Matches(script, @"\b(MirbadLLM__DevSeed__Tokens__[\w-]+)=([^\s)]+)").Select(m => KeyValuePair.Create(
                m.Groups[1].Value.Replace("__", ":", StringComparison.Ordinal), (string?)m.Groups[2].Value))).Build();
        var options = seed.GetSection(DevSeedOptions.SectionName).Get<DevSeedOptions>()!;
        Assert.Equal(["github", "huggingface", "ngc", "old-hf"], options.Tokens!.Keys.Order(StringComparer.Ordinal));
        Assert.All(options.Tokens.Values, v => Assert.Contains("not-a-secret", v, StringComparison.Ordinal));
        DevSeed.Validate(options, new DemoEnvironment("Development"));
        Assert.Throws<InvalidOperationException>(() => DevSeed.Validate(options, new DemoEnvironment("Production")));

        // A model of this state names "huggingface"; runtimes' models name ngc and github (old-hf is named by none).
        var gated = JsonSerializer.Deserialize<ModelDefinition>(File.ReadAllText(RepoFile("deploy", "demo", "fake-gated.json")), DemoJson)!;
        Assert.Equal("huggingface", gated.Container!.SecretEnv!["HF_TOKEN"]);
        Assert.Equal("demo-dgx", gated.Placement!.NodeId);
        Assert.Equal("ngc", Definition("fake-nim").Container!.SecretEnv!["NGC_API_KEY"]);
        Assert.Equal("github", Definition("fake-basalt").Container!.RegistryLogin!.TokenName);

        // Keys through the page's API, two of them revoked; the Inference key is kept for /v1 and printed nowhere.
        Assert.Equal(5, Regex.Count(block, @"new_key ""?[\w ]+""? (Inference|Metrics|McpRead|McpOperator)\b"));
        Assert.Equal(2, Regex.Count(block, @"http POST ""/api/keys/\$\(new_key [^)]+\)/revoke"""));
        Assert.Contains("V1_KEY=\"$created\"", block, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"(echo|printf|step)[^\n]*\$(V1_KEY|created|\{V1_KEY)"), script);
        Assert.Contains("[[ -z \"$V1_KEY\" || \"$2\" != /v1/* ]] || auth=", script, StringComparison.Ordinal);
    }

    [Fact]
    public void DemoUpdatefail_TwoNodesTheAutomaticUpdaterReachesFirst_OneHelperFails_OneAgentGoesQuiet()
    {
        string script = Script();
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        string[] nodes = ["demo-bad", "demo-dark"];
        foreach (string node in nodes)
        {
            AgentOptions agent = DemoAgent(node, root);
            Assert.False(ProductVersion.SameBuild(agent.AgentVersion, "1.0.0+" + new string('a', 12)));
            Assert.Equal($"{root}/{node}/update-helper", FakeOf(node).UpdateHelperMarker);
            // Node ids in order: the automatic updater reaches both before operate's demo-edge (and demo-dgx runs this build).
            Assert.True(string.CompareOrdinal(node, "demo-edge") < 0);
        }

        Assert.Contains("answer_updates demo-bad", script, StringComparison.Ordinal);
        Assert.Contains("answer_updates demo-edge", script, StringComparison.Ordinal);
        Assert.Contains("printf 'operation=%s\\nexit=1\\nlog:\\n%s\\n' \"$op\" \"The demo has no update helper: nothing was installed.\"", script, StringComparison.Ordinal);
        Assert.Contains("touch \"$ROOT/demo-dark/update-helper\"", script, StringComparison.Ordinal);

        // After the master's last start (a restart closes open updates): the switch on, both updates, demo-dark stopped, off.
        string last = script[script.LastIndexOf("start_master ", StringComparison.Ordinal)..];
        int on = last.IndexOf("'{\"automatic\":true}'", StringComparison.Ordinal);
        int quiet = last.IndexOf("kill \"$dark\"", StringComparison.Ordinal);
        int off = last.IndexOf("'{\"automatic\":false}'", StringComparison.Ordinal);
        Assert.True(on > 0 && on < quiet && quiet < off, "automatic updates go on, demo-dark goes quiet, then they go off");
        Assert.True(off < last.IndexOf("touch \"$ROOT/ready\"", StringComparison.Ordinal));
    }

    private static string Script() => File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");

    private static string? AgentVersion(string nodeId) =>
        new ConfigurationBuilder().AddJsonFile(RepoFile("deploy", "demo", $"agent.{nodeId}.json"), optional: false, reloadOnChange: false)
            .Build()["Agent:AgentVersion"];
}
