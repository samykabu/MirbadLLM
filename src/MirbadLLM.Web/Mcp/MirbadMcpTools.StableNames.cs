using System.ComponentModel;
using System.Text.Json.Nodes;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Router;
using MirbadLLM.Web.Api;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace MirbadLLM.Web.Mcp;

public sealed partial class MirbadMcpTools
{
    [McpServerTool(Name = "mirbad_list_stable_names", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("List the stable names: model names clients are configured with once, each answered by one of an ordered list of models. Shows which model answers each one now.")]
    public async Task<object> ListStableNames(CancellationToken ct = default)
    {
        var views = await services.GetRequiredService<StableNameRouter>().ListAsync(services, services.GetRequiredService<IModelEndpointResolver>(), ct).ConfigureAwait(false);
        return new { items = views.Select(StableNameEndpoints.Describe).ToList() };
    }

    [McpServerTool(Name = "mirbad_get_stable_name", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Get one stable name: its mode, its ordered model list with each model's state, and which model answers it now.")]
    public async Task<object> GetStableName([Description("The stable name, as clients send it in 'model'.")] string name, CancellationToken ct = default)
    {
        var view = await StableNameEndpoints.FindAsync(services, services.GetRequiredService<StableNameRouter>(), services.GetRequiredService<IModelEndpointResolver>(), name, ct).ConfigureAwait(false);
        return StableNameEndpoints.Describe(view ?? throw new McpException($"Stable name '{name}' was not found; use mirbad_list_stable_names to refresh."));
    }

    [McpServerTool(Name = "mirbad_set_stable_name", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Create a stable name, or replace the settings of an existing one. Applies to the next request; nothing restarts. A name that is a model's served name, or an empty list, is refused.")]
    public async Task<object> SetStableName(
        [Description("The stable name: letters, digits, '.', '_', '-' or '/'.")] string name,
        [Description("Model ids in order. Failover takes the first that is Ready.")] string[] modelIds,
        [Description("failover: the first Ready model answers. balance: requests are spread over the Ready models.")] string mode = "failover",
        [Description("For balance: leastBusy (fewest requests in flight) or roundRobin.")] string balancing = "leastBusy",
        [Description("For balance: keep a conversation on one model, so its prompt cache is reused.")] bool keepConversation = true,
        CancellationToken ct = default)
    {
        RequireOperator();
        if (!Enum.TryParse(mode, ignoreCase: true, out StableNameMode parsedMode) || !Enum.IsDefined(parsedMode))
            throw new McpException("mode must be failover or balance.");
        if (!Enum.TryParse(balancing, ignoreCase: true, out StableNameBalancing parsedBalancing) || !Enum.IsDefined(parsedBalancing))
            throw new McpException("balancing must be leastBusy or roundRobin.");
        try
        {
            await services.GetRequiredService<StableNameSettings>().SaveAsync(
                new StableName { Name = name, Models = modelIds ?? [], Mode = parsedMode, Balancing = parsedBalancing, KeepConversation = keepConversation },
                mustBeNew: false, CallerActor(), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            throw new McpException(ex.Message + " No state was changed.");
        }

        return await GetStableName(name.Trim(), ct).ConfigureAwait(false);
    }

    [McpServerTool(Name = "mirbad_delete_stable_name", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Delete a stable name. Clients that send it get 404 model_not_found from their next request. The models are not touched.")]
    public async Task<object> DeleteStableName(string name, CancellationToken ct = default)
    {
        RequireOperator();
        if (!await services.GetRequiredService<StableNameSettings>().DeleteAsync(name, CallerActor(), ct).ConfigureAwait(false))
            throw new McpException($"Stable name '{name}' was not found.");
        return new { name, deleted = true };
    }
}
