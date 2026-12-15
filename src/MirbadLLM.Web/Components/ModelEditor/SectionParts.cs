namespace MirbadLLM.Web.Components.ModelEditor;

/// <summary>
/// Which of its three sections a runtime's editor part draws (<see cref="LlamaCppSection"/>, <see cref="MlxSection"/>):
/// Model settings places each in its own card of its own tab; Add model draws all three.
/// </summary>
[Flags]
public enum SectionParts
{
    Settings = 1,
    Memory = 2,
    Server = 4,
    All = Settings | Memory | Server,
}
