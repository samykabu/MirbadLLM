using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;

namespace MirbadLLM.Router;

/// <summary>Null minutes inherit the deployment default. Pinning preserves the preferred timeout.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SpeechPolicy(int? IdleMinutes = null, bool KeepLoaded = false);

/// <summary>The controller is the only writer. Readers see either complete snapshot, including during a save.</summary>
internal sealed class SpeechPolicies
{
    private readonly string _path;
    private volatile Dictionary<string, SpeechPolicy> _values = [];
    public string? Error { get; }

    public SpeechPolicies(string dataPath)
    {
        _path = Path.Combine(dataPath, "speech-policies.json");
        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, SpeechPolicy>>(File.ReadAllText(_path));
            if (values is null || values.Any(pair => !SpeechModel.Catalog.Any(c => c.Key == pair.Key)
                    || pair.Value is null || pair.Value.IdleMinutes <= 0))
                throw new JsonException();
            _values = values;
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Error = "Cannot read speech-policies.json. Automatic unloading is paused. Check the file and restart the controller.";
        }
    }

    public SpeechPolicy Get(string key) => _values.GetValueOrDefault(key) ?? new();

    // The caller serializes updates with unload decisions.
    public string? Save(string key, SpeechPolicy expected, SpeechPolicy value)
    {
        if (Error is not null) return Error;
        if (value.IdleMinutes <= 0) return "Enter a positive number of minutes or use the server default.";
        if (Get(key) != expected) return "Settings changed. Close this dialog and reopen it.";
        var next = new Dictionary<string, SpeechPolicy>(_values) { [key] = value };
        if (value == new SpeechPolicy()) next.Remove(key);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(next));
            File.Move(_path + ".tmp", _path, overwrite: true);
            _values = next;
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "Speech settings could not be saved. Check the controller data directory.";
        }
    }
}
