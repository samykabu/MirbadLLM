# Users and roles: progress note

Brief: `work/briefs/users-roles.md`. Branch `feature/users-roles`, pull request into `main` (not merged by us).
Delete this file in the last commit, once the report holds everything.

## Design

- **Roles**: `UserRole` Viewer < Operator < Admin (Core). `RoleGate` (Core) holds the role of the console user whose
  action runs now (AsyncLocal). It is set for every signed-in HTTP request (middleware) and every Blazor event (circuit
  inbound-activity handler), read fresh from the user store each time. Services call `RoleGate.Demand(role)`.
  No console user (background work, `/v1`, `/mcp`) = no gate, as today.
- **/api**: one table (method + route pattern -> role). A route that is not in the table needs Admin; a test walks the
  real endpoints and fails when one is missing from the table.
- **Pages**: a page names the role it needs; `Routes.razor` shows "Needs the ... role" in place of the page (403).
- **Buttons**: `ActionButton Needs="UserRole.X"` turns itself off with the reason. The service gate is what counts.
- **Users**: `users.json`, `JsonUserStore`. The first Admin is made at boot from the admin password and has no own hash
  until they change their password; until then the admin password is their password. Afterwards the admin password is
  the emergency login (audited). Unreadable `users.json`: never overwritten, only the emergency login works.
- **Mail**: `MirbadLLM:Mail:*` with `PublicUrl` (links in mail never use the request's Host header).

## Decisions where the brief was open

- Emergency login works only while that first Admin is turned on and still an Admin.
- `IAdminReauthenticator` actions need Admin, also where the table gives the area to Operators (move of a running
  model, force-commit, unplace of a running model, capability check).
- Stable names: Operator (nearest row: Models).

## Status

- [ ] Core: roles, gate, store, accounts, mail
- [ ] Sign-in, forgot, set password, first run
- [ ] /api table, service gates
- [ ] Screens: Users, Profile, gating per page
- [ ] Backups, demo, ui-check, docs
- [ ] Tests, review, PR, report

## Mutating actions

Filled in while the gates are added.
