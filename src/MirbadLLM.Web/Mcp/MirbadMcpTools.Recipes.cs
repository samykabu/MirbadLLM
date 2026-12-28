using System.ComponentModel;
using System.Security.Claims;
using System.Text.Json.Nodes;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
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
    [Description("Check recipe requirements on a target without downloading, pulling, starting or stopping anything. Supply modelId to preview the saved deployment before Move or the upgradeFrom profile to preview a side-by-side upgrade.")]
    public async Task<object> PreviewRecipe(string recipeId, string nodeId, string? modelId = null, CancellationToken ct = default)
    {
        var recipe = InstallRecipe.Find(recipeId);
        var moves = services.GetRequiredService<MoveService>();
        if (modelId is null) return await moves.PreviewInstallAsync(recipe, nodeId, ct).ConfigureAwait(false);
        var model = await RequireModel(modelId, ct).ConfigureAwait(false);
        if (recipe.UpgradeFrom == modelId)
            return await moves.PreviewInstallAsync(recipe.WithSettingsFrom(model), nodeId, ct).ConfigureAwait(false);
        if (model.InstallRecipeId != recipeId)
            throw new McpException("This model is not registered with the specified recipe.");
        return await moves.PreviewRecipeAsync(recipe, model, nodeId, ct).ConfigureAwait(false);
    }

    [McpServerTool(Name = "mirbad_get_recipe_install", ReadOnly = true, Destructive = false, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Read the durable install or move status for a recipe model, including checkpoint progress and failure details. Supply the operationId from mirbad_refresh_recipe_image to read that image refresh instead.")]
    public async Task<object> GetRecipeInstall(string modelId, string? operationId = null, CancellationToken ct = default)
    {
        var model = await RequireModel(modelId, ct).ConfigureAwait(false);
        if (model.InstallRecipeId is null) throw new McpException("The model has no install recipe.");
        var moves = services.GetRequiredService<MoveService>();
        if (operationId is not null)
        {
            try
            {
                var refresh = await moves.GetRecipeImageRefreshAsync(modelId, operationId, ct).ConfigureAwait(false);
                return new { modelId, model.InstallRecipeId, model.Placement, refresh };
            }
            catch (MoveRefusedException ex)
            {
                throw Refusal(ex);
            }
        }
        var status = await moves.GetAsync(modelId, ct).ConfigureAwait(false);
        return new { modelId, model.InstallRecipeId, model.Placement, status };
    }

    // The action the operation-reference observer writes when the agent image pull closes, so both lines join.
    private const string RecipeRefreshAuditAction = "agent." + OperationKinds.ImagePull;

    [McpServerTool(Name = "mirbad_refresh_recipe_image", ReadOnly = false, Destructive = false, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Rebuild a placed recipe model's engine image on its current node. Placement, settings and checkpoints stay unchanged, and no model is started or stopped. Poll mirbad_get_recipe_install with the returned operationId, then restart the model to use the new image.")]
    public async Task<object> RefreshRecipeImage(string modelId, CancellationToken ct = default)
    {
        RequireOperator();
        ValidateModelId(modelId);
        RecipeImageRefresh refresh;
        try
        {
            refresh = await services.GetRequiredService<MoveService>().RefreshRecipeImageAsync(modelId, CallerActor(), ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is MoveRefusedException or ModelBusyException)
        {
            throw Refusal(ex, " No state was changed.");
        }

        if (refresh.Submitted)
        {
            await Audit(RecipeRefreshAuditAction, modelId, refresh.NodeId, AuditResults.Accepted,
                $"MCP recipe image refresh {refresh.OperationId} of {refresh.Image}").ConfigureAwait(false);
        }
        return new { modelId, operationId = refresh.OperationId, refresh };
    }

    [McpServerTool(Name = "mirbad_install_recipe", ReadOnly = false, Destructive = false, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(JsonObject))]
    [Description("Install a bundled recipe on a target through a placement operation. Checks requirements first, queues all pinned checkpoints and leaves the model stopped. Set settingsFrom to the recipe's upgradeFrom ID to copy compatible settings and keep the original available for rollback.")]
    public async Task<object> InstallFromRecipe(string recipeId, string nodeId, string? settingsFrom = null, CancellationToken ct = default)
    {
        RequireOperator();
        string actor = "mcp:" + (http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "operator");
        var record = await services.GetRequiredService<MoveService>().InstallRecipeAsync(recipeId, nodeId, new MoveCaller(actor, actor), settingsFrom, ct).ConfigureAwait(false);
        return new { modelId = record.ModelId, operationId = record.Id, record.Stage };
    }
}
