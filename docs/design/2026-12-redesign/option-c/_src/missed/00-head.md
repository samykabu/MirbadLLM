# Option C: what option B and the function map missed or got wrong

Option B and `current-functions.md` were made by another model. For option C the application source was read again,
area by area: every page in `src/MirbadLLM.Web/Components/Pages/`, the shell in `Components/Layout/`, the shared
pieces in `Components/Ui/`, `Components/ModelEditor/` and `Components/Widgets/`. This file lists what that reading
found: functions, fields, states, messages, limits and figures that the map does not list or lists wrongly, and
things option B shows wrongly or leaves out. Each entry gives the source location and the option C screen that now
shows it. The same items appear in [coverage.html](coverage.html) marked "found in source".

Paths are relative to `src/MirbadLLM.Web/` unless they start with `src/`. Line numbers are from the deployed build
in this worktree (`origin/main` plus one docs commit). The sections below follow the seven build areas.
