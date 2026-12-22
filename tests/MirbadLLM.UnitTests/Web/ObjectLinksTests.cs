using MirbadLLM.Core;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// One destination per kind of link (redesign changes.md 0.2, review XC-02): <see cref="ObjectLinks"/> is the only
/// place that knows the address of a model, a node, a job and a run.
/// </summary>
public sealed class ObjectLinksTests
{
    [Fact]
    public void AModel_OpensItsOverview_AndItsOtherPagesKeepTheirAddresses()
    {
        Assert.Equal("models/qwen/overview", ObjectLinks.Model("qwen"));
        Assert.Equal("models/qwen", ObjectLinks.ModelSettings("qwen"));
        Assert.Equal("models/qwen/logs", ObjectLinks.ModelLogs("qwen"));
        Assert.Equal("models/qwen/benchmark", ObjectLinks.ModelBenchmark("qwen"));
        Assert.Equal("models/qwen/tune", ObjectLinks.ModelTune("qwen"));
        Assert.Equal("models/qwen/tune", ObjectLinks.ModelJob("qwen", tuning: true));
        Assert.Equal("models/qwen/tune?run=r%201", ObjectLinks.TuningRun("qwen", "r 1"));
        Assert.Equal("models/qwen/benchmark", ObjectLinks.ModelJob("qwen", tuning: false));
    }

    [Fact]
    public void ANode_AJob_AndARun_EachHaveOneAddress()
    {
        var job = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

        Assert.Equal("nodes/node-b", ObjectLinks.Node("node-b"));
        // A tab of the node's page: the Nodes list's Operations and Certificate links (changes.md 6.2).
        Assert.Equal("nodes/node-b?tab=operations", ObjectLinks.NodeTab("node-b", "operations"));
        Assert.Equal("jobs?job=0f8fad5bd9cb469fa16570867728950e", ObjectLinks.Job(job));
        Assert.Equal(ObjectLinks.Job(job), ObjectLinks.Job(job.ToString("N")));
        Assert.Equal("jobs?job=0f8fad5bd9cb469fa16570867728950e#recover", ObjectLinks.JobRecover(job));
        Assert.Equal("jobs?job=standalone", ObjectLinks.Job("standalone"));
        Assert.Equal("jobs#all", ObjectLinks.AllJobs);
        // All jobs filtered to one model (owner decision of phase 4, NAV-01): the model in the query, the tab in the hash.
        Assert.Equal("jobs?model=qwen#all", ObjectLinks.AllJobsOf("qwen"));
        Assert.Equal("benchmark-history/qwen", ObjectLinks.SavedRuns("qwen"));
        // A run opens the saved runs of its model with that run selected (changes.md 5.30).
        Assert.Equal("benchmark-history/qwen?run=20261209-221000", ObjectLinks.Run("qwen", "20261209-221000"));
        // The GPU check's Services link opens the busy node (changes.md 4.3, review D-02).
        Assert.Equal("services?node=node-b", ObjectLinks.NodeServices("node-b"));
        // A node's Services tab links to the Services page on that node's Discovered list (changes.md 6.30).
        Assert.Equal("services?node=node-b&tab=discovered", ObjectLinks.NodeDiscovered("node-b"));
        // Add model opened from a node has that node chosen (changes.md new 14, review MO-16).
        Assert.Equal("models/new?node=node-b", ObjectLinks.AddModelOn("node-b"));
        Assert.Equal("models/new?node=a%20b", ObjectLinks.AddModelOn("a b"));
        // The Results library, whole or filtered to one model (owner decision of phase 4, NAV-01).
        Assert.Equal("benchmarks", ObjectLinks.ResultsLibrary());
        Assert.Equal("benchmarks?model=qwen", ObjectLinks.ResultsLibrary("qwen"));
    }

    [Fact]
    public void ATrialToReview_HasTheAddressTheJobPageLinksTo()
    {
        // The job page's "Review this output" (Ui/JobTrials.razor) writes the same address: run, window, repetition.
        var run = Guid.Parse("00000000-0000-0000-0000-000000d4c101");
        Assert.Equal("scenario-reviews?run=00000000-0000-0000-0000-000000d4c101&window=4096&repetition=1", ObjectLinks.Review(run, 4096, 1));
    }

    [Fact]
    public void Ids_AreEscaped_AndAddressesStayRelative()
    {
        const string id = "a b/c?d#e&f";
        const string escaped = "a%20b%2Fc%3Fd%23e%26f";

        string[] links =
        [
            ObjectLinks.Model(id), ObjectLinks.ModelSettings(id), ObjectLinks.ModelLogs(id), ObjectLinks.ModelBenchmark(id),
            ObjectLinks.ModelTune(id), ObjectLinks.Node(id), ObjectLinks.Job(id), ObjectLinks.SavedRuns(id), ObjectLinks.Run(id, "r"), ObjectLinks.NodeServices(id), ObjectLinks.NodeDiscovered(id), ObjectLinks.ResultsLibrary(id),
            ObjectLinks.AllJobsOf(id),
        ];

        Assert.All(links, link =>
        {
            Assert.Contains(escaped, link, StringComparison.Ordinal);
            Assert.DoesNotContain(id, link, StringComparison.Ordinal);
            Assert.False(link.StartsWith('/'), $"{link} must be relative: the pages are served under <base href=\"/\">.");
        });
        Assert.Equal($"models/{escaped}/overview", ObjectLinks.Model(id));
        Assert.Equal($"nodes/{escaped}", ObjectLinks.Node(id));
        Assert.Equal($"jobs?job={escaped}", ObjectLinks.Job(id));
    }

    [Fact]
    public void ThePausedNotice_OpensTheRunningJob_AndRestoreForARestore()
    {
        var now = DateTimeOffset.UtcNow;
        MaintenanceState Window(string jobId, string kind, string modelId) => new(jobId, kind, modelId, now, now.AddMinutes(5));

        Assert.Equal("models/qwen/benchmark", ObjectLinks.Paused(Window("job-1", MaintenanceJobKinds.Benchmark, "qwen")));
        Assert.Equal("models/qwen/tune", ObjectLinks.Paused(Window("job-2", MaintenanceJobKinds.Tuning, "qwen")));
        // A restore window has no model (review D-14, SH-11: the chip built "models//benchmark").
        Assert.Equal("restore", ObjectLinks.Paused(Window("recovery", MaintenanceJobKinds.Restore, "")));
        // A scenario job waiting on its serving restoration holds a window whose model is not a model id.
        Assert.Equal("jobs?job=0f8fad5bd9cb469fa16570867728950e",
            ObjectLinks.Paused(Window("recover-0f8fad5bd9cb469fa16570867728950e", MaintenanceJobKinds.Benchmark, "serving restoration")));
    }

    [Fact]
    public void ABackupFile_OpensRestore_WithThatFileChosen()
    {
        Assert.Equal("restore", ObjectLinks.Restore);
        Assert.Equal("restore?file=mirbadllm-backup-node-a-20261210-030000.json", ObjectLinks.RestoreFile("mirbadllm-backup-node-a-20261210-030000.json"));
        // A name is escaped, so it can never add a query key or a path.
        Assert.Equal("restore?file=..%2Fx%26tab%3Dbackup", ObjectLinks.RestoreFile("../x&tab=backup"));
    }
}
