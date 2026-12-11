# Option C: functional changes

These are changes of behaviour, not of styling. Each one says what changes, why, and where the current behaviour
lives in the code. Paths are relative to `src/MirbadLLM.Web/` unless they start with `src/`. Line numbers are from
the deployed build in this worktree (`origin/main` plus one docs commit). The screens show each change in place.
[coverage.html](coverage.html) maps every current function to its place in option C, and
[findings.html](findings.html) maps every review finding and functional defect to the screen that resolves it.

No function, field or figure is removed. Option C keeps the functional changes of option B's `changes.md` unless a
section below says otherwise, and adds the ones the review's 27 functional defects need. The sections follow the
seven build areas; a change that applies to every screen is in the first section.

## 0. Rules that apply to every screen

1. **One navigation, always on screen.** Five goals in the top bar (Overview, Serve, Evaluate, Operate, Access) and
   the goal's pages in a second bar under it. Every route has one place; the current page is marked in both bars
   and written at the right end of the second bar. Today 8 screens have no place in the menu
   (Components/Layout/MainLayout.razor:76-111; review XC-01).
2. **One destination per kind of link.** A model name opens the model's Overview, a node name opens the node, a
   job opens its Evidence Board, a run opens that run. Today a model link opens Overview from three pages and
   Settings from two (review XC-02).
3. **One confirmation rule.** An action asks first when it stops serving, restarts a model or an agent, deletes,
   publishes, withdraws, revokes, cancels a job, or changes what other admins see. The dialog names the object and
   the consequence. Today Stop model, Update N nodes, Clear history, Delete selected files, Publish, Withdraw,
   Archive, New chat and Cancel restore act on the first click (review XC-03).
4. **Every action reports its outcome where the user is**, and the user stays on the object. Today several pages
   write the result at the top of a long form or navigate away without a message (review XC-04).
5. **A disabled control states what enables it, next to it**, as text. Today the reason is missing, in a tooltip or
   in visually hidden text (review XC-06). The option C check script fails any disabled control without a visible
   reason.
6. **One definition of each count.** Ready, Starting, Failed and Stopped are computed once and used by the top bar,
   the Overview and the Models list; Failed is never counted as Stopped (review XC-10, D-05, D-16).
7. **No sideways scrolling inside a card at 1366 px and wider, and no dropped columns.** Tables carry the unit in
   the column header and use short cell text; on a phone, second-priority columns are left to the object's own page
   (review XC-11, MB-02).
8. **Shared classes live in the shared stylesheet.** A component never relies on another component's scoped CSS
   (review XC-13, D-12, D-13).
