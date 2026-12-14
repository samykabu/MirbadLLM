# Phase 4 package "jobs": the three owner decisions on phase 3, and the filter by model on All jobs

Branch `redesign/c-phase4-jobs`, worktree `work/c-p4-jobs`, cut from `redesign/c-phase4` at 4a7c6c7 (waves 1 and 2
merged). Preview port 8092 (container `mirbadllm-p4-jobs`).

## 1. What the package is and where it stands

State: in progress. This file is written early and kept current.

1. The Summary's "Running now" counts jobs only (owner decision 1 on phase 3).
2. Start tuning and Run benchmark are off while a recovery job holds the model (owner decision 2).
3. No exception message reaches a page or a saved job note (owner decision 3).
4. A filter by model on All jobs, `jobs?model=<id>#all` (NAV-01, NAV-04), and the links that phase 3 left unfiltered.

## 2. What another package may call or rely on

Planned (filled in exactly as built):

- `ObjectLinks.AllJobsOf(string modelId)`: `jobs?model=<escaped id>#all`. `ObjectLinks.AllJobs` (`jobs#all`) stays.
- `JobRecoveryWatch.HoldingAsync(string? nodeId)`: the job that needs recovery and holds that node, by the service's
  own rule; null when none.
- `BenchmarkJobResults.PlainReason(string?)`: the one cleanup of a saved note, reason or error before a page shows it.
- `BenchmarkJobResults.PlainCause(Exception)`: the plain sentence a job saves instead of an exception's message.
