# Phase 2, package "models": notes

Branch `redesign/c-phase2-models`, from `redesign/c-phase2` at 63dec5e. Preview port 8092.

## 1. What the package is and its state

The Models list (`/models`, option C's screen `serve`), the stable names card on it, the node and tag filters, and the
"status not read" reading of the live data (D-06).

State: in work. Done so far: the live snapshot tells a failed state read from "not asked" and keeps the last good
reading; the model's header no longer keeps an earlier state when the list read fails.

## 2. What another package may call or rely on

### 2.1 The live snapshot: status not read (D-06)

`LiveSnapshot` (`src/MirbadLLM.Web/LiveDataService.cs`) has three new members. Nothing else about it changed:
`Statuses` is still null when the read failed, and `Error` still starts with "Could not read model states".

| Member | Meaning |
| --- | --- |
| `bool StatusesNotRead` | The states were asked for, a runtime is registered, and the read threw. False when nobody asked or no runtime exists. |
| `IReadOnlyDictionary<string, ModelStatus>? LastStatuses` | The last states that were read. Equal to `Statuses` after a good read; the earlier reading while `StatusesNotRead`; null until one read succeeded. |
| `DateTimeOffset? LastStatusesAt` | When `LastStatuses` was read. |

Rule for a reader: when `StatusesNotRead`, a model's state is not known. Show "Unknown" (or "State not read"), give
`ModelControlFacts.State = null` so the controls say "Needs a state reading", and show `LastStatuses` only as "Ready at
HH:mm". Never fall back to Stopped.

## 3. Decisions and differences from the design

(filled in as the work goes)

## 4. Coverage

(filled in at the end)

## 5. What the lead must do when integrating

(filled in at the end)
