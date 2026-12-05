using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Serializes a scenario node reservation with ordinary runtime starts.</summary>
public sealed class ScenarioAdmissions(BenchmarkStore? store = null)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Guid> _reservations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _starts = new(StringComparer.Ordinal);
    private Task? _loadPending;

    internal Task PrimeAsync(CancellationToken ct)
    {
        if (store is null) return Task.CompletedTask;
        lock (_gate)
        {
            if (_loadPending is null || _loadPending.IsFaulted) _loadPending = LoadPendingAsync(store);
            return _loadPending.WaitAsync(ct);
        }
    }

    private async Task LoadPendingAsync(BenchmarkStore journal)
    {
        foreach (var job in await journal.ScenarioJobsAsync().ConfigureAwait(false))
            if (job.Roster is not null && job.NodeId is { } node)
                TryReserve(node, job.Id);
    }

    public bool StartInProgress(string node)
    {
        lock (_gate) return _starts.ContainsKey(node);
    }

    public bool TryReserve(string node, Guid job)
    {
        lock (_gate)
        {
            if (_reservations.TryGetValue(node, out var held)) return held == job;
            if (_starts.ContainsKey(node)) return false;
            _reservations.Add(node, job);
            return true;
        }
    }

    public void Release(string node, Guid job)
    {
        lock (_gate)
            if (_reservations.TryGetValue(node, out var held) && held == job)
                _reservations.Remove(node);
    }

    public IDisposable? BeginStart(string node, Guid? job)
    {
        lock (_gate)
        {
            if (_reservations.TryGetValue(node, out var held))
            {
                if (held == job) return null;
                throw new ModelBusyException($"Node {node} is reserved until its benchmark finishes restoring serving deployments.");
            }

            if (job is not null) throw new ModelBusyException($"The benchmark no longer holds {node}.");
            _starts[node] = _starts.GetValueOrDefault(node) + 1;
            return new StartLease(this, node);
        }
    }

    private void EndStart(string node)
    {
        lock (_gate)
        {
            if (_starts[node] == 1) _starts.Remove(node);
            else _starts[node]--;
        }
    }

    private sealed class StartLease(ScenarioAdmissions owner, string node) : IDisposable
    {
        private ScenarioAdmissions? _owner = owner;
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.EndStart(node);
    }
}
