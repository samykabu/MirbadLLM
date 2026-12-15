namespace MirbadLLM.Web.Components.ModelEditor;

/// <summary>
/// Which card of a runtime's settings <see cref="LlamaCppSection"/> or <see cref="MlxSection"/> draws in option C, so the
/// Settings page can place each card in its tab (model-settings: "How it runs" holds Memory and context, the runtime's
/// tuning and the Estimate; "Server and lifecycle" holds Server and image, and the Start and stop card takes the
/// auto-start switch). <see cref="All"/> draws every card in that order with the switch in Server and image, so a page
/// that places none of them still shows every field. The classic look ignores it.
/// </summary>
public enum EditorCard
{
    /// <summary>Every card: Memory, Tuning, Estimate, Server (with the auto-start switch).</summary>
    All,

    /// <summary>"Memory and context": budget, context per request, concurrent requests, KV cache type and the fit check.</summary>
    Memory,

    /// <summary>"llama.cpp tuning" or "MLX tuning".</summary>
    Tuning,

    /// <summary>"Estimate": the memory estimate as a table.</summary>
    Estimate,

    /// <summary>"Server and image": the runtime version and the extra args.</summary>
    Server,

    /// <summary>Only the "With MirbadLLM" auto-start switch as a field, for the page's Start and stop card.</summary>
    AutoStart,
}
