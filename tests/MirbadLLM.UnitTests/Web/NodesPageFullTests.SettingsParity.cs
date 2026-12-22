using Bunit;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Audit;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, xUnit1051 // underscore test names; the real services take no test token.

/// <summary>
/// The node's Settings form saves exactly what it saved before option C rebuilt the page (phase 6): every field given a
/// new value, then every optional field cleared, and the stored record and the audit's list of changed fields compared.
/// Written on the old page first and kept passing on the rebuilt one. Concurrent starts is left out on purpose: option C
/// makes it read-only (changes.md 6.21, D-19), and <see cref="Detail_Settings_NeverSendsConcurrentStarts"/> holds that.
/// </summary>
public sealed partial class NodesPageFullTests
{
    private static readonly string DigestA = "sha256:" + new string('a', 64);
    private static readonly string DigestB = "sha256:" + new string('0', 32) + new string('f', 32);

    [Fact]
    public async Task Detail_Settings_SavesEveryFieldAsBefore_AndClearsTheOptionalOnes()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with
        {
            DisplayName = "Office PC",
            Labels = ["x64"],
            AltAddresses = ["https://a.lan:9443"],
            MemoryReserveGiB = 4,
            GpuReserveGiB = new Dictionary<string, double> { ["GPU-a"] = 1 },
            MaxConcurrentStarts = 2,
        });
        _cache.Set(Live("pc-office", NodeState.Online) with { Capabilities = PcCaps() });
        Navigate("nodes/pc-office?tab=settings");
        var cut = RenderDetail("pc-office");

        InputAt(cut, "[data-testid=node-settings-name]", "  Office workstation ");
        InputAt(cut, "[data-testid=node-settings-labels]", "x64, office\tgpu-16");
        InputAt(cut, "[data-testid=node-settings-address]", "https://10.0.0.5:9443");
        InputAt(cut, "[data-testid=node-settings-alt]", "https://b.lan:9443, https://c.lan:9443\nhttps://d.lan:9443");
        InputAt(cut, "[data-testid=node-settings-reserve]", "6.5");
        InputAt(cut, "[data-testid=node-settings-gpu-0]", "");
        InputAt(cut, "[data-testid=node-settings-gpu-1]", "2.25");
        InputAt(cut, "[data-testid=node-settings-vllm]", "vllm/vllm-openai:v0.11.2");
        InputAt(cut, "[data-testid=node-settings-vllm-digest]", DigestA);
        InputAt(cut, "[data-testid=node-settings-llama]", "ghcr.io/ggml-org/llama.cpp:server");
        InputAt(cut, "[data-testid=node-settings-llama-digest]", DigestB);
        Submit(cut);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=node-settings-save]")), Wait);
        NodeRecord saved = (await Nodes.GetAsync("pc-office"))!;
        Assert.Equal("Office workstation", saved.DisplayName);
        Assert.Equal(["x64", "office", "gpu-16"], saved.Labels);
        Assert.Equal("https://10.0.0.5:9443", saved.Address);
        Assert.Equal(["https://b.lan:9443", "https://c.lan:9443", "https://d.lan:9443"], saved.AltAddresses);
        Assert.Equal(6.5, saved.MemoryReserveGiB);
        Assert.Equal(new Dictionary<string, double> { ["GPU-b"] = 2.25 }, saved.GpuReserveGiB);
        Assert.Equal(2, saved.MaxConcurrentStarts);
        Assert.Equal("vllm/vllm-openai:v0.11.2", saved.DefaultVllmImage);
        Assert.Equal(DigestA, saved.DefaultVllmImageDigest);
        Assert.Equal("ghcr.io/ggml-org/llama.cpp:server", saved.DefaultLlamaCppImage);
        Assert.Equal(DigestB, saved.DefaultLlamaCppImageDigest);
        Assert.Equal(
            "changed displayName, address, altAddresses, memoryReserveGiB, gpuReserveGiB, defaultVllmImage, defaultVllmImageDigest, defaultLlamaCppImage, defaultLlamaCppImageDigest, labels",
            LastSettingsChange().Detail);

        // Clearing the optional fields sends them empty, and the master drops them.
        InputAt(cut, "[data-testid=node-settings-name]", "");
        InputAt(cut, "[data-testid=node-settings-labels]", "");
        InputAt(cut, "[data-testid=node-settings-alt]", "");
        InputAt(cut, "[data-testid=node-settings-gpu-1]", "");
        InputAt(cut, "[data-testid=node-settings-vllm]", "");
        InputAt(cut, "[data-testid=node-settings-vllm-digest]", "");
        InputAt(cut, "[data-testid=node-settings-llama]", "");
        InputAt(cut, "[data-testid=node-settings-llama-digest]", "");
        Submit(cut);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=node-settings-save]")), Wait);
        NodeRecord cleared = (await Nodes.GetAsync("pc-office"))!;
        Assert.Null(cleared.DisplayName);
        Assert.Empty(cleared.Labels);
        Assert.Empty(cleared.AltAddresses);
        Assert.Empty(cleared.GpuReserveGiB);
        Assert.Null(cleared.DefaultVllmImage);
        Assert.Null(cleared.DefaultVllmImageDigest);
        Assert.Null(cleared.DefaultLlamaCppImage);
        Assert.Null(cleared.DefaultLlamaCppImageDigest);
        Assert.Equal("https://10.0.0.5:9443", cleared.Address);
        Assert.Equal(6.5, cleared.MemoryReserveGiB);
        Assert.Equal(2, cleared.MaxConcurrentStarts);
        Assert.Equal(
            "changed displayName, altAddresses, gpuReserveGiB, defaultVllmImage, defaultVllmImageDigest, defaultLlamaCppImage, defaultLlamaCppImageDigest, labels",
            LastSettingsChange().Detail);
    }

    [Fact]
    public async Task Detail_Settings_NeverSendsConcurrentStarts()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { MaxConcurrentStarts = 3 });
        _cache.Set(Live("pc-office", NodeState.Online) with { Capabilities = PcCaps() });
        Navigate("nodes/pc-office?tab=settings");
        var cut = RenderDetail("pc-office");

        Assert.Empty(cut.FindAll("[data-testid=node-settings-starts]"));
        Assert.Contains("Agent:MaxConcurrentStarts", Text(cut, "node-settings-starts-hint"), StringComparison.Ordinal);
        InputAt(cut, "[data-testid=node-settings-reserve]", "5");
        Submit(cut);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=node-settings-save]")), Wait);
        Assert.Equal(3, (await Nodes.GetAsync("pc-office"))!.MaxConcurrentStarts);
        Assert.Equal("changed memoryReserveGiB", LastSettingsChange().Detail);
    }

    private AuditRecord LastSettingsChange() =>
        Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" }).GetAwaiter().GetResult()
            .First(l => l.Action == AuditActions.NodeUpdate && l.Result == AuditResults.Succeeded);
}
