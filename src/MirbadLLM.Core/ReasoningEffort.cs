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

    /// <summary>
    /// Runtimes that read a request's top-level <c>reasoning_effort</c>. MLX reads it only as a template input; TensorFold and
    /// NIM are not known to read it.
    /// </summary>
    public static bool TakesTopLevelEffort(RuntimeKind runtime) =>
        runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.Sglang or RuntimeKind.Basalt;

    private static readonly string[] Switches = ["enable_thinking", "thinking"];

    /// <summary>True for a request that turns thinking off with a switch, at the top level or in <c>chat_template_kwargs</c>.</summary>
    public static bool TurnsThinkingOff(ArraySegment<byte> body)
    {
        JsonObject? obj;
        try { obj=JsonNode.Parse(body.AsSpan()) as JsonObject; }
        catch (JsonException) { return false; }
        return new[]{obj,obj?["chat_template_kwargs"] as JsonObject}.Any(holder => Switches.Any(name => holder?[name]?.GetValueKind()==JsonValueKind.False));
    }

    /// <summary>
    /// <see cref="ThinkingOffMode.LowestEffort"/>: a request that turns thinking off (<c>enable_thinking</c> or <c>thinking</c>
    /// false, at the top level or in <c>chat_template_kwargs</c>) loses those switches and gets <c>reasoning_effort</c> at the
    /// lowest level instead. A request that names its own effort, and a runtime that does not take <see cref="TakesTopLevelEffort"/>, are left alone.
    /// </summary>
    public static ArraySegment<byte> ApplyThinkingOff(ArraySegment<byte> body, RuntimeKind runtime, ThinkingOffMode mode)
    {
        if (mode != ThinkingOffMode.LowestEffort || !TakesTopLevelEffort(runtime)) return body;
        JsonObject? obj;
        try { obj=JsonNode.Parse(body.AsSpan()) as JsonObject; }
        catch (JsonException) { return body; }
        var kwargs=obj?["chat_template_kwargs"] as JsonObject;
        if (obj is null || obj.ContainsKey("reasoning_effort") || kwargs?.ContainsKey("reasoning_effort")==true) return body;
        bool off=false;
        foreach (var holder in new[]{obj,kwargs})
        {
            foreach (string name in Switches)
            {
                if (holder?[name]?.GetValueKind()!=JsonValueKind.False) continue;
                holder.Remove(name);
                off=true;
            }
        }
        if (!off) return body;
        if (kwargs?.Count==0) obj.Remove("chat_template_kwargs");
        obj["reasoning_effort"]=Levels[0];
        return JsonSerializer.SerializeToUtf8Bytes(obj);
    }
}
