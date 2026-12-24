using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.HostServices;
using MirbadLLM.UnitTests.Recovery;
using MirbadLLM.UnitTests.Router.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Web.Fakes.FakeModelRegistry;
using FakeModelRuntime = MirbadLLM.UnitTests.Web.Fakes.FakeModelRuntime;

#pragma warning disable CA1707, xUnit1051 // underscore test names; TestContext.Current.CancellationToken forwarding not required for these hand-written fakes.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// bUnit for Operate › Restore (option C, changes.md 7.11 to 7.18): the step bar that keeps what was chosen, a file of the
/// controller or an upload, the passphrase kept and typed beside the API keys line, a restore with no model (D-20), the
/// options, the confirmation and its refusals, Cancel restore, and the result by outcome. Fleet recovery is in
/// <c>RestoreModesTests</c>. Every backup file is made by the test.
/// </summary>
public sealed class RestorePageTests : IDisposable
{
    private const string Passphrase = "restore passphrase";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private BackupPageTests.Page Create(string? backupDirectory = null, params ModelDefinition[] models) =>
        BackupPageTests.Create(_root, backupDirectory, null, null, models: models);

    private static ModelDefinition Alpha => new()
    {
        Id = "alpha", ServedName = "Alpha", ModelPath = "Alpha", Tags = ["chat"], Sources = [new ModelSource("o/Alpha", "Alpha")],
    };

    private async Task<(byte[] Bytes, string Name, BackupDocument Document)> BackupFileAsync(string? passphrase, Func<BackupDocument, BackupDocument>? change = null, params ModelDefinition[] models)
    {
        var source = Create(models: models.Length == 0 ? [Alpha] : models);
        var document = await source.Backups.CreateAsync(passphrase);
        document = change?.Invoke(document) ?? document;
        source.Context.Dispose();
        return (BackupService.Serialize(document), BackupService.FileName(document), document);
    }

    private static IRenderedComponent<Restore> Render(BunitContext ctx, string address = "restore")
    {
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx.Render<Restore>();
    }

