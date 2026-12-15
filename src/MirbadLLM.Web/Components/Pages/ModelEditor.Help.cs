namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// The help of the Settings fields that had none (changes.md 3, new 9: a help button on every field). The wording only
/// repeats what the old editor said beside each field. The parts package owns <see cref="ModelFieldHelp"/>; these move
/// there when it is merged (listed in phase5/settings.md).
/// </summary>
internal static class SettingsHelp
{
    public static readonly FieldHelpText ReasoningEffort = new(
        What: "The reasoning effort a chat request gets when it does not name one: low, medium or high.",
        Why: "Higher effort thinks longer before it answers. It needs a checkpoint or chat template that supports effort levels.",
        Example: "Runtime default for most models; medium for a reasoning model that clients call without the field.");

    public static readonly FieldHelpText ModelFamily = new(
        What: "The model's family as the Model Almanac names it, for example Gemma 3 12B.",
        Why: "A recipe published to the Almanac is filed under this family, so others find it next to the same model.",
        Example: "Gemma 3 12B. Leave it empty when the model is not published.");

    public static readonly FieldHelpText AdvertisedContext = new(
        What: "The longest context the checkpoint is made for, in tokens, as its card or config says.",
        Why: "Clients and the catalog show it; the context per request below is what the runtime actually allows.",
        Example: "131072 for a model card that says 128K.");

    public static readonly FieldHelpText ContainerImage = new(
        What: "The container image the runtime runs in, with its tag.",
        Why: "MirbadLLM owns the model path, served name, host and port; the image decides the runtime's version.",
        Example: "lmsysorg/sglang with a pinned tag rather than latest.");

    public static readonly FieldHelpText ContainerDigest = new(
        What: "The sha256 digest the image must match.",
        Why: "A node that only runs approved images refuses an image without a digest it knows.",
        Example: "sha256:… copied from the registry page of that tag.");

    public static readonly FieldHelpText ContainerExtraArgs = new(
        What: "More flags for the server, one flag and its value per line.",
        Why: "They are appended last, after the flags MirbadLLM sets.",
        Example: "--mem-fraction-static 0.8");

    public static readonly FieldHelpText Env = new(
        What: "Environment variables of the container, one NAME=value per line.",
        Why: "Some images read their settings from the environment. These values show in the portal and the API, so never put a key here.",
        Example: "NIM_MAX_MODEL_LEN=32768");

    public static readonly FieldHelpText SecretEnv = new(
        What: "Environment variables whose value is a saved token, one NAME=token name per line.",
        Why: "The value is read when the model starts and never shows on this page. Save it under Access > Tokens first.",
        Example: "NGC_API_KEY=my NGC key");

    public static readonly FieldHelpText RegistryToken = new(
        What: "The saved token that logs in to the image's registry, picked by name.",
        Why: "A private image cannot be pulled without it. The token is sent only to this image's registry.",
        Example: "my NGC key, for an image on nvcr.io.");

    public static readonly FieldHelpText RegistryUsername = new(
        What: "The user name of the registry login.",
        Why: "Most registries need a user name with the token.",
        Example: "$oauthtoken on nvcr.io.");

    public static readonly FieldHelpText BasaltPack = new(
        What: "The file name of the Basalt pack inside the model folder.",
        Why: "Basalt loads this one file; the folder may hold more than one pack.",
        Example: "model.basalt");

    public static readonly FieldHelpText ContextPerRequest = new(
        What: "The most tokens one request may hold: prompt and answer together.",
        Why: "A longer context needs more KV cache memory for every request in flight.",
        Example: "8192");

    public static readonly FieldHelpText ConcurrentRequests = new(
        What: "How many requests the server works on at the same time.",
        Why: "Each one holds its own KV cache, so more requests need more memory.",
        Example: "1 for one user; 4 for a small team.");

    public static readonly FieldHelpText KvCacheType = new(
        What: "The number format of the KV cache.",
        Why: "A smaller format fits a longer context or more requests in the same memory, at some cost in quality.",
        Example: "auto, the runtime's default.");

    public static readonly FieldHelpText ShortRead = new(
        What: "Prompt parts up to this many tokens are read through decode windows.",
        Why: "It changes how fast short prompts are read. Leave it empty for Basalt's default (64); 0 reads every part through the batched prompt path.",
        Example: "64");

    public static readonly FieldHelpText ImageInput = new(
        What: "Whether the model reads images, and where they are decoded.",
        Why: "Off saves memory for a text-only model.",
        Example: "In the engine (dynamic) for a vision model.");
}
