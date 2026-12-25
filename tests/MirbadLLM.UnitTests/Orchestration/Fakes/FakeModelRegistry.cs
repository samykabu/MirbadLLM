using MirbadLLM.Core;

namespace MirbadLLM.UnitTests.Orchestration.Fakes;

/// <summary>
/// In-memory <see cref="IModelRegistry"/> fake so runtime/metrics/resolver tests don't need disk I/O. Lists the models in the
/// real registry's order: as saved, a model saved again last.
/// </summary>
internal sealed class FakeModelRegistry : IModelRegistry
{
    private readonly Lock _gate = new();
    private List<ModelDefinition> _models = []; // replaced, never changed: a list already read stays as it was

    public FakeModelRegistry Add(ModelDefinition model)
    {
        Save(model);
        return this;
    }

    public Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ModelDefinition>>(_models);

    public Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default)
        => Task.FromResult(_models.Find(m => m.Id == id));

    /// <summary>Thrown by every save (a disk or validation failure).</summary>
    public Exception? UpsertThrows { get; set; }

    public Task UpsertAsync(ModelDefinition model, CancellationToken ct = default)
    {
        if (UpsertThrows is { } error)
        {
            throw error;
        }

        Save(model);
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            int before = _models.Count;
            _models = [.. _models.Where(m => m.Id != id)];
            return Task.FromResult(_models.Count < before);
        }
    }

    private void Save(ModelDefinition model)
    {
        lock (_gate)
        {
            _models = [.. _models.Where(m => m.Id != model.Id), model];
        }
    }
}
