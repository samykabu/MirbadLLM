namespace MirbadLLM.Core;

/// <summary>
/// Authentication knobs, bound from the same <c>MirbadLLM</c> configuration section as
/// <see cref="MirbadLLMOptions"/> (kept separate: <see cref="MirbadLLMOptions"/> itself is frozen for
/// Phase 1 — see <c>docs/architecture.md</c>).
/// </summary>
public sealed class AuthOptions
{
    /// <summary>The admin password (env <c>MirbadLLM__AdminPassword</c>): the first Admin is made from it, and it stays
    /// their emergency login. Empty on a new master: the first visit asks to create the first Admin.</summary>
    public string? AdminPassword { get; set; }

    /// <summary>When true, <c>/v1/*</c> requires an active Inference API key even before one has ever been
    /// created (normally <c>/v1/*</c> stays open until the first Inference key exists).</summary>
    public bool RequireApiKey { get; set; }
}
