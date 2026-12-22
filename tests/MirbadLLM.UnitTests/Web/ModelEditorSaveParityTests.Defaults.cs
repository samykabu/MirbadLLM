using System.Globalization;
using Bunit;
using MirbadLLM.Core;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

#pragma warning disable CA1707 // MethodUnderTest_Scenario_ExpectedBehavior test naming style, used throughout this project.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Each field's default in its hint (owner's answer on phase 5, missed 4), on the parity host: per runtime, every sentence of
/// <see cref="ModelFieldDefaults"/> is drawn in the field's hint on Settings and on Add model, and the values a new model
/// starts with in Add model are the ones the hints state (read from the rendered editor, the code that applies them). The
/// sentences themselves are rebuilt from the settings records and the launch-argument builders in
/// <see cref="ModelFieldDefaultsTests"/>. Kept in this class for its fleet, seeds and drivers; no fixture is involved.
/// </summary>
public sealed partial class ModelEditorSaveParityTests
{
    private static string DefaultText(IRenderedComponent<ModelEditor> cut, string field) =>
        cut.Find($"[data-testid=\"{field}-default-hint\"]").TextContent.Trim();

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void Defaults_Settings_DrawEachFieldsDefaultInItsHint(RuntimeKind runtime)
    {
        var seed = Full(runtime);
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);

        foreach (var (field, sentence) in ModelFieldDefaults.ByRuntime[runtime])
        {
            if (runtime == RuntimeKind.LlamaCpp && field is "field-llama-pooling" or "field-llama-dimensions" ||
                runtime == RuntimeKind.Mlx && field == "mlx-parallel")
            {
                // Drawn for an embedding model only (the seed is a chat model); off with its reason under a quantized KV cache.
                Assert.Empty(cut.FindAll($"[data-testid=\"{field}-default-hint\"]"));
                continue;
            }

            Assert.Equal(sentence, DefaultText(cut, field));
        }
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void Defaults_AddModel_DrawEachFieldsDefault_AndANewModelStartsAtIt(RuntimeKind runtime)
    {
        using var host = Host([]);
        var cut = host.Open(id: null);
        var wizard = new WizardDriver(cut);
        wizard.Set("field-node", runtime == RuntimeKind.Mlx ? "mac" : "pc");
        wizard.Choose($"placement-runtime-{Key(runtime)}");
        // Fields that show only with their switch on or a draft folder, in steps not reached yet (drawn, hidden).
        if (runtime is RuntimeKind.Vllm or RuntimeKind.Sglang)
        {
            cut.ClickAt("[data-testid=field-speculative-enabled]");
        }

        if (runtime == RuntimeKind.Mlx)
        {
            cut.ChangeAt("[data-testid=mlx-draft-model]", "drafts/small");
        }

        var checkedValues = 0;
        foreach (var (field, sentence) in ModelFieldDefaults.ByRuntime[runtime])
        {
            if (runtime == RuntimeKind.Vllm && field == "field-mamba-cache-mode" ||
                runtime == RuntimeKind.LlamaCpp && field is "field-llama-pooling" or "field-llama-dimensions")
            {
                // A hybrid checkpoint, an embedding model: not drawn for a new chat model.
                continue;
            }

            Assert.Equal(sentence, DefaultText(cut, field));

            // The value a new model starts with, as the editor applies it, is the one the hint states.
            if (field == "field-registry-username" || cut.Find($"[data-testid=\"{field}\"]") is not { } input ||
                (input.GetAttribute("value") ?? "") is not { Length: > 0 } value)
            {
                Assert.DoesNotMatch(@"\d", sentence.Replace("$oauthtoken", "", StringComparison.Ordinal)); // empty: no number claimed
                continue;
            }

            string shown = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number.ToString("N0", CultureInfo.InvariantCulture) : value;
            Assert.Contains($" {shown}", sentence, StringComparison.Ordinal);
            checkedValues++;
        }

        Assert.True(checkedValues > 0, "Add model should show at least one value a hint states.");
    }

    [Theory]
    [InlineData(RuntimeKind.Sglang)]
    [InlineData(RuntimeKind.Nim)]
    [InlineData(RuntimeKind.TensorFold)]
    [InlineData(RuntimeKind.Basalt)]
    public void Defaults_RegistryUsername_LeftEmpty_IsSavedAsTheHintSays(RuntimeKind runtime)
    {
        var seed = Seed(runtime);
        using var host = Host([seed]);
        var editor = new SettingsDriver(host.Open(seed.Id));
        editor.Set("field-registry-token", "registry token");
        editor.Set("field-registry-username", "");
        editor.Save();

        string username = host.Registry.SingleSave().Container!.RegistryLogin!.Username;
        Assert.Equal($"Empty: {username}.", ModelFieldDefaults.For(runtime, "field-registry-username"));
    }
}
