using System.Text.Json;
using System.Text.Json.Nodes;

namespace MirbadLLM.Core;

/// <summary>Effort is a model-template input. A missing setting preserves the runtime default.</summary>
public static class ReasoningEffort
{
    public static IReadOnlyList<string> Levels { get; } = ["low","medium","high"];
    public static ArraySegment<byte> Apply(ArraySegment<byte> body, RuntimeKind runtime, string? effort)
    {
        if (!Levels.Contains(effort)) return body;
        JsonObject? obj;
        try { obj=JsonNode.Parse(body.AsSpan()) as JsonObject; }
        catch (JsonException) { return body; }
        if (obj is null || obj.ContainsKey("reasoning_effort")) return body;
        var kwargs=obj["chat_template_kwargs"] as JsonObject;
        if (kwargs?.ContainsKey("reasoning_effort")==true || kwargs?["enable_thinking"]?.GetValueKind()==JsonValueKind.False ||
            obj["enable_thinking"]?.GetValueKind()==JsonValueKind.False || obj["thinking"]?.GetValueKind()==JsonValueKind.False) return body;
        if(runtime == RuntimeKind.Mlx)
        {
            if(obj.ContainsKey("chat_template_kwargs") && kwargs is null) return body;
            if(kwargs is null){ kwargs=new JsonObject(); obj["chat_template_kwargs"]=kwargs; }
            kwargs["reasoning_effort"]=effort;
        }
        else obj["reasoning_effort"]=effort;
        return JsonSerializer.SerializeToUtf8Bytes(obj);
    }
}
