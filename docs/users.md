# Users and roles

Everyone who opens the MirbadLLM console signs in with a user of their own. A user has one role. API clients are not
users: `/v1`, `/metrics` and `/mcp` keep their API keys, and nothing here changes them.

## The three roles

| | Viewer | Operator | Admin |
|---|---|---|---|
| Overview, Monitoring, What's new | sees | sees | sees |
| Models: add, edit, delete, install, download, start, stop, clear an error, move a stopped model | sees | does | does |
| Playground | chats with models that are Ready | also starts a model | also starts a model |
| Evaluate: benchmarks, tuning, scenarios, reviews; archive and delete results, jobs, runs and scenarios | sees | does | does |
| Publishing (Model Almanac) | no | no | does |
| Nodes, services, backup, restore, agent updates | sees | sees | does |
| API keys, saved tokens, users | no | no | does |
| Own profile | yes | yes | yes |

Moving or unplacing a model that runs, a forced move and a deployment's capability check need an Admin: they stop or
change something in use. A control you may not use is hidden, or off with the reason beside it ("Needs the Admin
role"). The server checks the role again on every action and on every `/api` route.

## The first Admin

- **An installation that has an admin password** (`MIRBADLLM_ADMIN_PASSWORD`, or one changed in the console before
  there were users): at its first start with users, MirbadLLM makes the user `admin` from it. Sign in as `admin` with
  the same password. Then set a password of your own under **Profile**.
- **A new installation without one**: the first person to open the console makes the first Admin. This page works only
  while there is no user, so open it right after the start, or set `MIRBADLLM_ADMIN_PASSWORD` before it.

The admin password stays valid for that first Admin after they set their own. It is the emergency way in, and each use
is in the audit log. To close it, remove `MIRBADLLM_ADMIN_PASSWORD` and
`admin-password.hash` in the data folder; do that only when another Admin can sign in.

## Add a person

An Admin opens **Access › Users** and presses **Add user…**: a user name, an email address and a role. MirbadLLM mails
a link to choose a password. It works once, for 24 hours; **Invite again…** sends a new one and ends the old one.

Without mail settings, or when the mail fails, the page shows the link once. Send it to the person yourself.

**Role…** changes a role. **Turn off…** ends a person's access and keeps their name in the audit log. Both, and a new
password, sign the person out everywhere. Nobody can change their own role or turn themselves off, and the last Admin
stays an Admin.

## Mail

Set these for the master, in `deploy/.env` or as settings, and restart it. **Access › Users** says whether mail is ready.

| Variable in `deploy/.env` | Setting | Default | What it is |
|---|---|---|---|
| `MIRBADLLM_MAIL_HOST` | `MirbadLLM:Mail:Host` | empty: no mail | SMTP server |
| `MIRBADLLM_MAIL_PORT` | `MirbadLLM:Mail:Port` | `587` | SMTP port |
| `MIRBADLLM_MAIL_STARTTLS` | `MirbadLLM:Mail:StartTls` | `true` | Encrypt with STARTTLS. Turn it off only for a relay on the same machine |
| `MIRBADLLM_MAIL_USER` | `MirbadLLM:Mail:User` | empty | SMTP user |
| `MIRBADLLM_MAIL_PASSWORD` | `MirbadLLM:Mail:Password` | empty | SMTP password. It is never shown, logged or saved |
| `MIRBADLLM_MAIL_FROM` | `MirbadLLM:Mail:From` | the user | The sender's address |
| `MIRBADLLM_PUBLIC_URL` | `MirbadLLM:Mail:PublicUrl` | empty: no mail | The address people open the console at. Links in mail start with it |

Port 465 (TLS from the first byte) is not supported; use 587. For Gmail, make an app password for the account and use
it as the SMTP password: Gmail refuses the account's own one.

## A forgotten password

- **With mail**: **Forgot password?** on the sign-in page sends a link that works once, for 30 minutes. A second
  request within 10 minutes sends nothing, and neither does one from somebody whose invite is still open. The answer is
  the same whether or not the user exists.
- **Without mail**: another Admin presses **Send reset link…** on **Access › Users** and passes the link on.
- **No Admin can sign in**: set `MIRBADLLM_ADMIN_PASSWORD` in `deploy/.env`, restart the master and sign in as the
  first Admin (`admin`, unless they chose another name on the first visit) with it. If the password was once changed in
  the console, `admin-password.hash` in the data folder counts instead of the setting; delete that file first.
- **`users.json` is damaged**: MirbadLLM leaves the file as it is, logs an error and lets the admin password in, with
  any user name, as an emergency Admin. Put the file back from a backup and restart. Do not just delete it: on a
  master with no users and no admin password, the next visitor becomes the Admin. Set `MIRBADLLM_ADMIN_PASSWORD` first.

## Where users are kept

`users.json` in the master's data folder: names, addresses, roles and password hashes, never a password. A backup made
with a passphrase carries the users in its encrypted part; one without a passphrase carries none. Fleet disaster
recovery brings them all back; restoring a configuration adds the ones that are missing and changes nobody.
