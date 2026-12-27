namespace MirbadLLM.Agent.Contracts;

/// <summary>The only external TensorFold server the agent can provision. No caller-supplied builds or mounts.</summary>
public static class NemoChonkRecipe
{
    public const string Id = "nemochonk-nano-95b-tensorfold-1410";
    public const string Image = "ghcr.io/ashhart/tensorfold:v1.4.10";
    public const string Digest = "sha256:c7e971be0b26dfb91850d29d99e0bf3d6bf0ab44e83453614daa2d3b6e15b264";
    public const string Pinned = "ghcr.io/ashhart/tensorfold@" + Digest;
    public const string Volume = "mirbad-tensorfold-nemochonk-1.4.10-sm121";
    public const string BuilderFeature = "recipes.tensorfold.nemochonk.1.4.10.sm121.v1";
    public const string VolumeFeature = "recipes.tensorfold.nemochonk.1.4.10.sm121.volume";
}
