using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Router;

namespace MirbadLLM.Web.Api;

/// <summary>Body of <c>PUT /api/stable-names/{name}</c>; the name is the route's.</summary>
public sealed record StableNameRequest(
    IReadOnlyList<string>? Models,
    StableNameMode Mode = StableNameMode.Failover,
    StableNameBalancing Balancing = StableNameBalancing.LeastBusy,
    bool KeepConversation = true);

/// <summary>
/// The admin API of the stable names (<c>/api/stable-names</c>): list, get, set and delete, behind the admin login like
/// the rest of <c>/api</c>. A save or delete is checked and audited by <see cref="StableNameSettings"/> and applies to
/// the next request. Every answer shows what the name does right now, as the Models page does.
/// </summary>
public static class StableNameEndpoints
{
    public static IEndpointRouteBuilder MapStableNameApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/stable-names");

        api.MapGet("", async (HttpContext http, StableNameRouter router, IModelEndpointResolver resolver, CancellationToken ct) =>
            Results.Ok((await router.ListAsync(http.RequestServices, resolver, ct)).Select(Describe)));

        // {**name}: a stable name may contain '/', as served names do.
        api.MapGet("/{**name}", async (string name, HttpContext http, StableNameRouter router, IModelEndpointResolver resolver, CancellationToken ct) =>
            await FindAsync(http.RequestServices, router, resolver, name, ct) is { } view ? Results.Ok(Describe(view)) : NotFound(name));

        api.MapPut("/{**name}", async (string name, StableNameRequest request, HttpContext http, StableNameSettings settings, StableNameRouter router, IModelEndpointResolver resolver, CancellationToken ct) =>
        {
            try
            {
                var saved = await settings.SaveAsync(
                    new StableName { Name = name, Models = request.Models ?? [], Mode = request.Mode, Balancing = request.Balancing, KeepConversation = request.KeepConversation },
                    mustBeNew: false, AdminCallers.FromRequest(http).Actor, ct);
                return Results.Ok(Describe((await FindAsync(http.RequestServices, router, resolver, saved.Name, ct))!));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return Results.Problem(detail: ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });

        api.MapDelete("/{**name}", async (string name, HttpContext http, StableNameSettings settings, CancellationToken ct) =>
            await settings.DeleteAsync(name, AdminCallers.FromRequest(http).Actor, ct) ? Results.NoContent() : NotFound(name));

        return endpoints;
    }

    // With a body: the app re-executes an empty 404 as the "not found" page, which answers a DELETE with 405.
    private static IResult NotFound(string name) =>
        Results.Problem(detail: $"There is no stable name '{name}'.", statusCode: StatusCodes.Status404NotFound);

    public static async Task<StableNameView?> FindAsync(IServiceProvider services, StableNameRouter router, IModelEndpointResolver resolver, string name, CancellationToken ct) =>
        (await router.ListAsync(services, resolver, ct)).FirstOrDefault(v => string.Equals(v.Name.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>A stable name with what it does right now, as the API and MCP answer it.</summary>
    public static object Describe(StableNameView view) => new
    {
        name = view.Name.Name,
        models = view.Name.Models,
        mode = view.Name.Mode,
        balancing = view.Name.Balancing,
        keepConversation = view.Name.KeepConversation,
        answersNow = view.Describe(),
        targets = view.Targets.Select(t => new { modelId = t.ModelId, servedName = t.Endpoint?.ServedName, state = t.StateWord, ready = t.Eligible }),
    };
}
