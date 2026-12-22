using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for the Services page.</summary>
public sealed class ServicesPageTests
{
    private const long GiB = 1024L * 1024 * 1024;
    private const long MiB = 1024L * 1024;

    private sealed class FakeHostServiceManager : IHostServiceManager
    {
        public List<HostServiceStatus> Services { get; } = [];

        public bool AgentAvailable { get; set; } = true;

        public List<(string Name, HostServiceAction Action, string? Confirm)> Runs { get; } = [];

        public List<(string Name, bool Enabled, string? Confirm)> Autostarts { get; } = [];

        public List<DiscoveredService> Discovered { get; } = [];

        public List<HostServiceWhitelistAdd> Adds { get; } = [];

        public List<string> Removed { get; } = [];

        public List<(string Name, HostServiceWhitelistUpdate Update)> Updates { get; } = [];

        public string Password { get; set; } = "s3cret";

        public int DiscoverCalls { get; private set; }

        /// <summary>Thrown by RunAsync for the named service (a refusal of the agent, or a fault of the master).</summary>
        public Dictionary<string, Exception> RunFailures { get; } = new(StringComparer.Ordinal);

        /// <summary>Thrown by ListAsync while set (a failed reading).</summary>
        public Exception? ListFailure { get; set; }

        public Task<HostServicesDiscovery> DiscoverAsync(CancellationToken ct = default)
        {
            DiscoverCalls++;
            return Task.FromResult(new HostServicesDiscovery(Discovered.ToList(), AgentAvailable, null, []));
        }

        public Task<HostServiceStatus> AddToWhitelistAsync(HostServiceWhitelistAdd request, CancellationToken ct = default)
        {
            if (request.User?.Identity?.IsAuthenticated != true)
            {
                throw new AdminReauthenticationException(AdminReauthOutcome.LoginRequired, "Sign in to the portal to perform this action.");
            }

            Adds.Add(request);
            var d = Discovered.Single(x => x.Unit == request.Unit);
            int i = Discovered.IndexOf(d);
            Discovered[i] = d with { Managed = true };
            var status = Svc(d.Name, request.DisplayName ?? d.Name, d.Kind, d.State, d.MemoryBytes, d.GpuMemoryBytes, isProtected: request.Protected);
            Services.Add(status);
            return Task.FromResult(status);
        }

        public Task RemoveFromWhitelistAsync(string name, CancellationToken ct = default)
        {
            Removed.Add(name);
            Services.RemoveAll(x => x.Name == name);
            return Task.CompletedTask;
        }

        public Task<HostServiceStatus> UpdateWhitelistAsync(string name, HostServiceWhitelistUpdate request, CancellationToken ct = default)
        {
            var current = Services.Single(x => x.Name == name);
            if (current.Protected && request.Protected == false && request.User?.Identity?.IsAuthenticated != true)
            {
                throw new AdminReauthenticationException(AdminReauthOutcome.LoginRequired, "Sign in to the portal to perform this action.");
            }

            Updates.Add((name, request));
            int i = Services.IndexOf(current);
            Services[i] = current with { Protected = request.Protected ?? current.Protected };
            return Task.FromResult(Services[i]);
        }

        /// <summary>While set, ListAsync waits on it (a reading that has not answered yet).</summary>
        public TaskCompletionSource? ListGate { get; set; }

        public async Task<HostServicesSnapshot> ListAsync(CancellationToken ct = default)
        {
            if (ListGate is { } gate)
            {
                await gate.Task;
            }

            return await ListNowAsync();
        }

        private Task<HostServicesSnapshot> ListNowAsync() =>
            ListFailure is not null
                ? Task.FromException<HostServicesSnapshot>(ListFailure)
                : Task.FromResult(new HostServicesSnapshot(Services.ToList(), AgentAvailable, AgentAvailable ? null : "The host agent is not installed (no socket)."));

        public Task<HostServiceStatus> RunAsync(string name, HostServiceAction action, string? confirm = null, CancellationToken ct = default)
        {
            var s = Services.Single(x => x.Name == name);
            if (RunFailures.TryGetValue(name, out var failure))
            {
                return Task.FromException<HostServiceStatus>(failure);
            }

            if (s.Protected && action != HostServiceAction.Start && confirm != name)
            {
                throw new HostServiceConfirmationRequiredException("needs name");
            }

            Runs.Add((name, action, confirm));
            return Task.FromResult(s);
        }

        public Task<HostServiceStatus> SetAutostartAsync(string name, bool enabled, string? confirm = null, CancellationToken ct = default)
        {
            Autostarts.Add((name, enabled, confirm));
            int i = Services.FindIndex(x => x.Name == name);
            Services[i] = Services[i] with { Autostart = enabled, AutostartDetail = enabled ? "unless-stopped" : "no" };
            return Task.FromResult(Services[i]);
        }
    }

    private static HostServiceStatus Svc(string name, string display, HostServiceKind kind, HostServiceState state,
        long? ram, long? gpu, bool? autostart = true, bool isProtected = false, string? risk = null) =>
        new(name, display, "", kind, kind == HostServiceKind.Container ? name : $"{name}.service", isProtected, risk, state,
            state == HostServiceState.Running ? "running" : "dead", autostart, autostart switch { true => "enabled", false => "disabled", _ => "static" },
            state == HostServiceState.Running ? DateTimeOffset.UtcNow.AddDays(-2).AddHours(-3) : null, ram, gpu);

    private static DiscoveredService Found(string name, string unit, HostServiceKind kind, long? ram, long? gpu = null,
        string description = "", bool managed = false, string? deniedBy = null) =>
        new(name, unit, kind, description, HostServiceState.Running, "running", "enabled", ram, gpu, managed, deniedBy is not null, deniedBy);

    private sealed class FakeReauth(bool enabled) : IAdminReauthenticator
    {
        public bool LoginEnabled => enabled;

        public AdminReauthOutcome Verify(System.Security.Claims.ClaimsPrincipal? user) => AdminReauthOutcome.Verified;
    }

