using System.ComponentModel;
using System.Security.Claims;
using System.Text.Json.Nodes;
using MirbadLLM.Orchestration.Multinode;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace MirbadLLM.Web.Mcp;

public sealed partial class MirbadMcpTools
{
    [McpServerTool(Name = "mirbad_list_recipes", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("List bundled install recipes, their pinned artifacts, engine and hardware requirements.")]
    public object ListRecipes() => new { items = InstallRecipe.Catalog };

    [McpServerTool(Name = "mirbad_preview_recipe", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Check recipe requirements on a target without downloading, pulling, starting or stopping anything. Supply modelId to preview the saved deployment before Move.")]
    public async Task<object> PreviewRecipe(string recipeId, string nodeId, string? modelId = null, CancellationToken ct = default)
    {
        var recipe = InstallRecipe.Find(recipeId);
        var moves = services.GetRequiredService<MoveService>();
        if (modelId is null) return await moves.PreviewInstallAsync(recipe, nodeId, ct).ConfigureAwait(false);
        var model = await RequireModel(modelId, ct).ConfigureAwait(false);
        if (model.InstallRecipeId != recipeId)
            throw new McpException("This model is not registered with the specified recipe.");
        return await moves.PreviewRecipeAsync(recipe, model, nodeId, ct).ConfigureAwait(false);
    }

    [McpServerTool(Name = "mirbad_get_recipe_install", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Read the durable install or move status for a recipe model, including checkpoint progress and failure details.")]
    public async Task<object> GetRecipeInstall(string modelId, CancellationToken ct = default)
    {
        var model = await RequireModel(modelId, ct).ConfigureAwait(false);
        if (model.InstallRecipeId is null) throw new McpException("The model has no install recipe.");
        var status = await services.GetRequiredService<MoveService>().GetAsync(modelId, ct).ConfigureAwait(false);
        return new { modelId, model.InstallRecipeId, model.Placement, status };
    }

    [McpServerTool(Name = "mirbad_install_recipe", ReadOnly = false, Destructive = false, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Install a bundled recipe on a target through a placement operation. Checks requirements first, queues all pinned checkpoints and leaves the model stopped.")]
    public async Task<object> InstallFromRecipe(string recipeId, string nodeId, CancellationToken ct = default)
    {
        RequireOperator();
        string actor = "mcp:" + (http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "operator");
        var record = await services.GetRequiredService<MoveService>().InstallRecipeAsync(recipeId, nodeId, new MoveCaller(actor, actor), ct).ConfigureAwait(false);
        return new { modelId = record.ModelId, operationId = record.Id, record.Stage };
    }
}
