# Phase 8, package css (wave 2): the last old branches, UiKit, app.css and Bootstrap

Branch `redesign/c-phase8-css`, worktree `work/c-p8-css`, preview port 8093. Items 5 (the files the runtime package held
in wave 1) and 6 of `BUILD-PHASE8.md`.

## 1. State

In progress. Base 87ead0d: whole test project 7,143 tests, 7,128 passed, 15 skipped, 0 failed.

- Done (ca4fe42): the old branch of the model editor's parts and of the model header is deleted; `UiKit`,
  `ConfirmDialog.DangerFill` and the dead scoped rules of those parts are gone; tests rewritten.
- Done: `c.css` loses `.c-oldframe` and `.c-notices:not(.c-notices--c)`.
- Running: the browser pass over every route (base image, full state) that lists the classes in the DOM.
- Left: app.css rules, Bootstrap, the image comparison, the UI checks, the notes' lists.
