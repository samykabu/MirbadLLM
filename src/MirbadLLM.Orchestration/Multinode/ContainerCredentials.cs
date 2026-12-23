using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>The secret values of one container start: read from the saved tokens just before they are sent, and kept nowhere else.</summary>
public sealed record ResolvedContainerCredentials(LaunchEnvironment Environment, RegistryCredentials? Registry)
{
    public static ResolvedContainerCredentials None { get; } = new(LaunchEnvironment.None, null);
}

/// <summary>Turns the saved-token names on a SGLang or NIM model into values.</summary>
public static class ContainerCredentials
{
    /// <exception cref="ModelStartConflictException">A named token isn't saved, so the start can't go ahead.</exception>
    public static async Task<ResolvedContainerCredentials> ResolveAsync(ITokenStore? tokens, ModelDefinition model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (SettingsNamingTokens(model) is not { } settings)
        {
            return ResolvedContainerCredentials.None;
        }

        var saved = tokens is null ? [] : await tokens.ListAsync(ct).ConfigureAwait(false);
        async Task<string> ValueOf(string tokenName, string usedFor)
        {
            var token = saved.FirstOrDefault(t => string.Equals(t.Name, tokenName, StringComparison.OrdinalIgnoreCase));
            string? value = token is null ? null : await tokens!.GetValueAsync(token.Id, ct).ConfigureAwait(false);
            return value ?? throw new ModelStartConflictException(
                $"Model '{model.Id}' needs the saved token '{tokenName}' for {usedFor}, but it isn't under Access > Tokens.");
        }

        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (variable, tokenName) in settings.SecretEnv ?? new Dictionary<string, string>())
        {
            variables[variable] = await ValueOf(tokenName, variable).ConfigureAwait(false);
        }

        RegistryCredentials? registry = settings.RegistryLogin is { } login
            ? new RegistryCredentials { Username = login.Username, Password = await ValueOf(login.TokenName, "its registry login").ConfigureAwait(false) }
            : null;
        return new ResolvedContainerCredentials(new LaunchEnvironment(variables, [.. variables.Keys]), registry);
    }

    /// <summary>
    /// The models that name the saved token <paramref name="tokenName"/> (ignoring case, as a start reads it) and what each
    /// reads it for: "secret variable HF_TOKEN" or "registry login for nvcr.io". Only the models whose start would read it
    /// (<see cref="ResolveAsync"/>), so Access › Tokens says what deleting or renaming the token breaks.
    /// </summary>
    public static IReadOnlyList<SavedTokenUse> UsesOf(IEnumerable<ModelDefinition> models, string tokenName)
    {
        ArgumentNullException.ThrowIfNull(models);
        List<SavedTokenUse> uses = [];
        foreach (var model in models.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (SettingsNamingTokens(model) is not { } settings)
            {
                continue;
            }

            foreach (var (variable, name) in (settings.SecretEnv ?? new Dictionary<string, string>()).OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (string.Equals(name, tokenName, StringComparison.OrdinalIgnoreCase))
                {
                    uses.Add(new SavedTokenUse(model.Id, $"secret variable {variable}"));
                }
            }

            if (settings.RegistryLogin is { } login && string.Equals(login.TokenName, tokenName, StringComparison.OrdinalIgnoreCase))
            {
                uses.Add(new SavedTokenUse(model.Id, $"registry login for {login.Host}"));
            }
        }

        return uses;
    }

    private static ContainerRuntimeSettings? SettingsNamingTokens(ModelDefinition model) =>
        model.Runtime is RuntimeKind.Sglang or RuntimeKind.Nim or RuntimeKind.TensorFold or RuntimeKind.Basalt && model.Container is { } settings &&
        (settings.SecretEnv is { Count: > 0 } || settings.RegistryLogin is not null) ? settings : null;
}

/// <summary>A model that reads a saved token when it starts, and what for ("secret variable HF_TOKEN").</summary>
public sealed record SavedTokenUse(string ModelId, string UsedFor);