    private static (BunitContext Ctx, FakeHostServiceManager Manager) Setup(bool loginEnabled = true, bool signedIn = true)
    {
        var ctx = new BunitContext();
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin");
        auth.SetClaims(TestAdmin.User.Claims.ToArray());
        if (!signedIn) auth.SetNotAuthorized();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var manager = new FakeHostServiceManager();
        manager.Services.AddRange(
        [
            Svc("comfyui", "ComfyUI", HostServiceKind.System, HostServiceState.Running, (long)(1.6 * GiB), (long)(38.4 * GiB)),
            Svc("lmstudio-server", "LM Studio server", HostServiceKind.User, HostServiceState.Running, 136 * MiB, 0),
            Svc("dgx-dashboard", "DGX Dashboard", HostServiceKind.System, HostServiceState.Failed, null, null, isProtected: true),
            Svc("sharp_wing", "Pangolin tunnel (newt)", HostServiceKind.Container, HostServiceState.Running, 40 * MiB, null, isProtected: true,
                risk: "sharp_wing is the Pangolin tunnel; stopping it can cut remote access to this box."),
            Svc("ss-vllm", "Legacy vLLM (ss-vllm)", HostServiceKind.Container, HostServiceState.Stopped, null, null, autostart: false),
        ]);
        manager.Discovered.AddRange(
        [
            Found("comfyui", "comfyui.service", HostServiceKind.System, (long)(1.6 * GiB), (long)(38.4 * GiB), "ComfyUI", managed: true),
            Found("ollama-embed", "ollama-embed.service", HostServiceKind.System, 4 * GiB, 0, "Ollama embeddings"),
            Found("ssh", "ssh.service", HostServiceKind.System, 17 * MiB, 0, "OpenBSD Secure Shell server", deniedBy: "ssh*"),
            Found("smartmontools", "smartmontools.service", HostServiceKind.System, 2 * MiB, 0, "Self Monitoring and Reporting Technology (SMART) Daemon"),
            Found("pipewire", "pipewire.service", HostServiceKind.User, 12 * MiB, 0, "PipeWire Multimedia Service"),
            Found("grafana", "grafana", HostServiceKind.Container, 300 * MiB, null, "grafana/grafana:11"),
        ]);
        ctx.Services.AddSingleton<IHostServiceManager>(manager);
        ctx.Services.AddSingleton<IAdminReauthenticator>(new FakeReauth(loginEnabled));
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(121, 50)));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry());
        ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        ctx.Services.AddSingleton<MirbadLLM.Web.INodeHostServices>(sp => new MirbadLLM.Web.NodeHostServices(sp)); // the composition's singleton (MN-126)
        return (ctx, manager);
    }

    [Fact]
    public void Renders_KindsStatesMemoryAndUptime()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        Assert.Equal("System service", cut.Find("[data-testid=kind-comfyui]").TextContent);
        Assert.Equal("User service", cut.Find("[data-testid=kind-lmstudio-server]").TextContent);
        Assert.Equal("Container", cut.Find("[data-testid=kind-sharp_wing]").TextContent);

        var comfyState = cut.Find("[data-testid=state-comfyui]");
        Assert.Contains("Running", comfyState.TextContent, StringComparison.Ordinal);
        Assert.NotNull(comfyState.QuerySelector("svg")); // icon + text, never colour alone
        Assert.Contains("Failed", cut.Find("[data-testid=state-dgx-dashboard]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Stopped", cut.Find("[data-testid=state-ss-vllm]").TextContent, StringComparison.Ordinal);

        // RAM and GPU are two columns with the unit in the header (GiB); a dash is "not measured".
        Assert.Equal("1.6", cut.Find("[data-testid=ram-comfyui]").TextContent);
        Assert.Equal("38.4", cut.Find("[data-testid=gpu-comfyui]").TextContent);
        Assert.Equal("0.1", cut.Find("[data-testid=ram-lmstudio-server]").TextContent);
        Assert.Equal("< 0.1", cut.Find("[data-testid=ram-sharp_wing]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=ram-ss-vllm]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=gpu-ss-vllm]").TextContent);
        Assert.Equal("2d 03h", cut.Find("[data-testid=uptime-comfyui]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=uptime-ss-vllm]").TextContent);

        Assert.NotNull(cut.Find("[data-testid=protected-sharp_wing]"));
        Assert.NotNull(cut.Find("[data-testid=start-ss-vllm]"));
        Assert.Empty(cut.FindAll("[data-testid=memory-bar]")); // the five figures replace the headroom bar (changes.md 6.32)
        Assert.Equal("true", cut.Find("[data-testid=autostart-comfyui]").GetAttribute("aria-checked"));
        Assert.Equal("false", cut.Find("[data-testid=autostart-ss-vllm]").GetAttribute("aria-checked"));
        Assert.Equal("Start ComfyUI at boot", cut.Find("[data-testid=autostart-comfyui]").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=host-agent-missing]"));
    }

    [Fact]
    public void StopDialog_StatesTheMemoryEffect()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=stop-comfyui]").Click();

        Assert.Equal("true", cut.Find("[data-testid=service-dialog]").GetAttribute("data-open"));
        Assert.Equal("Stop ComfyUI?", cut.Find("[data-testid=service-dialog] h2").TextContent);
        string effect = cut.Find("[data-testid=service-dialog-effect]").TextContent;
        Assert.Contains("Stopping ComfyUI frees about 40.0 GiB (1.6 GiB RAM + 38.4 GiB GPU).", effect, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=service-dialog-input]"));

        cut.Find("[data-testid=service-dialog-confirm]").Click();

        Assert.Equal([("comfyui", HostServiceAction.Stop, (string?)null)], manager.Runs);
    }

    [Fact]
    public void ProtectedStop_NeedsTheTypedName()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=stop-sharp_wing]").Click();

        Assert.Contains("stopping it can cut remote access", cut.Find("[data-testid=service-dialog-risk]").TextContent, StringComparison.Ordinal);
        var confirm = cut.Find("[data-testid=service-dialog-confirm]");
        Assert.True(confirm.HasAttribute("disabled"));

        cut.Find("[data-testid=service-dialog-input]").Input("sharp");
        Assert.True(cut.Find("[data-testid=service-dialog-confirm]").HasAttribute("disabled"));

        cut.Find("[data-testid=service-dialog-input]").Input("sharp_wing");
        Assert.False(cut.Find("[data-testid=service-dialog-confirm]").HasAttribute("disabled"));
        cut.Find("[data-testid=service-dialog-confirm]").Click();

        Assert.Equal([("sharp_wing", HostServiceAction.Stop, (string?)"sharp_wing")], manager.Runs);
    }

    [Fact]
    public void ProtectedStop_CancelRunsNothing()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=stop-sharp_wing]").Click();
        cut.Find("[data-testid=service-dialog-cancel]").Click();

        Assert.Empty(manager.Runs);
        Assert.Equal("false", cut.Find("[data-testid=service-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void AutostartSwitch_CallsTheManager()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=autostart-ss-vllm]").Click();

        Assert.Equal([("ss-vllm", true, (string?)null)], manager.Autostarts);
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=autostart-ss-vllm]").GetAttribute("aria-checked")));
        Assert.Contains("Autostart for Legacy vLLM (ss-vllm) is now on.", cut.Find("[data-testid=services-notice]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ProtectedAutostartOff_AsksForTheTypedName()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=autostart-sharp_wing]").Click();

        Assert.Empty(manager.Autostarts);
        Assert.Equal("Turn off autostart for Pangolin tunnel (newt)?", cut.Find("[data-testid=service-dialog] h2").TextContent);
        cut.Find("[data-testid=service-dialog-input]").Input("sharp_wing");
        cut.Find("[data-testid=service-dialog-confirm]").Click();

        Assert.Equal([("sharp_wing", false, (string?)"sharp_wing")], manager.Autostarts);
    }

    [Fact]
    public void StaticUnit_AutostartCannotBeToggled()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.Services.Add(Svc("telemetry", "Telemetry", HostServiceKind.System, HostServiceState.Running, MiB, 0, autostart: null));
        var cut = ctx.Render<Services>();

        // Fixed: words, not a switch that cannot be pressed.
        var sw = cut.Find("[data-testid=autostart-telemetry]");
        Assert.Equal("SPAN", sw.TagName);
        Assert.Equal("Fixed · static", sw.TextContent);
    }

    [Fact]
    public void MissingAgent_ShowsInstallInstructionsAndStillListsContainers()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.AgentAvailable = false;
        manager.Services.RemoveAll(s => s.Kind != HostServiceKind.Container);

        var cut = ctx.Render<Services>();

        var callout = cut.Find("[data-testid=host-agent-missing]");
        Assert.Contains("Host agent not installed", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("sudo bash deploy/hostd/install-hostd.sh", cut.Find("[data-testid=host-agent-install]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=service-row-sharp_wing]"));
    }

    [Fact]
    public void TheProductsOwnText_NamesNoThirdPartyProgramAsAnExample()
    {
        // missed 2: the host agent's callout and the unsupported reasons say "system services", not Ollama or ComfyUI.
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.AgentAvailable = false;
        manager.Services.Clear();

        var cut = ctx.Render<Services>();

        string text = cut.Find("[data-testid=host-agent-missing]").TextContent;
        var linux = new NodeCapabilities { Protocol = new ProtocolRange(1, 1), AgentVersion = "1", Os = new NodeOsInfo("linux", "Ubuntu"), Arch = "amd64", Memory = new NodeMemoryInfo(MemoryModel.Unified, 32) };
        foreach (var caps in new NodeCapabilities?[] { null, linux, linux with { Os = new NodeOsInfo("macos", "macOS") }, linux with { Os = new NodeOsInfo("windows", "Windows 11") } })
        {
            text += NodeServices.UnsupportedReason(caps, "node-b");
        }

        foreach (string program in new[] { "Ollama", "LM Studio", "ComfyUI" })
        {
            Assert.DoesNotContain(program, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Loading_ShowsTheManagedCardReading_ThenTheTable()
    {
        // cov 44: until the first reading answers, the Managed card says it is reading (no empty state, no table).
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.ListGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var cut = ctx.Render<Services>();

        Assert.NotNull(cut.Find("[data-testid=services-loading]"));
        Assert.Empty(cut.FindAll("[data-testid=services-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=services-table]"));

        manager.ListGate.SetResult();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=services-table]")), TimeSpan.FromSeconds(10));
        Assert.Empty(cut.FindAll("[data-testid=services-loading]"));
    }

    [Fact]
    public void Empty_ExplainsWhereServicesComeFrom()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.Services.Clear();

        var cut = ctx.Render<Services>();

        Assert.Contains("hostd.json", cut.Find("[data-testid=services-empty]").TextContent, StringComparison.Ordinal);
    }

    // ---- Managed / Discovered tabs, one level; the kind is a filter inside Discovered ----

    [Fact]
    public void Renders_ManagedByDefault_ListsDiscoveredOnceForTheFigure_AndShowsItOnTheSwitch()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        Assert.Equal("true", cut.Find("[data-testid=services-tabs-tab-managed]").GetAttribute("aria-selected"));
        Assert.Contains("Services MirbadLLM may start and stop", cut.Find("[data-testid=services-intro]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid^=discovered-row-]"));
        // Listed once on arrival, for "Found, not managed" (a read; nothing changes); the switch reuses that list.
        Assert.Equal(1, manager.DiscoverCalls);

        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();

        Assert.Equal(1, manager.DiscoverCalls);
        Assert.Contains("Every service and container found", cut.Find("[data-testid=services-intro]").TextContent, StringComparison.Ordinal);
        // Every kind is listed by default (one table with a Kind column); the kind filter narrows it.
        Assert.Equal("true", cut.Find("[data-testid=discovered-kind-all]").GetAttribute("aria-pressed"));
        Assert.NotNull(cut.Find("[data-testid=discovered-group-all]"));
        Assert.Contains("Kind", cut.Find("[data-testid=discovered-group-all] thead").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=managed-system-comfyui]"));
        Assert.Equal("4.0", cut.Find("[data-testid=discovered-ram-system-ollama-embed]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=discovered-gpu-containers-grafana]").TextContent); // a container has no GPU figure
        Assert.Equal("Container", cut.Find("[data-testid=discovered-kind-of-containers-grafana]").TextContent);
        Assert.NotNull(cut.Find("[data-testid=discovered-row-user-pipewire]"));

        cut.Find("[data-testid=discovered-kind-user]").Click();
        Assert.NotNull(cut.Find("[data-testid=discovered-row-user-pipewire]"));
        Assert.Empty(cut.FindAll("[data-testid=discovered-row-containers-grafana]"));
        Assert.DoesNotContain("Kind", cut.Find("[data-testid=discovered-group-user] thead").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=discovered-kind-containers]").Click();
        Assert.NotNull(cut.Find("[data-testid=discovered-row-containers-grafana]"));
        Assert.Contains("kind=containers", ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri, StringComparison.Ordinal);

        // No tabs nested inside Discovered: the kind is a group of pressed buttons.
        Assert.Single(cut.FindAll("[role=tablist]"));
        Assert.Equal("group", cut.Find("[data-testid=discovered-kind]").GetAttribute("role"));
        Assert.Equal("true", cut.Find("[data-testid=discovered-kind-containers]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void TabsAndKindFilter_ShowCounts()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        Assert.Contains("5", cut.Find("[data-testid=services-tabs-tab-managed]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();
        Assert.Contains("6", cut.Find("[data-testid=services-tabs-tab-discovered]").TextContent, StringComparison.Ordinal);
        Assert.Equal("6", cut.Find("[data-testid=discovered-kind-all-count]").TextContent);
        Assert.Equal("4", cut.Find("[data-testid=discovered-kind-system-count]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=discovered-kind-containers-count]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=discovered-kind-user-count]").TextContent);
    }

    [Fact]
    public void Discovered_PutsWhatCanBeAddedFirst_ThenManaged_ThenSystem_EachInTheManagersMemoryOrder_AndFiltersWithinTheChosenKind()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();
        cut.Find("[data-testid=discovered-kind-system]").Click();

        var systemRows = cut.FindAll("[data-testid=discovered-group-system] tbody tr").Select(r => r.GetAttribute("data-testid")).ToList();
        Assert.Equal(["discovered-row-system-ollama-embed", "discovered-row-system-smartmontools", "discovered-row-system-comfyui", "discovered-row-system-ssh"], systemRows);

        cut.Find("[data-testid=discovered-filter]").Input("smart");
        Assert.Single(cut.FindAll("[data-testid=discovered-group-system] tbody tr"));
        Assert.NotNull(cut.Find("[data-testid=discovered-row-system-smartmontools]"));

        // The filter also narrows the other kinds; the no-match state clears the filter.
        cut.Find("[data-testid=discovered-kind-containers]").Click();
        Assert.Contains("Nothing matches", cut.Find("[data-testid=discovered-empty-containers]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=discovered-clear]"));

        cut.Find("[data-testid=discovered-kind-system]").Click();
        cut.Find("[data-testid=discovered-filter]").Input("SHELL");
        Assert.NotNull(cut.Find("[data-testid=discovered-row-system-ssh]")); // matches the description, case-insensitive
    }

    [Fact]
    public void DeniedRows_AreReadOnlyWithTheReason_AndStayVisibleInSystem()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();

        var row = cut.Find("[data-testid=discovered-row-system-ssh]");
        Assert.Equal("true", row.GetAttribute("data-denied"));
        Assert.Empty(row.QuerySelectorAll("button"));
        string reason = cut.Find("[data-testid=denied-system-ssh]").TextContent;
        Assert.Contains("System: cannot be managed", reason, StringComparison.Ordinal);
        Assert.Contains("ssh*", reason, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=denied-system-ssh] svg")); // icon + text
        Assert.NotNull(cut.Find("[data-testid=add-system-smartmontools]"));
    }

    [Fact]
    public void AddDialog_RequiresTheTypedNameWithoutAPasswordPrompt()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();

        cut.Find("[data-testid=add-system-smartmontools]").Click();

        Assert.Equal("true", cut.Find("[data-testid=whitelist-dialog]").GetAttribute("data-open"));
        Assert.Equal("Self Monitoring and Reporting Technology (SMART) Daemon", cut.Find("[data-testid=whitelist-display-name]").GetAttribute("value"));
        Assert.True(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));

        cut.Find("[data-testid=whitelist-confirm]").Input("smartmontools");
        Assert.False(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));

        cut.Find("[data-testid=whitelist-confirm]").Input("smartmontools.service");
        Assert.True(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled")); // wrong name

        cut.Find("[data-testid=whitelist-confirm]").Input("smartmontools");
        cut.Find("[data-testid=whitelist-display-name]").Input("SMART");
        cut.Find("[data-testid=whitelist-protected]").Change(true);
        Assert.False(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-testid=whitelist-password]"));

        cut.Find("[data-testid=whitelist-dialog-confirm]").Click();

        var add = Assert.Single(manager.Adds);
        Assert.Equal(("smartmontools.service", HostServiceKind.System, "SMART", true, "smartmontools", (string?)null),
            (add.Unit, add.Kind, add.DisplayName, add.Protected, add.Confirm, add.AdminPassword));
        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=whitelist-dialog]").GetAttribute("data-open")));
        Assert.Contains("SMART is now managed.", cut.Find("[data-testid=services-notice]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=services-tabs-tab-managed]").Click();
        Assert.NotNull(cut.Find("[data-testid=service-row-smartmontools]"));
    }

    [Fact]
    public void AddDialog_AnonymousSession_StaysOpenAndChangesNothing()
    {
        var (ctx, manager) = Setup(signedIn: false);
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();
        cut.Find("[data-testid=discovered-kind-containers]").Click();
        cut.Find("[data-testid=add-containers-grafana]").Click();

        cut.Find("[data-testid=whitelist-confirm]").Input("grafana");
        cut.Find("[data-testid=whitelist-dialog-confirm]").Click();

        Assert.Empty(manager.Adds);
        Assert.Equal("true", cut.Find("[data-testid=whitelist-dialog]").GetAttribute("data-open"));
        // The refusal stays in the dialog, beside what was asked.
        Assert.Contains("Sign in to the portal", cut.Find("[data-testid=whitelist-dialog-refusal]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=whitelist-password]"));
        Assert.False(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));
    }

    [Fact]
    public void Unprotect_AsksForNameAndSession_RemoveOnlyForAConfirm()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=unprotect-dgx-dashboard]").Click();
        Assert.Equal("Unprotect DGX Dashboard?", cut.Find("[data-testid=whitelist-dialog] h2").TextContent);
        cut.Find("[data-testid=whitelist-confirm]").Input("dgx-dashboard");
        cut.Find("[data-testid=whitelist-dialog-confirm]").Click();
        var update = Assert.Single(manager.Updates);
        Assert.Equal(("dgx-dashboard", false, "dgx-dashboard", (string?)null), (update.Name, update.Update.Protected, update.Update.Confirm, update.Update.AdminPassword));

        cut.Find("[data-testid=remove-ss-vllm]").Click();
        Assert.Empty(cut.FindAll("[data-testid=whitelist-password]"));
        Assert.False(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));
        cut.Find("[data-testid=whitelist-dialog-confirm]").Click();
        Assert.Equal(["ss-vllm"], manager.Removed);
    }

    [Fact]
    public void LoginDisabled_ExplainsAndKeepsTheDialogFromConfirming()
    {
        var (ctx, manager) = Setup(loginEnabled: false);
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();

        Assert.Contains("MirbadLLM__AdminPassword", cut.Find("[data-testid=whitelist-login-disabled]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=add-system-smartmontools]").Click();

        Assert.NotNull(cut.Find("[data-testid=whitelist-dialog-login-disabled]"));
        Assert.Empty(cut.FindAll("[data-testid=whitelist-password]"));
        Assert.True(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));
        Assert.Empty(manager.Adds);
    }

    [Fact]
    public void InitialTabAndKind_AreReadFromTheQueryString()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo("http://localhost/services?tab=discovered&kind=containers");

        var cut = ctx.Render<Services>();

        Assert.Equal(1, manager.DiscoverCalls);
        Assert.Equal("true", cut.Find("[data-testid=services-tabs-tab-discovered]").GetAttribute("aria-selected"));
        Assert.Equal("true", cut.Find("[data-testid=discovered-kind-containers]").GetAttribute("aria-pressed"));
        Assert.NotNull(cut.Find("[data-testid=discovered-row-containers-grafana]"));
        Assert.Empty(cut.FindAll("[data-testid=discovered-row-system-comfyui]"));
    }

    [Fact]
    public void Bulk_ProtectedRowsCannotBeSelected_AndTheReasonIsShown()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        Assert.True(cut.Find("[data-testid=select-sharp_wing]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=select-dgx-dashboard]").HasAttribute("disabled"));
        string why = cut.Find("[data-testid=select-sharp_wing]").GetAttribute("aria-describedby")!;
        Assert.Equal(why, cut.Find("[data-testid=bulk-protected-note]").Id);
        Assert.Contains("Protected services are left out of group actions", cut.Find("[data-testid=bulk-protected-note]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Tick ComfyUI", cut.Find("[data-testid=select-comfyui]").GetAttribute("aria-label"));

        // "Select all" takes every unprotected row and nothing else.
        cut.Find("[data-testid=select-all]").Change(true);
        Assert.Contains("3", cut.Find("[data-testid=bulk-count]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=select-comfyui]").HasAttribute("checked"));
        Assert.True(cut.Find("[data-testid=select-ss-vllm]").HasAttribute("checked"));
        Assert.False(cut.Find("[data-testid=select-sharp_wing]").HasAttribute("checked"));
    }

    [Fact]
    public void BulkStop_OneDialog_ListsTheServices_AndTheCombinedMemory_CancelRunsNothing()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        // Nothing ticked: the group buttons are not drawn, the bar says how to use them.
        Assert.Empty(cut.FindAll("[data-testid=bulk-stop]"));
        Assert.Contains("Tick services", cut.Find("[data-testid=bulk-count]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=select-comfyui]").Change(true);
        cut.Find("[data-testid=select-lmstudio-server]").Change(true);
        cut.Find("[data-testid=select-ss-vllm]").Change(true);
        cut.Find("[data-testid=bulk-stop]").Click();

        Assert.Equal("true", cut.Find("[data-testid=bulk-dialog]").GetAttribute("data-open"));
        Assert.Equal("Stop 2 services on dgx?", cut.Find("[data-testid=bulk-dialog] h2").TextContent);
        string list = cut.Find("[data-testid=bulk-dialog-list]").TextContent;
        Assert.Contains("ComfyUI", list, StringComparison.Ordinal);
        Assert.Contains("LM Studio server", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Legacy vLLM", list, StringComparison.Ordinal);
        Assert.Contains("Legacy vLLM", cut.Find("[data-testid=bulk-dialog-skipped]").TextContent, StringComparison.Ordinal);

        // 1.6 GiB + 38.4 GiB + 136 MiB: about 40.1 GiB in total, 1.7 GiB of it RAM and 38.4 GiB GPU.
        string effect = cut.Find("[data-testid=bulk-dialog-effect]").TextContent;
        Assert.Contains("40.1 GiB", effect, StringComparison.Ordinal);
        Assert.Contains("1.7 GiB RAM", effect, StringComparison.Ordinal);
        Assert.Contains("38.4 GiB GPU", effect, StringComparison.Ordinal);

        cut.Find("[data-testid=bulk-dialog-cancel]").Click();
        Assert.Equal("false", cut.Find("[data-testid=bulk-dialog]").GetAttribute("data-open"));
        Assert.Empty(manager.Runs);
    }

    [Fact]
    public void BulkRestart_Confirm_RunsEachSelectedService_WithoutTypedConfirmation()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=select-comfyui]").Change(true);
        cut.Find("[data-testid=select-lmstudio-server]").Change(true);
        cut.Find("[data-testid=bulk-restart]").Click();
        Assert.Equal("Restart 2 services", cut.Find("[data-testid=bulk-dialog-confirm]").TextContent.Trim());
        cut.Find("[data-testid=bulk-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, manager.Runs.Count));
        Assert.All(manager.Runs, r => Assert.Equal(HostServiceAction.Restart, r.Action));
        Assert.Equal(["comfyui", "lmstudio-server"], manager.Runs.Select(r => r.Name).ToArray());
        Assert.Contains("2 services", cut.Find("[data-testid=services-notice]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void BulkStart_OnlyTakesStoppedServices()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=select-comfyui]").Change(true);
        // Off, with its reason beside it (XC-06).
        Assert.True(cut.Find("[data-testid=bulk-start]").HasAttribute("disabled"));
        Assert.Equal("Start: every ticked one runs", cut.Find("[data-testid=bulk-start-why]").TextContent);
        cut.Find("[data-testid=select-ss-vllm]").Change(true);
        Assert.Equal("Start 1…", cut.Find("[data-testid=bulk-start]").TextContent.Trim());
        cut.Find("[data-testid=bulk-start]").Click();

        Assert.Equal("Start 1 service on dgx?", cut.Find("[data-testid=bulk-dialog] h2").TextContent);
        Assert.Contains("50.0 GiB", cut.Find("[data-testid=bulk-dialog-effect]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ManagedFilter_ShowsALiveMatchCount_AndFiltersRows()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        Assert.Equal("5 of 5", cut.Find("[data-testid=managed-filter-count]").TextContent);
        Assert.Equal("status", cut.Find("[data-testid=managed-filter-count]").GetAttribute("role"));
        Assert.True(cut.Find("[data-testid=managed-filter]").HasAttribute("data-shortcut-filter"));

        cut.Find("[data-testid=managed-filter]").Input("comfy");

        Assert.Equal("1 of 5", cut.Find("[data-testid=managed-filter-count]").TextContent);
        Assert.NotNull(cut.Find("[data-testid=service-row-comfyui]"));
        Assert.Empty(cut.FindAll("[data-testid=service-row-sharp_wing]"));
    }

    [Fact]
    public void DiscoveredFilter_ShowsNofMMatch_AndTheKindFilterCountsMatches()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();

        cut.Find("[data-testid=discovered-filter]").Input("ollama");

        Assert.Equal("1 of 6", cut.Find("[data-testid=discovered-filter-count]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=discovered-kind-all-count]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=discovered-kind-system-count]").TextContent);
        Assert.Equal("0", cut.Find("[data-testid=discovered-kind-containers-count]").TextContent);
    }

    [Fact]
    public void Switch_ReadsAsLabelAndCount_TheKindIsASegmentedFilter_TablesAreOptionCTablesInTheirCards()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        Assert.NotNull(cut.Find("[data-testid=services-page].c-ui"));
        Assert.Equal("Managed, 5 services", System.Text.RegularExpressions.Regex.Replace(cut.Find("[data-testid=services-tabs-tab-managed]").TextContent, @"\s+", " ").Trim());
        Assert.Contains("c-seg", cut.Find("[data-testid=services-tabs-list]").ClassName, StringComparison.Ordinal);

        var table = cut.Find("[data-testid=services-table]");
        Assert.Contains("c-tbl", table.ClassName, StringComparison.Ordinal);
        Assert.Contains("c-tbl-wrap", table.ParentElement!.ClassName, StringComparison.Ordinal);
        Assert.Equal(["", "Service", "Kind · unit", "State", "RAM GiB", "GPU GiB", "Uptime", "Start at boot", "Actions"],
            table.QuerySelectorAll("thead th").Select(th => System.Text.RegularExpressions.Regex.Replace(th.TextContent, @"\s+", " ").Trim()).ToArray());

        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();
        Assert.Contains("c-seg", cut.Find("[data-testid=discovered-kind]").ClassName, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=discovered-tabs]"));
        Assert.NotNull(cut.Find("[data-testid=discovered-section] .c-tbl-wrap table.c-tbl"));
    }

    [Fact]
    public void Page_CarriesAnUpdatedStamp_FromTheSharedRefresh()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        var stamp = cut.Find("[data-testid=services-updated]");
        Assert.False(string.IsNullOrEmpty(stamp.GetAttribute("data-live-at")));
        Assert.NotNull(stamp.QuerySelector("[data-live-text]"));
    }

    [Fact]
    public void Managed_IsPaged_AndTheFilterGoesBackToPageOne_WithTheMatchCountStillOverEverything()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        for (int i = 0; i < 30; i++)
        {
            manager.Services.Add(Svc($"extra-{i:00}", $"Extra {i:00}", HostServiceKind.System, HostServiceState.Running, MiB, 0));
        }

        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        var cut = ctx.Render<Services>();

        Assert.Equal(25, cut.FindAll("[data-testid=services-table] tbody tr").Count);
        Assert.Equal("1–25 of 35 services", cut.Find("[data-testid=managed-pager-range]").TextContent);

        cut.Find("[data-testid=managed-pager-next]").Click();
        Assert.Equal(10, cut.FindAll("[data-testid=services-table] tbody tr").Count);
        Assert.Contains("managed-page=2", nav.Uri, StringComparison.Ordinal);
        Assert.Equal("26–35 of 35 services", cut.Find("[data-testid=managed-pager-range]").TextContent);

        // "Select all" covers the rows on this page only.
        cut.Find("[data-testid=select-all]").Change(true);
        Assert.Contains("10", cut.Find("[data-testid=bulk-count]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=managed-filter]").Input("extra-0");
        Assert.Equal(10, cut.FindAll("[data-testid=services-table] tbody tr").Count); // extra-00..09, back on page 1
        Assert.Equal("10 of 35", cut.Find("[data-testid=managed-filter-count]").TextContent);
        Assert.DoesNotContain("managed-page=", nav.Uri, StringComparison.Ordinal);
        Assert.Equal("1–10 of 10 services", cut.Find("[data-testid=managed-pager-range]").TextContent); // one page: the range, no Next
        Assert.Empty(cut.FindAll("[data-testid=managed-pager-next]"));
    }

    [Fact]
    public void Discovered_IsPaged_AndSwitchingKindGoesBackToPageOne()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        for (int i = 0; i < 40; i++)
        {
            manager.Discovered.Add(Found($"unit-{i:00}", $"unit-{i:00}.service", HostServiceKind.System, MiB, 0, $"Unit {i:00}"));
        }

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-tabs-tab-discovered]").Click();
        cut.Find("[data-testid=discovered-kind-system]").Click();

        Assert.Equal(25, cut.FindAll("[data-testid=discovered-group-system] tbody tr").Count);
        Assert.Empty(cut.FindAll("[data-testid^=discovered-more-]"));
        Assert.Equal("1–25 of 44 services", cut.Find("[data-testid=discovered-pager-range]").TextContent);

        cut.Find("[data-testid=discovered-pager-next]").Click();
        Assert.Equal(19, cut.FindAll("[data-testid=discovered-group-system] tbody tr").Count);

        cut.Find("[data-testid=discovered-kind-user]").Click();
        cut.Find("[data-testid=discovered-kind-system]").Click();
        Assert.Equal(25, cut.FindAll("[data-testid=discovered-group-system] tbody tr").Count);
        Assert.Equal("1–25 of 44 services", cut.Find("[data-testid=discovered-pager-range]").TextContent);

        cut.Find("[data-testid=discovered-filter]").Input("unit-1");
        Assert.Equal(10, cut.FindAll("[data-testid=discovered-group-system] tbody tr").Count);
        Assert.Equal("10 of 46", cut.Find("[data-testid=discovered-filter-count]").TextContent);
    }

    // ---- Option C: the page's figures, one action area per row, outcomes in their tone, the age of the reading ----

    [Fact]
    public void Figures_LeadThePage_ManagedNeedYouRamGpuAndFoundNotManaged()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        string Figure(string id) => string.Join(" ", cut.FindAll($"[data-testid=services-figure-{id}] :is(.c-k, [data-testid$=-value], [data-testid$=-unit], .c-d)").Select(e => e.TextContent.Trim()));
        Assert.Equal(5, cut.FindAll("[data-testid=services-figures] .c-kpi").Count);
        Assert.Contains("Managed 5 3 running · 1 failed · 2 protected", Figure("managed"), StringComparison.Ordinal);
        Assert.Contains("Need you 1 DGX Dashboard failed", Figure("need"), StringComparison.Ordinal);
        // 1.6 GiB + 136 MiB + 40 MiB of RAM; the host's own memory (121 GiB, 50 free) and the reserve beside it.
        Assert.Contains("RAM they hold 1.8 GiB of 121.0 · 50.0 free · 8.0 reserve", Figure("ram"), StringComparison.Ordinal);
        Assert.Contains("GPU memory they hold 38.4 GiB most in ComfyUI", Figure("gpu"), StringComparison.Ordinal);
        // Found and not managed: not managed yet and not a system service (ssh is denied, comfyui is managed).
        Assert.Contains("Found, not managed 4 ollama-embed holds 4.0 GiB", Figure("found"), StringComparison.Ordinal);
    }

    [Fact]
    public void Rows_HaveOneActionArea_TheSpokenLabelIsTheVisibleLabelAndTheName_AndStopManagingIsTheWordForEveryone()
    {
        var (ctx, _) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        // Nothing to act on in the name cell any more (FL-18): every control of the row is in its last cell.
        var row = cut.Find("[data-testid=service-row-comfyui]");
        var cells = row.QuerySelectorAll("td");
        Assert.All(cells.Take(cells.Length - 1).Skip(1), cell => Assert.Empty(cell.QuerySelectorAll("button:not([role=switch]), a")));
        var stop = cut.Find("[data-testid=stop-comfyui]");
        Assert.Equal("Stop…", stop.TextContent.Trim());
        Assert.Equal("Stop ComfyUI…", stop.GetAttribute("aria-label"));
        Assert.Equal("dialog", stop.GetAttribute("aria-haspopup"));
        Assert.Equal("Restart ComfyUI…", cut.Find("[data-testid=restart-comfyui]").GetAttribute("aria-label"));
        Assert.Equal("Start Legacy vLLM (ss-vllm)…", cut.Find("[data-testid=start-ss-vllm]").GetAttribute("aria-label"));

        // The row menu: Protect acts at once, Unprotect… and Stop managing… ask; "Stop managing…" is the visible word.
        Assert.Equal("More actions for ComfyUI", cut.Find("[data-testid=more-comfyui]").GetAttribute("aria-label"));
        Assert.Equal("Protect", cut.Find("[data-testid=protect-comfyui]").TextContent.Trim());
        Assert.Equal("Stop managing…", cut.Find("[data-testid=remove-comfyui]").TextContent.Trim());
        Assert.Equal("Unprotect…", cut.Find("[data-testid=unprotect-sharp_wing]").TextContent.Trim());
        Assert.Contains("c-bad", cut.Find("[data-testid=service-row-dgx-dashboard]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void LoginOff_ProtectSaysWhyItIsOff_AndTheDialogsSaySo()
    {
        var (ctx, manager) = Setup(loginEnabled: false);
        using var _ = ctx;

        var cut = ctx.Render<Services>();

        var protect = cut.Find("[data-testid=protect-comfyui]");
        Assert.Equal("SPAN", protect.TagName);
        Assert.Equal("Protect: needs admin login", protect.TextContent.Trim());

        cut.Find("[data-testid=remove-comfyui]").Click();
        Assert.NotNull(cut.Find("[data-testid=whitelist-dialog-login-disabled]"));
        Assert.True(cut.Find("[data-testid=whitelist-dialog-confirm]").HasAttribute("disabled"));
        Assert.Equal("Needs admin login: off", cut.Find("[data-testid=whitelist-dialog-why]").TextContent);
        Assert.Empty(manager.Removed);
    }

    [Fact]
    public void Protect_ActsAtOnce_AndSaysSo()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=protect-comfyui]").Click();

        var update = Assert.Single(manager.Updates);
        Assert.Equal(("comfyui", (bool?)true), (update.Name, update.Update.Protected));
        var notice = cut.Find("[data-testid=services-notice]");
        Assert.Contains("ComfyUI is now protected.", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("c-callout--ok", notice.ClassName, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=protected-comfyui]"));
    }

    [Fact]
    public void ARefusedAction_StaysInItsDialog_WithTheAgentsSentence()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.RunFailures["comfyui"] = new HostServiceException("The host agent refused: comfyui is busy.");

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=stop-comfyui]").Click();
        cut.Find("[data-testid=service-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Contains("comfyui is busy", cut.Find("[data-testid=service-dialog-refusal]").TextContent, StringComparison.Ordinal));
        Assert.Equal("true", cut.Find("[data-testid=service-dialog]").GetAttribute("data-open"));
        Assert.Empty(cut.FindAll("[data-testid=services-notice]"));
    }

    [Fact]
    public void AFaultOfTheMaster_IsSaidInPlainWords_NeverItsExceptionText()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.RunFailures["comfyui"] = new InvalidOperationException("Sequence contains no elements at Foo.Bar()");

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=restart-comfyui]").Click();
        cut.Find("[data-testid=service-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Contains("unexpected fault; its log has the details", cut.Find("[data-testid=service-dialog-refusal]").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("Sequence contains", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void BulkWithOneRefusal_ClosesAndSaysWhichWentThrough_InTheWarningTone()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.RunFailures["lmstudio-server"] = new HostServiceException("LM Studio did not answer.");

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=select-comfyui]").Change(true);
        cut.Find("[data-testid=select-lmstudio-server]").Change(true);
        cut.Find("[data-testid=bulk-stop]").Click();
        cut.Find("[data-testid=bulk-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=bulk-dialog]").GetAttribute("data-open")));
        var notice = cut.Find("[data-testid=services-notice]");
        Assert.Contains("c-callout--warn", notice.ClassName, StringComparison.Ordinal);
        Assert.Contains("Stop requested for 1 of 2 services. Not for LM Studio server: LM Studio did not answer.", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal([("comfyui", HostServiceAction.Stop, (string?)null)], manager.Runs);
    }

    [Fact]
    public void BulkWhollyRefused_StaysInTheDialog()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.RunFailures["comfyui"] = new HostServiceException("The agent is gone.");

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=select-comfyui]").Change(true);
        cut.Find("[data-testid=bulk-restart]").Click();
        cut.Find("[data-testid=bulk-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Nothing was restarted. ComfyUI: The agent is gone.", cut.Find("[data-testid=bulk-dialog-refusal]").TextContent, StringComparison.Ordinal));
        Assert.Equal("true", cut.Find("[data-testid=bulk-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task AFailedReading_KeepsTheLastOne_AndItsStamp_WithReadAgain()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();
        string? at = cut.Find("[data-testid=services-updated]").GetAttribute("data-live-at");
        Assert.False(string.IsNullOrEmpty(at));

        manager.ListFailure = new HostServiceException("The agent of node dgx did not answer within 5 s.");
        await cut.InvokeAsync(() => cut.Find("[data-testid=services-tabs-tab-managed]").Click()); // any render
        cut.Find("[data-testid=protect-comfyui]").Click(); // an action reads again afterwards: that read fails

        cut.WaitForAssertion(() => Assert.Contains("did not answer within 5 s", cut.Find("[data-testid=services-error]").TextContent, StringComparison.Ordinal));
        Assert.NotNull(cut.Find("[data-testid=service-row-comfyui]")); // the last good reading stays
        Assert.Equal(at, cut.Find("[data-testid=services-updated]").GetAttribute("data-live-at")); // and its stamp does not move
        Assert.Contains("reading from", cut.Find("[data-testid=services-stamp]").TextContent, StringComparison.Ordinal);

        manager.ListFailure = null;
        cut.Find("[data-testid=services-read-again]").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=services-error]")));
    }

    [Fact]
    public async Task ARefusalWithATransportError_ReadsInPlainWords()
    {
        // XC-05 (owner answer 2 on phase 6): a HostServiceException that carries the agent's transport error is printed through FailureText.
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        manager.ListFailure = new HostServiceException("The agent of node dgx is unreachable: Connection refused (127.0.0.1:9447)");
        await cut.InvokeAsync(() => cut.Find("[data-testid=services-tabs-tab-managed]").Click());
        cut.Find("[data-testid=protect-comfyui]").Click(); // the read after the action fails

        cut.WaitForAssertion(() => Assert.Contains(
            "The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again.",
            cut.Find("[data-testid=services-error]").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("Connection refused", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_OffersDiscoveredAsTheNextStep()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        manager.Services.Clear();

        var cut = ctx.Render<Services>();
        cut.Find("[data-testid=services-empty-discovered]").Click();

        Assert.Equal("true", cut.Find("[data-testid=services-tabs-tab-discovered]").GetAttribute("aria-selected"));
        Assert.Contains("tab=discovered", ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void StartDialog_OfAFailedService_SaysItFailed_AndAsksWithoutTheTypedName()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        cut.Find("[data-testid=start-dgx-dashboard]").Click();

        Assert.Equal("Start DGX Dashboard?", cut.Find("[data-testid=service-dialog] h2").TextContent);
        Assert.Contains("It failed (dead); if it fails again, the row says so.", cut.Find("[data-testid=service-dialog-effect]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=service-dialog-input]")); // Start of a protected service needs no name (today's rule)
        cut.Find("[data-testid=service-dialog-confirm]").Click();
        Assert.Equal([("dgx-dashboard", HostServiceAction.Start, (string?)null)], manager.Runs);
    }

    [Fact]
    public void OpeningAndCancellingEveryDialog_ChangesNothing()
    {
        var (ctx, manager) = Setup();
        using var _ = ctx;
        var cut = ctx.Render<Services>();

        foreach (string opener in new[] { "stop-comfyui", "restart-comfyui", "start-ss-vllm", "unprotect-sharp_wing", "remove-comfyui" })
        {
            cut.Find($"[data-testid={opener}]").Click();
            foreach (var cancel in cut.FindAll("dialog[data-open=true] [data-testid$=-cancel]"))
            {
                cancel.Click();
            }
        }

        Assert.Empty(manager.Runs);
        Assert.Empty(manager.Updates);
        Assert.Empty(manager.Removed);
        Assert.Empty(manager.Autostarts);
    }
}