    private static void Upload(IRenderedComponent<Restore> cut, byte[] bytes, string name) =>
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(bytes, name));

    private static string Current(IRenderedComponent<Restore> cut) => cut.Find("[data-testid=restore-steps] [aria-current=step] b").TextContent;

    [Fact]
    public async Task ARestoreThatStopsOnAnUnexpectedFault_EndsFailed_WithTheCauseInPlainWords()
    {
        // Owner's answer 2 (XC-05), restore job errors: the job's own error (not a row's) rested on reading the code.
        var file = await BackupFileAsync(passphrase: null);
        var page = Create();
        page.Registry.WriteFailure = new IOException("No space left on device : '/data/models.json.tmp'");
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");
        cut.ClickAt("[data-testid=restore-button]");
        cut.ClickAt("[data-testid=confirm-restore]");

        await page.Restores.Completion.WaitAsync(TimeSpan.FromSeconds(30));

        var job = page.Restores.Current!;
        Assert.Equal(RestoreJobState.Failed, job.State);
        Assert.StartsWith("The restore stopped. ", job.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("models.json.tmp", job.Error, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.Contains("Failed", cut.Find("[data-testid=restore-job-state]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Equal(job.Error, cut.Find("[data-testid=restore-job-error]").TextContent.Trim());
        Assert.StartsWith("The restore stopped", cut.Find("[data-testid=restore-ended] .c-ct").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("models.json.tmp", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Restore_UploadPreviewConfirm_ShowsProgress_AndTheResultByOutcome()
    {
        var file = await BackupFileAsync(Passphrase);
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);
        Assert.Equal(["File", "Preview", "Choose", "Run"], cut.FindAll("[data-testid=restore-steps] b").Select(b => b.TextContent));
        Assert.Equal("File", Current(cut));
        Assert.Contains("Choose a file first.", cut.Find("[data-testid=preview-restore-why]").TextContent, StringComparison.Ordinal);

        // A wrong passphrase is refused before anything is shown or changed.
        Upload(cut, file.Bytes, file.Name);
        cut.ChangeAt("[data-testid=restore-passphrase]", "wrong one");
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Contains("Wrong passphrase", cut.Find("[data-testid=restore-error]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Empty(await page.Registry.ListAsync());

        cut.ChangeAt("[data-testid=restore-passphrase]", Passphrase);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        Assert.Contains("1 already here", cut.Find("[data-testid=preview-keys]").TextContent, StringComparison.Ordinal); // the laptop key
        Assert.Contains("keys unlocked", cut.Find("[data-testid=restore-step-preview]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=restore-go-choose]");
        Assert.Equal("Choose", Current(cut));
        Assert.Contains("New", cut.Find("[data-testid=change-alpha]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Download", cut.Find("[data-testid=checkpoint-alpha]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=select-alpha]").HasAttribute("checked"));

        cut.ClickAt("[data-testid=restore-button]");
        Assert.Equal("true", cut.Find("[data-testid=restore-dialog]").GetAttribute("data-open"));
        var plan = cut.Find("[data-testid=restore-plan]").TextContent;
        Assert.Contains("Writes 1 model definition: 1 new", plan, StringComparison.Ordinal);
        Assert.Contains("Downloads 1 checkpoint folder", plan, StringComparison.Ordinal);
        Assert.Null(page.Restores.Current); // nothing before the confirmation
        cut.ClickAt("[data-testid=confirm-restore]");

        await page.Restores.Completion.WaitAsync(TimeSpan.FromSeconds(30));
        cut.WaitForAssertion(() => Assert.Equal("Run", Current(cut)), TimeSpan.FromSeconds(10));
        cut.WaitForAssertion(() => Assert.Contains("Ready", cut.Find("[data-testid=restore-row-alpha]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.NotNull(await page.Registry.GetAsync("alpha"));

        // The finished state re-renders through the job's Changed event, after Completion: the result by outcome (7.18).
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=new-restore]")), TimeSpan.FromSeconds(10));
        Assert.Contains("Finished", cut.Find("[data-testid=restore-job-state]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1 model: 1 ready.", cut.Find("[data-testid=restore-summary]").TextContent);
        Assert.Contains("Restored 1 model definition.", cut.Find("[data-testid=restore-notes]").TextContent, StringComparison.Ordinal);

        // Going back shows what was chosen; "Restore another file" starts over.
        cut.ClickAt("[data-testid=restore-step-choose] button");
        Assert.True(cut.Find("[data-testid=select-alpha]").HasAttribute("checked"));
        cut.ClickAt("[data-testid=restore-step-run] button");
        cut.ClickAt("[data-testid=new-restore]");
        Assert.Null(page.Restores.Current);
        Assert.Equal("File", Current(cut));
        Assert.True(string.IsNullOrEmpty(cut.Find("[data-testid=restore-passphrase]").GetAttribute("value")));
    }

    [Fact]
    public async Task ModelsOfThePreview_ArePaged_AndSelectAllStillCoversEveryModel()
    {
        var models = Enumerable.Range(0, 30).Select(i => new ModelDefinition { Id = $"m{i:00}", ServedName = $"M{i:00}", ModelPath = $"M{i:00}" }).ToArray();
        var file = await BackupFileAsync(Passphrase, null, models);
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ChangeAt("[data-testid=restore-passphrase]", Passphrase);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");

        Assert.Equal(5, cut.FindAll("[data-testid=preview-table] tbody tr").Count);
        Assert.Equal("1–5 of 30 models", cut.Find("[data-testid=preview-pager-range]").TextContent);
        Assert.Contains("30 of 30 selected", cut.Find("[data-testid=preview-selected]").TextContent, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=preview-pager-size]", "25");
        cut.ClickAt("[data-testid=preview-pager-next]");
        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll("[data-testid=preview-table] tbody tr").Count), TimeSpan.FromSeconds(5));
        Assert.NotNull(cut.Find("[data-testid=preview-row-m29]"));

        cut.ChangeAt("[data-testid=select-all]", false);
        Assert.Contains("0 of 30 selected", cut.Find("[data-testid=preview-selected]").TextContent, StringComparison.Ordinal);
        cut.ChangeAt("[data-testid=select-all]", true);
        Assert.Contains("30 of 30 selected", cut.Find("[data-testid=preview-selected]").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Restore_WithServicesList_UsesTheSession_AndAnonymousRestoresNothing_TheRefusalInTheDialog(bool signedIn)
    {
        var file = await BackupFileAsync(Passphrase, d => d with { HostServices = new HostServicesBackup(null, []) });
        var page = Create();
        using var ctx = page.Context;
        var reauth = new FakeReauth();
        ctx.Services.AddSingleton<IAdminReauthenticator>(reauth);
        var cut = Render(ctx);

        Upload(cut, file.Bytes, file.Name);
        cut.ChangeAt("[data-testid=restore-passphrase]", Passphrase);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");

        cut.ClickAt("[data-testid=restore-button]");
        Assert.False(cut.Find("[data-testid=confirm-restore]").HasAttribute("disabled"));
        if (!signedIn) page.Auth.SetNotAuthorized(); // the session ends with the dialog open
        cut.ClickAt("[data-testid=confirm-restore]");
        if (!signedIn)
        {
            // missed.md 7 item 13: the refusal is shown inside the dialog that was open; nothing was restored.
            cut.WaitForAssertion(() => Assert.Contains("Sign in to the portal. Nothing was restored.", cut.Find("[data-testid=restore-dialog-refusal]").TextContent, StringComparison.Ordinal));
            Assert.Equal("true", cut.Find("[data-testid=restore-dialog]").GetAttribute("data-open"));
            Assert.Null(page.Restores.Current);
            Assert.Empty(await page.Registry.ListAsync());
            return;
        }

        cut.WaitForAssertion(() => Assert.NotNull(page.Restores.Current), TimeSpan.FromSeconds(10));
        await page.Restores.Completion.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.NotNull(await page.Registry.GetAsync("alpha"));
        Assert.Equal(1, reauth.Calls);
    }

    [Fact]
    public async Task AModelAlreadyHere_IsReplacedByDefault_AndKeepingItIsOneChoiceTheConfirmationRepeats()
    {
        // missed.md 7 item 14: "Replace with the backup's" is the default; the choice shows only when a ticked model exists here.
        var file = await BackupFileAsync(null);
        var page = Create(models: Alpha);
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");

        Assert.Equal("true", cut.Find("[data-testid=existing-replace]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=existing-skip]").GetAttribute("aria-pressed"));
        cut.ClickAt("[data-testid=restore-button]");
        Assert.Contains("1 replacing the definition here", cut.Find("[data-testid=restore-plan]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=existing-skip]");
        Assert.Equal("true", cut.Find("[data-testid=existing-skip]").GetAttribute("aria-pressed"));
        Assert.Contains("1 already here are kept as they are", cut.Find("[data-testid=restore-plan]").TextContent, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=select-alpha]", false);
        Assert.Empty(cut.FindAll("[data-testid=existing-mode]")); // nothing ticked exists here: no choice to make
        Assert.Null(page.Restores.Current); // nothing ran
    }

    [Fact]
    public async Task EachOption_SaysWhatItDoes_AndUntickingStartRunningChangesThePlan()
    {
        var file = await BackupFileAsync(null, d => d with
        {
            RunningModels = new Dictionary<string, IReadOnlyList<string>> { ["dgx"] = ["alpha"] },
            AgentUpdatesAutomatic = true,
            History = new BackupHistory([], [], new Dictionary<string, double> { ["alpha"] = 90 }),
        });
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));

        Assert.Contains("1 of the backup's models were running", cut.Find("[data-testid=preview-running]").TextContent, StringComparison.Ordinal);
        Assert.Contains("1 start time", cut.Find("[data-testid=preview-history]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Automatic", cut.Find("[data-testid=preview-agent-updates]").TextContent, StringComparison.Ordinal);
        Assert.Contains("None: the file was made without a passphrase.", cut.Find("[data-testid=preview-keys]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=restore-go-choose]");

        Assert.Contains("Was running", cut.Find("[data-testid=autostart-alpha]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=start-running]").HasAttribute("checked"));
        Assert.True(cut.Find("[data-testid=apply-node-settings]").HasAttribute("checked"));
        Assert.True(cut.Find("[data-testid=import-history]").HasAttribute("checked"));
        Assert.Empty(cut.FindAll("[data-testid=apply-destination]")); // nothing to apply without a destination
        // 7.15: each option says what it does.
        Assert.Contains("automatic agent updates are set on", cut.Find("[data-testid=part-apply-node-settings]").TextContent, StringComparison.Ordinal);
        Assert.Contains("1 start time", cut.Find("[data-testid=part-import-history]").TextContent, StringComparison.Ordinal);
        Assert.Contains("one whose memory doesn't fit is left stopped", cut.Find("[data-testid=part-start-running]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=restore-button]");
        string plan = cut.Find("[data-testid=restore-plan]").TextContent;
        Assert.Contains("1 that was running when the backup was made", plan, StringComparison.Ordinal);
        Assert.Contains("sets automatic agent updates on", plan, StringComparison.Ordinal);
        Assert.Contains("1 start time that are not here", plan, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=start-running]", false);
        cut.ChangeAt("[data-testid=import-history]", false);
        plan = cut.Find("[data-testid=restore-plan]").TextContent;
        Assert.DoesNotContain("Then starts", plan, StringComparison.Ordinal);
        Assert.Contains("Leaves the benchmark, tuning and start-time history as it is.", plan, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=confirm-restore]");

        await page.Restores.Completion.WaitAsync(TimeSpan.FromSeconds(30));
        cut.WaitForAssertion(() => Assert.Contains("Ready", cut.Find("[data-testid=restore-row-alpha]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task NoModelAndAPart_IsRestoredAlone_ThenNothingTicked_TurnsRestoreOff()
    {
        var file = await BackupFileAsync(null, d => d with { History = new BackupHistory([], [], new Dictionary<string, double> { ["alpha"] = 90 }) });
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");

        cut.ChangeAt("[data-testid=select-alpha]", false);
        foreach (string part in new[] { "apply-node-settings", "start-running" })
        {
            if (cut.FindAll($"[data-testid={part}]").Count > 0)
            {
                cut.ChangeAt($"[data-testid={part}]", false);
            }
        }

        Assert.StartsWith("No model:", cut.Find("[data-testid=restore-choice]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=restore-button]");
        Assert.Equal("Restore 1 part?", cut.Find("[data-testid=restore-dialog] h2").TextContent);
        Assert.Contains("Writes no model definition: no model is ticked.", cut.Find("[data-testid=restore-plan]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=confirm-restore]");
        await page.Restores.Completion.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Empty(await page.Registry.ListAsync());
        Assert.Contains(page.Restores.Current!.Notes, n => n.StartsWith("History:", StringComparison.Ordinal));

        cut.ClickAt("[data-testid=restore-step-choose] button");
        cut.ChangeAt("[data-testid=import-history]", false);
        Assert.True(cut.Find("[data-testid=restore-button]").HasAttribute("disabled"));
        Assert.Equal("Restore is off: nothing is ticked. Tick a model or a part.", cut.Find("[data-testid=restore-button-why]").TextContent);
    }

    [Fact]
    public async Task GoingBack_KeepsTheFileThePassphraseAndTheTicks_AndALockedFileUnlocksBesideTheKeysLine()
    {
        var two = new[] { Alpha, new ModelDefinition { Id = "beta", ServedName = "Beta", ModelPath = "Beta" } };
        var file = await BackupFileAsync(Passphrase, null, two);
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]"); // no passphrase: the file is read, its keys stay locked
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        Assert.Contains("Encrypted. Enter the passphrase below", cut.Find("[data-testid=preview-keys]").TextContent, StringComparison.Ordinal);
        Assert.Contains("keys locked", cut.Find("[data-testid=restore-step-preview]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=restore-go-choose]");
        cut.ChangeAt("[data-testid=select-beta]", false);
        cut.ClickAt("[data-testid=restore-step-file] button");
        Assert.Contains("uploaded", cut.Find("[data-testid=restore-step-file]").TextContent, StringComparison.Ordinal);

        // A wrong passphrase beside the keys line says so under the box and keeps everything.
        cut.ClickAt("[data-testid=restore-step-preview] button");
        cut.ChangeAt("[data-testid=restore-passphrase-again]", "wrong one");
        cut.ClickAt("[data-testid=restore-unlock]");
        cut.WaitForAssertion(() => Assert.Contains("Wrong passphrase", cut.Find("[data-testid=restore-unlock-error]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Equal("Preview", Current(cut));

        cut.ChangeAt("[data-testid=restore-passphrase-again]", Passphrase);
        cut.ClickAt("[data-testid=restore-unlock]");
        cut.WaitForAssertion(() => Assert.Contains("1 already here", cut.Find("[data-testid=preview-keys]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Empty(cut.FindAll("[data-testid=preview-unlock]"));

        // The ticks of step 3 and the passphrase of step 1 are still there.
        cut.ClickAt("[data-testid=restore-go-choose]");
        Assert.True(cut.Find("[data-testid=select-alpha]").HasAttribute("checked"));
        Assert.False(cut.Find("[data-testid=select-beta]").HasAttribute("checked"));
        cut.ClickAt("[data-testid=restore-step-file] button");
        Assert.Equal(Passphrase, cut.Find("[data-testid=restore-passphrase]").GetAttribute("value"));
    }

    [Fact]
    public async Task AFileOnTheController_IsChosenFromItsAddress_AndReadThroughTheSamePathAsAnUpload()
    {
        string dir = Path.Combine(_root, "backups");
        Directory.CreateDirectory(dir);
        var page = Create(dir, Alpha);
        using var ctx = page.Context;
        var written = await page.Scheduler.RunNowAsync(); // the file is the test's own
        await page.Registry.DeleteAsync("alpha");

        var cut = Render(ctx, ObjectLinks.RestoreFile(written.FileName!));

        Assert.True(cut.Find($"[data-testid='pick-{written.FileName}']").HasAttribute("checked"));
        Assert.Contains("on the controller", cut.Find("[data-testid=restore-step-file]").TextContent, StringComparison.Ordinal);
        Assert.Contains("16 MiB at most", cut.Find("[data-testid=restore-files] .c-ch .c-note").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=preview-restore]");
        cut.WaitForAssertion(() => Assert.Equal("Preview", Current(cut)), TimeSpan.FromSeconds(10));
        cut.ClickAt("[data-testid=restore-go-choose]");
        Assert.Contains("New", cut.Find("[data-testid=change-alpha]").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("../data/backup-schedule.json")]
    [InlineData("mirbadllm-backup-dgx-20990101-000000.json")]
    public void AFileNameThatIsNotListed_IsRefused_AndNothingIsChosen(string name)
    {
        string dir = Path.Combine(_root, "backups");
        Directory.CreateDirectory(dir);
        var page = Create(dir);
        using var ctx = page.Context;

        var cut = Render(ctx, ObjectLinks.RestoreFile(name));

        Assert.Contains("is not a backup file in the backup folder", cut.Find("[data-testid=restore-file-result]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=preview-restore]").HasAttribute("disabled"));
    }

    [Fact]
    public void AnUploadOver16MiB_IsRefusedBeforeItIsRead()
    {
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);

        Upload(cut, new byte[BackupService.MaxFileBytes + 1], "huge.json");

        cut.WaitForAssertion(() => Assert.Contains("larger than 16 MiB", cut.Find("[data-testid=restore-file-result]").TextContent, StringComparison.Ordinal));
        Assert.True(cut.Find("[data-testid=preview-restore]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task CancelRestore_AsksFirst_AndTheResultSaysWhatStays()
    {
        var file = await BackupFileAsync(null);
        var page = Create();
        using var ctx = page.Context;
        var folders = new FakeCheckpointFolders();
        var keys = new FakeApiKeyStore();
        var restores = new RestoreJobService(page.Registry, keys, new FakeModelRuntime(), new SequencedDownloader(folders) { PollsToComplete = int.MaxValue }, folders,
            new RestoreJobOptions { PollInterval = TimeSpan.FromMilliseconds(5) }, TimeProvider.System, NullLogger<RestoreJobService>.Instance);
        ctx.Services.AddSingleton(restores);
        restores.Start(new RestoreRequest(file.Document, null, ["alpha"], true, false, false));
        await WaitUntilAsync(() => restores.Current!.Models[0].State == RestoreModelState.Downloading);

        var cut = Render(ctx);
        Assert.Equal("Run", Current(cut)); // a running restore opens on its progress
        cut.ClickAt("[data-testid=cancel-restore]");
        Assert.Equal("true", cut.Find("[data-testid=cancel-restore-dialog]").GetAttribute("data-open"));
        Assert.Contains("The download of Alpha stops", cut.Find("[data-testid=cancel-restore-plan]").TextContent, StringComparison.Ordinal);
        Assert.True(restores.Current!.IsRunning); // nothing before the confirmation

        cut.ClickAt("[data-testid=cancel-restore-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("cancelled", cut.Find("[data-testid=restore-ended]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        var left = cut.FindAll("[data-testid=restore-left]").Select(e => e.TextContent.Trim()).ToList();
        Assert.Contains("1 model definition written before the cancel stays: Alpha.", left);
        Assert.Contains("Alpha has its definition, without the download or start the restore had not finished.", left);
        Assert.Equal("1 model: 1 cancelled.", cut.Find("[data-testid=restore-summary]").TextContent);
        Assert.NotNull(await page.Registry.GetAsync("alpha"));
    }

    [Fact]
    public async Task UseTheseSettings_LinksToBackups_WithTheSharesSettingsAndNoPassword()
    {
        var info = new BackupDestinationInfo("smb", "192.0.2.200", "backups", "mirbadllm", "dgx-backup", null, "3.0", "//192.0.2.200/backups/mirbadllm");
        var file = await BackupFileAsync(null, d => d with { BackupDestination = info });
        var page = Create();
        using var ctx = page.Context;
        BackupPageTests.AddDestination(ctx);
        var cut = Render(ctx);
        Upload(cut, file.Bytes, file.Name);
        cut.ClickAt("[data-testid=preview-restore]");

        cut.WaitForAssertion(() => Assert.Contains("Backups were going to //192.0.2.200/backups/mirbadllm; re-enter the password to reconnect",
            cut.Find("[data-testid=preview-destination]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        string href = cut.Find("[data-testid=use-backup-destination]").GetAttribute("href")!;
        Assert.Equal(BackupPages.DestinationPrefill(info), href);
        Assert.Equal("backup?dest=smb&server=192.0.2.200&share=backups&sub=mirbadllm&user=dgx-backup&version=3.0#dest", href);
    }

    [Fact]
    public void FleetRecovery_IsOff_WithItsReasonAndItsSetting_WhenTheMasterIsNotInRecoveryMode()
    {
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);

        Assert.True(cut.Find("[data-testid=restore-mode-fleet]").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find("[data-testid=restore-mode-import]").GetAttribute("aria-pressed"));
        Assert.Contains("MirbadLLM__Recovery__Mode=FleetRestore", cut.Find("[data-testid=restore-mode-hint]").TextContent, StringComparison.Ordinal);
        Assert.Equal("restore-mode-fleet-why", cut.Find("[data-testid=restore-mode-fleet]").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void TheStepsWithNothingYet_SayWhatComesFirst()
    {
        var page = Create();
        using var ctx = page.Context;
        var cut = Render(ctx);

        cut.ClickAt("[data-testid=restore-step-preview] button");
        Assert.NotNull(cut.Find("[data-testid=restore-preview-go-file]"));
        cut.ClickAt("[data-testid=restore-step-choose] button");
        Assert.NotNull(cut.Find("[data-testid=restore-choose-go-file]"));
        cut.ClickAt("[data-testid=restore-step-run] button");
        Assert.Contains("Nothing has changed on this master", cut.Find("[data-testid=restore-not-started]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAddress_CanNameAStep()
    {
        var page = Create();
        using var ctx = page.Context;

        var cut = Render(ctx, "restore?step=3");

        Assert.Equal("Choose", Current(cut));
        Assert.NotNull(cut.Find("[data-testid=restore-choose-go-file]"));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Condition not met within 10 s.");
            await Task.Delay(5);
        }
    }
}
