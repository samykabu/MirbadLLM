using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MirbadLLM.Agent;
using MirbadLLM.Agent.Fakes;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Enrollment;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The release artifacts (CONTRIBUTING.md, "Cutting a release"): the workflow that publishes a tag, the script that builds
/// and pushes the images, the compose file that pulls them, the release version in the binaries, the demo image and the
/// Markdown notes of the GitHub Release. Read as text like the rest of this class; the two tests that run a script skip
/// themselves without bash or Python.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    private const string ForkGuard = "github.event_name != 'pull_request' || github.event.pull_request.head.repo.full_name == github.repository";

    /// <summary>The image lines of deploy/compose.release.yaml: one variable selects the release of both.</summary>
    private static readonly string[] ReleaseImages =
        ["    image: ghcr.io/samykabu/mirbadllm:${MIRBADLLM_VERSION:-latest}", "    image: ghcr.io/samykabu/mirbadllm-agent:${MIRBADLLM_VERSION:-latest}"];

    [Fact]
    public void ReleaseWorkflow_PublishesOnlyForATag_WithTheForkGuard_AndNoMoreThanItsThreePermissions()
    {
        string workflow = File.ReadAllText(RepoFile(".github", "workflows", "release.yml")).ReplaceLineEndings("\n");

        Assert.Contains("on:\n  push:\n    tags: [\"v*.*.*\"]\n  workflow_dispatch:\n", workflow, StringComparison.Ordinal);
        // The workflow's default is read-only; the one job adds what a release needs and nothing else.
        Assert.Contains("\npermissions:\n  contents: read\n", workflow, StringComparison.Ordinal);
        Assert.Contains("    permissions:\n      contents: write\n      packages: write\n      pull-requests: read\n    env:", workflow, StringComparison.Ordinal);
        // Every job carries ci.yml's guard: a self-hosted runner never runs a fork's code.
        Assert.Equal(RunsOnRegex().Count(workflow), Regex.Count(workflow, @"^    if: " + Regex.Escape(ForkGuard) + "$", RegexOptions.Multiline));
        Assert.Contains("if: " + ForkGuard, File.ReadAllText(RepoFile(".github", "workflows", "ci.yml")), StringComparison.Ordinal);

        // A manual run is the dry run: the login, the push and the GitHub Release need a tag push.
        Assert.Contains("PUBLISH: ${{ github.event_name == 'push' && '1' || '0' }}", workflow, StringComparison.Ordinal);
        Assert.Contains("PUSH: ${{ env.PUBLISH }}", workflow, StringComparison.Ordinal);
        foreach (string step in new[] { "Log in to ghcr.io", "GitHub Release" })
        {
            Assert.Contains($"      - name: {step}\n        if: env.PUBLISH == '1'\n", workflow, StringComparison.Ordinal);
        }

        // The job's token does not stay in the runner's Docker configuration, whatever the build did.
        Assert.Contains("      - name: Log out of ghcr.io\n        if: always() && env.PUBLISH == '1'\n        run: docker logout ghcr.io\n", workflow, StringComparison.Ordinal);
        // The only action is the checkout, pinned to the commit ci.yml uses; everything else is the runner's own tools.
        string[] actions = [.. Regex.Matches(workflow, @"uses: (\S+)").Select(m => m.Groups[1].Value)];
        string checkout = Assert.Single(actions);
        Assert.Matches("^actions/checkout@[0-9a-f]{40}$", checkout);
        Assert.Contains("uses: " + checkout, File.ReadAllText(RepoFile(".github", "workflows", "ci.yml")), StringComparison.Ordinal);
        Assert.Contains("run: bash deploy/release.sh", workflow, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReleaseScript_DryRun_TagsAReleaseThreeWays_APrereleaseOnce_AndPushesAfterTheDemoTest()
    {
        if (ReleaseBash() is not { } bash)
        {
            Assert.Skip("Runs deploy/release.sh: needs bash (Linux, macOS, or Git for Windows).");
            return;
        }

        const string sha = "0123456789abcdef0123456789abcdef01234567";
        Dictionary<string, string> Env(string version, string push) =>
            new() { ["DRY_RUN"] = "1", ["VERSION"] = version, ["PUSH"] = push, ["GITHUB_SHA"] = sha, ["IMAGE_PREFIX"] = "ghcr.io/SomeOwner" };

        var release = await RunAsync(bash, ["deploy/release.sh"], Env("1.2.0", "1"));
        Assert.True(release.Exit == 0, release.Error);
        string[] builds = [.. release.Output.Split('\n').Where(l => l.StartsWith("+ docker buildx build ", StringComparison.Ordinal))];
        // Three images without a push, then the same three with it; the demo test sits between them.
        Assert.Equal(6, builds.Length);
        Assert.All(builds[..3], b => Assert.DoesNotContain(" --push ", b, StringComparison.Ordinal));
        Assert.All(builds[3..], b => Assert.Contains(" --push ", b, StringComparison.Ordinal));
        Assert.True(release.Output.IndexOf("Testing the demo image", StringComparison.Ordinal) < release.Output.IndexOf(" --push ", StringComparison.Ordinal));
        foreach (string image in new[] { "mirbadllm", "mirbadllm-agent", "mirbadllm-demo" })
        {
            // The owner's name in lower case, as a registry path needs it.
            Assert.Contains(builds, b => b.Contains($"-t ghcr.io/someowner/{image}:1.2.0 -t ghcr.io/someowner/{image}:1.2 -t ghcr.io/someowner/{image}:latest ", StringComparison.Ordinal));
        }

        Assert.All(builds, b =>
        {
            // The version next to the commit: the commit stays what the master compares with each agent's.
            Assert.Contains("--build-arg SOURCE_REVISION=0123456789ab --build-arg Version=1.2.0 ", b, StringComparison.Ordinal);
            Assert.Contains(@"--platform linux/amd64\,linux/arm64 ", b, StringComparison.Ordinal);
        });
        Assert.Equal(2, builds.Count(b => b.Contains("-f deploy/Dockerfile --target demo", StringComparison.Ordinal)));
        Assert.Equal(2, builds.Count(b => b.Contains("-f deploy/agent.Dockerfile", StringComparison.Ordinal)));

        // A prerelease moves neither latest nor <major>.<minor>, and nothing is pushed without PUSH=1.
        var candidate = await RunAsync(bash, ["deploy/release.sh"], Env("1.2.0-rc.1", "0"));
        Assert.True(candidate.Exit == 0, candidate.Error);
        Assert.Contains("-t ghcr.io/someowner/mirbadllm:1.2.0-rc.1 --platform", candidate.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(":latest", candidate.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("--push", candidate.Output, StringComparison.Ordinal);

        foreach (string bad in new[] { "v1.2.0", "1.2", "1.2.0+abc", "1.2.0 x" })
        {
            var refused = await RunAsync(bash, ["deploy/release.sh"], Env(bad, "1"));
            Assert.NotEqual(0, refused.Exit);
            Assert.DoesNotContain("docker buildx build", refused.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The pull-based compose file must not drift from the one CI deploys: the same services, ports, volumes and settings,
    /// with the published images in place of the build sections.
    /// </summary>
    [Fact]
    public void ReleaseCompose_IsTheMultinodeCompose_WithThePublishedImages()
    {
        string[] multinode = ComposeLines("compose.multinode.yaml");
        string[] release = ComposeLines("compose.release.yaml");
        static bool IsImage(string line) => line.StartsWith("    image: ", StringComparison.Ordinal);

        Assert.Equal(multinode.Where(l => !IsImage(l)), release.Where(l => !IsImage(l)));
        // One variable selects the release of both images, so the master and its agent are always the same build.
        Assert.Equal(ReleaseImages, release.Where(IsImage));
        Assert.DoesNotContain("build:", File.ReadAllText(RepoFile("deploy", "compose.release.yaml")), StringComparison.Ordinal);
        Assert.Contains("#MIRBADLLM_VERSION=", File.ReadAllText(RepoFile("deploy", ".env.example")), StringComparison.Ordinal);
    }

    /// <summary>
    /// The release version reaches every publish through the <c>Version</c> build argument, which MSBuild reads from the
    /// environment: each stage that publishes declares it before its first publish, and after the restore.
    /// </summary>
    [Theory]
    [InlineData("Dockerfile", 2)]
    [InlineData("agent.Dockerfile", 1)]
    public void Dockerfiles_GiveEveryPublishTheReleaseVersion(string dockerfile, int publishingStages)
    {
        string[] stages = [.. Regex.Split(File.ReadAllText(RepoFile("deploy", dockerfile)).ReplaceLineEndings("\n"), @"^(?=FROM )", RegexOptions.Multiline)
            .Where(s => s.Contains("dotnet publish", StringComparison.Ordinal))];
        Assert.Equal(publishingStages, stages.Length);
        foreach (string stage in stages)
        {
            int version = stage.IndexOf("\nARG Version=\n", StringComparison.Ordinal);
            Assert.True(version > stage.LastIndexOf("dotnet restore", StringComparison.Ordinal), "ARG Version= comes after the restore layer");
            Assert.True(version < stage.IndexOf("dotnet publish", StringComparison.Ordinal), "ARG Version= comes before the first publish");
            // The commit keeps its own argument: it is the build's identity, the version is only its name.
            Assert.Contains("-p:SourceRevisionId=\"${SOURCE_REVISION}\"", stage, StringComparison.Ordinal);
        }
    }

    /// <summary>The runner builds the other architecture without QEMU: nothing runs in a stage of the target platform.</summary>
    [Theory]
    [InlineData("Dockerfile")]
    [InlineData("agent.Dockerfile")]
    public void Dockerfiles_RunNothingOnTheTargetPlatform(string dockerfile)
    {
        foreach (string stage in Regex.Split(File.ReadAllText(RepoFile("deploy", dockerfile)).ReplaceLineEndings("\n"), @"^(?=FROM )", RegexOptions.Multiline)
            .Where(s => s.StartsWith("FROM ", StringComparison.Ordinal) && !s.StartsWith("FROM --platform=$BUILDPLATFORM ", StringComparison.Ordinal)))
        {
            Assert.DoesNotMatch(new Regex(@"^RUN ", RegexOptions.Multiline), stage);
        }
    }

    [Fact]
    public void DemoImage_RunsTheMasterAndTwoFakeNodes_OnLoopback_InDevelopmentOnly()
    {
        string dockerfile = File.ReadAllText(RepoFile("deploy", "Dockerfile")).ReplaceLineEndings("\n");
        string stage = Stage(dockerfile, "demo");
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        Assert.StartsWith("/tmp/", root, StringComparison.Ordinal);

        // The master's files and its agent bundles (the script takes the agent from the Linux bundle), then the demo files.
        Assert.StartsWith("FROM mcr.microsoft.com/dotnet/aspnet:", stage, StringComparison.Ordinal);
        Assert.Contains("COPY --from=build /app .", stage, StringComparison.Ordinal);
        Assert.Contains("COPY --from=agent-bundles /bundles /app/agent-bundles", stage, StringComparison.Ordinal);
        Assert.Contains("COPY deploy/demo/ /opt/mirbadllm-demo/", stage, StringComparison.Ordinal);
        Assert.Contains("ENTRYPOINT [\"bash\", \"/opt/mirbadllm-demo/demo.sh\"]", stage, StringComparison.Ordinal);
        Assert.Contains("USER app", stage, StringComparison.Ordinal);
        Assert.Contains("tar -xzf \"/app/agent-bundles/$rid.tar.gz\"", script, StringComparison.Ordinal);
        // deploy/release.sh waits for this health check before it pushes; the script reports ready last.
        Assert.Contains($"CMD [\"test\", \"-f\", \"{root}/ready\"]", stage, StringComparison.Ordinal);
        Assert.Contains("touch \"$ROOT/ready\"", script, StringComparison.Ordinal);
        // The demo stage is not the last one: a build without --target is still the master image.
        Assert.Contains("\nFROM ", dockerfile[dockerfile.IndexOf(" AS demo\n", StringComparison.Ordinal)..], StringComparison.Ordinal);

        (AgentOptions dgx, AgentOptions pc) = (DemoAgent("demo-dgx", root), DemoAgent("demo-pc", root));
        Assert.NotEqual(dgx.Port, pc.Port);
        Assert.True(dgx.PortRangeEnd < pc.PortRangeStart, "the two nodes' fake models take ports from separate ranges");

        // The master's settings in the script, as configuration.
        IConfiguration master = new ConfigurationBuilder().AddInMemoryCollection(
            Regex.Matches(script, @"^ +(MirbadLLM__\w+)=""?([^""\s]+)""? \\$", RegexOptions.Multiline).Select(m => KeyValuePair.Create(
                m.Groups[1].Value.Replace("__", ":", StringComparison.Ordinal), (string?)m.Groups[2].Value.Replace("$ROOT", root, StringComparison.Ordinal)))).Build();
        var options = new MirbadLLMOptions();
        master.GetSection(MirbadLLMOptions.SectionName).Bind(options);
        Assert.Equal(root + "/master", options.DataPath);
        Assert.Equal(root + "/backups", master.GetSection(BackupOptions.SectionName).Get<BackupOptions>()!.Directory);
        Assert.Equal(root + "/no-hostd.sock", master.GetSection(MirbadLLMOptions.SectionName).Get<HostServicesOptions>()!.HostAgentSocket);

        // demo-dgx enrolls from the bootstrap bundle, demo-pc with the development join-token helper, approved on its own.
        EnrollmentOptions enrollment = master.GetSection(EnrollmentOptions.SectionName).Get<EnrollmentOptions>()!;
        Assert.Equal(dgx.NodeId, master[$"{MirbadLLMOptions.SectionName}:Nodes:BootstrapNodeId"]);
        Assert.Equal(dgx.BootstrapDirectory, enrollment.BootstrapDirectory);
        Assert.Null(pc.BootstrapDirectory);
        Assert.Equal(new Uri($"https://127.0.0.1:{enrollment.Port}"), enrollment.BootstrapEnrollEndpoint);
        Assert.Equal(new Uri($"https://127.0.0.1:{dgx.Port}"), new Uri(enrollment.BootstrapAgentAddress!));
        DevJoinTokenOptions join = master.GetSection(DevJoinTokenOptions.SectionName).Get<DevJoinTokenOptions>()!;
        Assert.Equal(new[] { pc.NodeId }, join.Nodes);
        Assert.True(join.AutoApprove);
        Assert.Equal(root + "/join", join.OutputDirectory);
        // The calm demo keeps the product's enroll limit (DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState checks where a state raises it).
        Assert.Equal(new EnrollmentOptions().RateLimitPermits, enrollment.RateLimitPermits);
        DevJoinTokens.Validate(join, new DemoEnvironment("Development"), dgx.NodeId);
        Assert.Contains("--node-id \"$1\" --state-dir \"$ROOT/$1/state\" --address \"https://127.0.0.1:$2\" ", script, StringComparison.Ordinal);
        Assert.Contains($"\njoin {pc.NodeId} {pc.Port}\n", script, StringComparison.Ordinal);

        // Why the demo is Development: both switches refuse to start anywhere else, and the script says what that means.
        Assert.Contains("export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development", script, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => DevJoinTokens.Validate(join, new DemoEnvironment("Production"), dgx.NodeId));
        // Every model the script adds is placed on one of the two nodes and named as a fake.
        string[][] models = [.. Regex.Match(script, @"^MODELS=""([^""]+)""$", RegexOptions.Multiline).Groups[1].Value.Split(' ').Select(m => m.Split(':'))];
        Assert.NotEmpty(models);
        Assert.All(models, m =>
        {
            Assert.StartsWith("fake-", m[0], StringComparison.Ordinal);
            Assert.Contains(m[1], new[] { dgx.NodeId, pc.NodeId });
        });
    }

    /// <summary>
    /// DEMO_STATES (deploy/demo/demo.sh): the states the calm demo cannot show come from more fake nodes and models, the
    /// product's API and the Development-only seed (DevSeed: tokens, a backup run, a restore), never from product code of
    /// their own, and an image started without the variable runs none of it.
    /// </summary>
    [Fact]
    public async Task DemoStates_AddFakeNodesAndModelsOnly_AndRefuseAnUnknownState()
    {
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        string[] states = [.. Regex.Match(script, @"^ +(\w+(?: \| \w+)+ \| \\\n +\w+(?: \| \w+)+)\) ;;$", RegexOptions.Multiline).Groups[1].Value
            .Replace(" | \\\n", " | ", StringComparison.Ordinal).Split(" | ").Select(s => s.Trim())];
        Assert.Equal(["attention", "takeover", "empty", "firstrun", "recovery", "jobs", "running", "library", "unpaired", "noportal", "runtimes", "operate",
            "backups", "restoring", "restored", "releases", "unlisted", "access", "updatefail", "imagepin"], states);
        // Each state is documented where the script is described and where the preview is.
        string readme = File.ReadAllText(RepoFile("tools", "ui-check", "README.md"));
        Assert.All(states, state =>
        {
            Assert.Matches(new Regex($@"^#   {state} ", RegexOptions.Multiline), script);
            Assert.Contains($"| `{state}` |", readme, StringComparison.Ordinal);
            // A state's steps run only behind its own test.
            Assert.Contains($"has {state}", script, StringComparison.Ordinal);
        });
        Assert.Contains("${DEMO_STATES:+-e \"DEMO_STATES=$DEMO_STATES\"}", File.ReadAllText(RepoFile("tools", "ui-check", "preview.sh")), StringComparison.Ordinal);

        // The third agent file is a development fake on loopback like the other two (DemoAgent checks that it refuses to
        // start outside Development). Its one model port is the port demo-dgx gives the model after its own two: that
        // collision is what makes fake-vision fail to start.
        (AgentOptions dgx, AgentOptions pc, AgentOptions lab) = (DemoAgent("demo-dgx", root), DemoAgent("demo-pc", root), DemoAgent("demo-lab", root));
        string[][] calm = [.. Regex.Match(script, @"^MODELS=""([^""]+)""$", RegexOptions.Multiline).Groups[1].Value.Split(' ').Select(m => m.Split(':'))];
        Assert.Equal(dgx.PortRangeStart + calm.Count(m => m[1] == dgx.NodeId), lab.PortRangeStart);
        Assert.Equal(lab.PortRangeStart, lab.PortRangeEnd);
        Assert.Contains($"start agent-{lab.NodeId} \"$AGENT\" --config \"$HERE/agent.{lab.NodeId}.json\"", script, StringComparison.Ordinal);

        // Every node a state adds listens on its own loopback port, and every model it adds is named as a fake and placed
        // on a demo node. The calm fleet's names stay: the UI checks read them.
        var joins = Regex.Matches(script, @"^ *join (demo-[a-z]+) (\d+)$", RegexOptions.Multiline).Select(m => (Node: m.Groups[1].Value, Port: int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).ToList();
        Assert.Equal(["demo-pc", "demo-mac", "demo-lab", "demo-new", "demo-old", "demo-away", "demo-edge", "demo-rack", "demo-bad", "demo-dark"], joins.Select(j => j.Node));
        Assert.Equal(joins.Count + 1, joins.Select(j => j.Port).Append(dgx.Port).Distinct().Count());
        Assert.Equal((pc.Port, DemoAgent("demo-mac", root).Port, lab.Port), (joins[0].Port, joins[1].Port, joins[2].Port));
        // Every node enrolls once from 127.0.0.1, demo-dgx from its bootstrap bundle and the others with join, within a
        // minute when no real runs sit between them. Above the product's limit of attempts per address a minute (attention
        // and runtimes: 6 nodes) the last join was refused, so the script gives that master one attempt per node, through
        // the product's setting, in both of its starts; at or below the limit it changes nothing.
        Match permits = Regex.Match(script, @"^\(\( \$\{#JOINERS\[@\]\} \+ 2 <= (\d+) \)\) \|\| settings\+=\(""(MirbadLLM__\w+)=\$\(\( \$\{#JOINERS\[@\]\} \+ 2 \)\)""\)$", RegexOptions.Multiline);
        Assert.True(permits.Success, "demo.sh raises the enroll limit for the nodes it joins");
        Assert.Equal(new EnrollmentOptions().RateLimitPermits, int.Parse(permits.Groups[1].Value, CultureInfo.InvariantCulture));
        // The name is the product's setting: bound as the master binds its environment, it sets the enroll limit.
        EnrollmentOptions raised = new ConfigurationBuilder().AddInMemoryCollection([KeyValuePair.Create(permits.Groups[2].Value.Replace("__", ":", StringComparison.Ordinal), (string?)"6")])
            .Build().GetSection(EnrollmentOptions.SectionName).Get<EnrollmentOptions>()!;
        Assert.Equal(6, raised.RateLimitPermits);
        Assert.True(joins.Count + 1 > new EnrollmentOptions().RateLimitPermits, "all states together enroll more nodes than the product's limit");
        Assert.Equal(2, Regex.Count(script, @"^ *start_master ""\$\{settings\[@\]\}"" ", RegexOptions.Multiline));
        var added = Regex.Matches(script, @"^ +add_model (\S+) (\S+) ", RegexOptions.Multiline).Where(m => !m.Groups[1].Value.StartsWith('"')).ToList();
        Assert.Equal(["fake-reasoner", "fake-vision", "fake-embed", "fake-archive", "fake-speech", "fake-ocr"], added.Select(m => m.Groups[1].Value));
        Assert.All(added, m => Assert.Contains(m.Groups[2].Value, new[] { dgx.NodeId, lab.NodeId, "demo-old", "demo-edge" }));
        Assert.DoesNotContain(added, m => calm.Any(c => c[0] == m.Groups[1].Value));

        // jobs writes its records with fixed ids, so the UI check and the pages' notes can name /jobs?job=<id>: each id is in
        // the README. The image's health check and the preview wait long enough for its real runs.
        string[] jobIds = [.. Regex.Matches(script, @"=(00000000-0000-0000-0000-000000d3b\d{3})").Select(m => m.Groups[1].Value)];
        Assert.Equal(5, jobIds.Length);
        Assert.All(jobIds, id => Assert.Contains(id.Replace("-", "", StringComparison.Ordinal), readme, StringComparison.Ordinal));
        int startPeriod = int.Parse(Regex.Match(Stage(File.ReadAllText(RepoFile("deploy", "Dockerfile")).ReplaceLineEndings("\n"), "demo"),
            @"--start-period=(\d+)s").Groups[1].Value, CultureInfo.InvariantCulture);
        int previewWait = int.Parse(Regex.Match(File.ReadAllText(RepoFile("tools", "ui-check", "preview.sh")), @"\+ (\d+) \)\)").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.InRange(startPeriod, 240, previewWait);

        // library files its saved runs, jobs and scenarios under fixed ids for the same reason: each run and job id is in the
        // README, where the other packages look them up.
        string[] runIds = [.. Regex.Matches(script, @"^  refile \w+ \S+ \S+ (\d{8}T\d{6}Z)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value)];
        Assert.Equal(5, runIds.Length);
        string[] libraryJobs = [.. Regex.Matches(script, @"=(00000000-0000-0000-0000-000000d4b\d{3})").Select(m => m.Groups[1].Value)];
        Assert.Equal(2, libraryJobs.Length);
        Assert.All(runIds.Append("20261211T143000Z").Concat(libraryJobs.Select(id => id.Replace("-", "", StringComparison.Ordinal))),
            id => Assert.Contains(id, readme, StringComparison.Ordinal));

        // The demo's users are the Development seed's, with a password that is public: the UI checks sign in with the same one.
        // firstrun starts a master without them.
        string password = Regex.Match(script, @"^DEMO_PASSWORD=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        Assert.Contains($"PASSWORD = \"{password}\"", File.ReadAllText(RepoFile("tools", "ui-check", "signin.py")), StringComparison.Ordinal);
        Assert.Contains("MirbadLLM__DevSeed__UserPassword=\"$users\"", script, StringComparison.Ordinal);
        Assert.Contains("! has firstrun || users=\"\"", script, StringComparison.Ordinal);
        Assert.DoesNotContain("MirbadLLM__AdminPassword=", script, StringComparison.Ordinal);
        // The recovery state is the product's own setting, given to the master's process and nowhere else.
        Assert.Contains("start_master MirbadLLM__Recovery__Mode=FleetRestore", script, StringComparison.Ordinal);

        if (ReleaseBash() is not { } bash)
        {
            Assert.Skip("Runs deploy/demo/demo.sh with a state it refuses: needs bash (Linux, macOS, or Git for Windows).");
            return;
        }

        // A refusal comes before the script touches anything (it would clear its state folder and start a master next).
        foreach (string bad in new[] { "calm", "attention,bogus", "empty attention", "jobs,empty", "empty running", "library empty", "runtimes,empty", "operate,empty",
            "restoring,empty", "restored empty", "access,empty", "updatefail,empty", "restoring,restored", "releases unlisted" })
        {
            var refused = await RunAsync(bash, ["deploy/demo/demo.sh"], new() { ["DEMO_STATES"] = bad });
            Assert.Equal(1, refused.Exit);
            Assert.StartsWith("DEMO_STATES: ", refused.Error, StringComparison.Ordinal);
            Assert.Equal("", refused.Output);
        }
    }

    /// <summary>A demo node's agent.json, checked as the agent checks it at start: the fake runtime, on loopback only.</summary>
    private static AgentOptions DemoAgent(string nodeId, string root)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddJsonFile(RepoFile("deploy", "demo", $"agent.{nodeId}.json"), optional: false, reloadOnChange: false).Build();
        AgentOptions agent = AgentOptions.FromConfiguration(configuration);
        Assert.Equal(nodeId, agent.NodeId);
        Assert.Equal("127.0.0.1", agent.ListenAddress);
        Assert.Equal($"{root}/{nodeId}/state", agent.StateDirectory);
        Assert.Equal($"{root}/{nodeId}/models", agent.ModelsRoot);
        Assert.NotNull(DevFakeRuntime.Configure(configuration, new DemoEnvironment("Development"), agent));
        Assert.Throws<AgentStartupException>(() => DevFakeRuntime.Configure(configuration, new DemoEnvironment("Production"), agent));
        return agent;
    }

    [Fact]
    public async Task ReleaseNotes_Markdown_ListsThePullRequestsOfTheRelease_NewestFirst_ByGroup()
    {
        if (await PythonAsync() is not { } python)
        {
            Assert.Skip("Runs deploy/release-notes.py: needs Python 3.");
            return;
        }

        string dir = Path.Combine(Path.GetTempPath(), "mirbadllm-release-notes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string entries = Path.Combine(dir, "entries.json");
            File.WriteAllText(entries, """
                {"entries": [
                 {"number": 1, "title": "Old", "mergedAt": "2026-01-01T00:00:00Z", "commit": "aaa1", "url": null, "added": ["In the previous release"], "fixed": [], "changed": []},
                 {"number": 2, "title": "Two", "mergedAt": "2026-01-02T00:00:00Z", "commit": "bbb2", "url": null, "added": ["Feature two"], "fixed": ["Fix two"], "changed": []},
                 {"number": 3, "title": "Three", "mergedAt": "2026-01-03T00:00:00Z", "commit": "ccc3", "url": null, "added": ["Feature three"], "fixed": [], "changed": ["Change three"]}
                ]}
                """);
            string commits = Path.Combine(dir, "commits");
            string markdown = Path.Combine(dir, "notes.md");
            string[] args = [RepoFile("deploy", "release-notes.py"), "--repo", "owner/name", "--entries", entries, "--output", Path.Combine(dir, "out.json"), "--commits", commits, "--markdown", markdown];

            // The commits since the previous release, as "git rev-list" prints them.
            File.WriteAllText(commits, "ccc3\nbbb2\nffff\n");
            var run = await RunAsync(python, args, []);
            Assert.True(run.Exit == 0, run.Error);
            Assert.Equal(
                "### Added\n\n- Feature three (#3)\n- Feature two (#2)\n\n### Fixed\n\n- Fix two (#2)\n\n### Changed\n\n- Change three (#3)\n",
                File.ReadAllText(markdown));
            // The image's notes stay the whole history, whatever the release lists.
            Assert.Equal(3, Regex.Count(File.ReadAllText(Path.Combine(dir, "out.json")), "\"number\""));

            File.WriteAllText(commits, "ffff\n");
            run = await RunAsync(python, args, []);
            Assert.True(run.Exit == 0, run.Error);
            Assert.Equal("No release notes were collected for this release.\n", File.ReadAllText(markdown));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- helpers ----

    /// <summary>A compose file's lines without comments, blank lines and <c>build:</c> sections.</summary>
    private static string[] ComposeLines(string file)
    {
        var lines = new List<string>();
        bool build = false;
        foreach (string line in File.ReadAllLines(RepoFile("deploy", file)))
        {
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            build = line == "    build:" || (build && line.StartsWith("      ", StringComparison.Ordinal));
            if (!build)
            {
                lines.Add(line);
            }
        }

        return [.. lines];
    }

    private static readonly string[] ReleaseBashLocations = OperatingSystem.IsWindows()
        ? [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "bash.exe")]
        : ["/bin/bash", "/usr/bin/bash"];

    private static string? ReleaseBash() => ReleaseBashLocations.FirstOrDefault(File.Exists);

    /// <summary>The Python 3 on the PATH, if any (on Windows, <c>python3</c> can be a stub that only opens the Store).</summary>
    private static async Task<string?> PythonAsync()
    {
        foreach (string name in new[] { "python3", "python" })
        {
            try
            {
                var version = await RunAsync(name, ["--version"], []);
                if (version.Exit == 0 && version.Output.StartsWith("Python 3", StringComparison.Ordinal))
                {
                    return name;
                }
            }
            catch (Win32Exception)
            {
                // Not installed under this name.
            }
        }

        return null;
    }

    /// <summary>Runs a program from the repository root and returns its exit code and output.</summary>
    private static async Task<(int Exit, string Output, string Error)> RunAsync(string file, string[] args, Dictionary<string, string> env)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, WorkingDirectory = RepoRoot(),
        };
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var (key, value) in env)
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        Task<string> output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> error = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        return (process.ExitCode, (await output).ReplaceLineEndings("\n"), await error);
    }

    private sealed class DemoEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
