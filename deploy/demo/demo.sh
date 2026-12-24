#!/usr/bin/env bash
# The entrypoint of the demo image (deploy/Dockerfile, target "demo"; docs/setup.md, "Demo"): a master and two node
# agents in one container, on the pieces of the development fleet (tools/dev-multinode): the agents' DevFakeRuntime and
# the master's development join-token helper. No GPU, no Docker socket, no model files.
#
#   docker run --rm -p 127.0.0.1:8080:8080 ghcr.io/samykabu/mirbadllm-demo
#
# Everything on screen is fake: the nodes demo-dgx (128 GiB unified) and demo-pc (two 24 GiB GPUs) are processes in this
# container, the models are small servers that answer with made-up text, and the traffic is this script calling /v1 in a
# loop, so the benchmark and token figures mean nothing. The agents, mTLS, admission, the router and the UI are the real
# code. Downloads, image pulls and host services do not work here. The state is in /tmp and goes with the container.
#
# Not a deployment: the master runs in the Development environment (both development switches refuse to start outside
# it) with no API key and with three users whose password is printed here: admin, operator and viewer (one per role),
# "demo-password". So anyone who reaches the published port has full control of it. Mail goes nowhere: a fake sender writes
# invites and reset links to the master's log ($ROOT/logs/master.log in the container). Publish the port on loopback, as
# above, and publish only 8080: the agents listen on the container's loopback, and the enroll
# listener (8443) has no use outside it.
#
# States for looking at the UI (tools/ui-check/README.md, "States the default demo does not show"). DEMO_STATES is a list
# of words, separated by commas or spaces. Unset, the demo is the calm fleet above, which is what the released image
# shows: every step of a state below sits behind "has <state>".
#
#   docker run --rm -p 127.0.0.1:8080:8080 -e DEMO_STATES=attention ghcr.io/samykabu/mirbadllm-demo
#
#   attention  the calm fleet plus what needs the operator: a Failed model (fake-vision), a model that stays Starting
#              (fake-reasoner, on a third node demo-lab), a Stopped model (fake-embed), a node waiting for approval
#              (demo-new), an Offline node (demo-old) that holds a model (fake-archive), and a benchmark job on
#              demo-old that needs recovery, which keeps demo-old paused. The master restarts once after seeding.
#   takeover   a node that follows another master (demo-away): the takeover banner.
#   empty      the two nodes and no model: the first run. Not with attention.
#   firstrun   the master alone and without users: the first visit, which makes the first Admin. No fleet.
#   recovery   the master alone, in recovery mode (MirbadLLM__Recovery__Mode=FleetRestore): the recovery banner. No fleet.
#   jobs       finished evaluation work: saved benchmark runs and a tuning run of fake-coder, run for real through the API
#              (about 100 s more at start, so the fake models answer at 4 ms a token instead of 20 in this state), and four
#              finished benchmark jobs of a saved suite: Completed with a technical baseline, Failed, baseline only, and
#              Cancelled. Not with empty. tools/ui-check/README.md lists the job ids.
#   running    a tuning run of fake-coder that keeps running: when one ends, the next starts. Not with empty.
#   library    what the library screens show: saved benchmark and tuning runs under fixed ids (one published, one
#              withdrawn, one whose status the portal does not give, one failed, two of a removed model fake-retired),
#              scenarios with revisions (one archived, one with review criteria, a PDF and a spreadsheet input, expected
#              answer fields), two finished jobs whose outputs wait for review (HTML, text, an image) with a rating and a
#              blind preference, and a publisher paired with the fake portal by a configured credential. Real benchmark
#              and tuning runs through the API first (as jobs; with jobs, its runs). Not with empty.
#   unpaired   the publisher has no credential: pair it on the Publishing page with any invitation of 32 characters or
#              more, which the fake portal accepts (a saved token, as a real pairing leaves).
#   noportal   no portal origin is configured: the publisher has no destination at all.
#   runtimes   a stopped model of each runtime the model editor knows, each with a full set of settings, on a node that
#              offers that runtime: fake-vllm, fake-llamacpp (a native llama.cpp on demo-pc, which then reports it) and
#              fake-basalt on demo-pc; fake-sglang, fake-nim (demo-dgx then offers NIM, with that image approved) and
#              fake-tensorfold on demo-dgx; fake-mlx on a third node demo-mac (MLX as a native process, no Docker). Their
#              checkpoint folders are small fakes the product's readers accept: config.json, sparse weight files and GGUF
#              headers without tensor data (gguf.sh). Also an embedding model (fake-embedding) and a reranker
#              (fake-reranker), vLLM on demo-pc, for Connect. Nothing starts these models. Not with empty.
#   operate    what the Operate screens (Nodes, a node, Services) are for, on two more nodes. demo-edge (two GPUs) is
#              Degraded: its disk is nearly full and GPU 1 was replaced under the model fake-speech; its agent is from
#              another build and claims an update helper (an update sent to it fails: nothing is installed); it has host
#              services from a fake hostd (hostd.pl: running, failed, protected, stopped, and discovered ones), a model
#              fake-ocr that loads for twelve hours (an open operation), and commands in its history. demo-rack is healthy,
#              with an agent from another build and no update helper. Seeing another build needs a master that knows its
#              commit (tools/ui-check/preview.sh builds it so for this state). Not with empty.
#   backups    what Backups shows after a failed run: three earlier daily backups in the backup directory (written by
#              this script from backups/fleet.json, in the product's format), then a run that fails because the directory
#              is read-only, so Last run reads Failed with its cause.
#   restoring  a restore that keeps running: the newest of those backups is restored at the master's start (the
#              Development seed, MirbadLLM:DevSeed:Restore), and its model fake-big downloads its checkpoint on demo-pc for
#              three hours (a fake download: DevFakeRuntime:DownloadTime, nothing is fetched). The master restarts once.
#              Not with restored or empty.
#   restored   the same restore, finished: fake-big's fake download takes 20 seconds. Not with restoring or empty.
#   releases   release notes (made up, release-notes.json) in which this build is listed, with a newer entry not
#              deployed yet and the older builds the demo's other agents run. Needs a master that knows its commit
#              (tools/ui-check/preview.sh builds it so). Not with unlisted.
#   unlisted   the same notes without this build: the running build is in no entry. Not with releases.
#   access     API keys and saved tokens: three active keys (the traffic below uses the Inference one) and two revoked
#              ones, made through /api/keys; four saved tokens (the Development seed, fake values), one named by a stopped
#              model fake-gated (SGLang on demo-dgx). No key or token value is printed. Not with empty.
#   updatefail two more nodes of another build that claim an update helper: demo-bad's agent update fails without the
#              agent restarting, and demo-dark's agent goes quiet once its update arrives (the script stops it). The
#              master's automatic agent updates send them, after its last start (about two minutes); the script turns the
#              setting on and off again. Needs a master that knows its commit. Not with empty.
#   imagepin   a stopped SGLang model fake-pinned on demo-dgx whose recipe image pin names another image than the one
#              demo-dgx now reports for its tag (DevFakeRuntime:Images), so it says "Image changed" and a start is
#              refused. Its "Refresh the recipe image" is refused in words: it was not installed from a recipe. Not with
#              empty.
#
# Model Almanac is never called. In every state the master's portal origin is the fake portal this script starts on the
# container's loopback (deploy/demo/portal.pl, http://127.0.0.1:9900), which answers the publisher's calls from files.
#
# Every state comes from the product's own code: the same API calls and agents as the calm fleet. Some files are written
# by hand, in the formats the product writes, because no API produces them: the record of the interrupted job of
# "attention" with its hold on the model, the fencing file of "takeover", the suite, the jobs, their scenario runs and
# one failed benchmark run of "jobs", and the records of "library" (each below, with the reason).
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT=/tmp/mirbadllm-demo
PORT=8080
# demo-pc's fake GPUs carry the fake runtime's placeholder UUIDs (DevFakeRuntimeOptions.PlaceholderUuid), in index order.
GPU0="GPU-00000000-0000-0000-0000-00000000de00"
GPU1="GPU-00000000-0000-0000-0000-00000000de01"
# id : node : GPU of a discrete node : memory budget in GiB
MODELS="fake-chat-large:demo-dgx::48 fake-coder:demo-dgx::24 fake-chat-small:demo-pc:$GPU0:12 fake-assistant:demo-pc:$GPU1:16"

STATES=" ${DEMO_STATES:-} "
STATES="${STATES//,/ }"
has() { [[ "$STATES" == *" $1 "* ]]; }
for state in $STATES; do
  case "$state" in
    attention | takeover | empty | firstrun | recovery | jobs | running | library | unpaired | noportal | runtimes | operate | \
      backups | restoring | restored | releases | unlisted | access | updatefail | imagepin) ;;
    *) echo "DEMO_STATES: '$state' is not a state. The states are attention, takeover, empty, firstrun, recovery, jobs, running, library, unpaired, noportal, runtimes, operate, backups, restoring, restored, releases, unlisted, access, updatefail and imagepin." >&2; exit 1 ;;
  esac
done
if has empty; then
  for other in attention jobs running library runtimes operate restoring restored access updatefail imagepin; do
    if has "$other"; then echo "DEMO_STATES: 'empty' and '$other' do not go together." >&2; exit 1; fi
  done
  MODELS=""
fi
# One restore runs at a time, and one set of release notes is read.
for pair in restoring:restored releases:unlisted; do
  if has "${pair%%:*}" && has "${pair##*:}"; then echo "DEMO_STATES: '${pair%%:*}' and '${pair##*:}' do not go together." >&2; exit 1; fi
done
# The nodes that join besides demo-pc. With any of them the script approves nodes itself (POST /api/nodes/{id}/approve,
# the Nodes page's call), because the join helper's own approval would also approve the node that must stay pending.
JOINERS=()
if has attention; then JOINERS+=(demo-lab demo-old demo-new); fi
if has takeover; then JOINERS+=(demo-away); fi
if has runtimes; then JOINERS+=(demo-mac); fi
if has operate; then JOINERS+=(demo-edge demo-rack); fi
if has updatefail; then JOINERS+=(demo-bad demo-dark); fi
# The publisher's portal (AlmanacPublisher): the fake one below, never Model Almanac. Its origin must be https or http on
# loopback; an empty one is no portal. library pairs it with a configured credential (MirbadLLM__Almanac__PublisherToken,
# the product's other way to hold one); a pairing on the page saves a token named "Almanac http://127.0.0.1:9900" instead.
PORTAL_PORT=9900
PORTAL="http://127.0.0.1:$PORTAL_PORT/"
CREDENTIAL=""
if has library && ! has unpaired; then CREDENTIAL=demo-publisher-credential-not-a-secret; fi
if has noportal; then PORTAL=""; fi

step() { echo "==> $*"; }

fail() {
  echo "The demo did not start: $*" >&2
  for log in "$ROOT"/logs/*.log; do echo "--- last lines of $log" >&2; tail -n 25 "$log" >&2 || true; done
  exit 1
}

# http <method> <path> [json]: the response (headers and body) on stdout; fails unless the status is 2xx.
# Plain bash on /dev/tcp, because the image has no curl. HTTP/1.0, so the master closes the connection after the answer.
# Once access made an Inference key, /v1 needs it: the key goes in that header, never into a log.
# Everything else is sent as the demo's Admin once sign_in ran.
V1_KEY=""
COOKIE=""
http() {
  local body="${3:-}" status="" auth=""
  if [[ "$2" == /v1/* ]]; then [[ -z "$V1_KEY" ]] || auth="Authorization: Bearer $V1_KEY"$'\r\n'
  elif [[ -n "$COOKIE" ]]; then auth="Cookie: $COOKIE"$'\r\n'; fi
  {
    printf '%s %s HTTP/1.0\r\nHost: 127.0.0.1\r\n%sContent-Type: application/json\r\nContent-Length: %d\r\n\r\n%s' \
      "$1" "$2" "$auth" "${#body}" "$body" >&3 || return 1
    IFS= read -r status <&3 || return 1
    cat <&3
  } 3<>"/dev/tcp/127.0.0.1/$PORT"
  [[ "$status" == "HTTP/1."?" 2"* ]]
}

# sign_in: the demo's Admin signs in on the page's own form (its antiforgery token, then POST), and the session is kept for
# http. It holds across the master's restarts (its keys and users are in the data folder).
# shortcut: a session ends after 7 days, and then the tuning runs of running stop; sign in again there if a demo must run longer.
sign_in() {
  local page form token body reply
  page="$(http GET /login)" || return 1
  form="$(sed -n 's/^[Ss]et-[Cc]ookie: \([^;]*\);.*/\1/p' <<<"$page" | head -n 1)"
  token="$(sed -n 's/.*name="__RequestVerificationToken"[^>]* value="\([^"]*\)".*/\1/p' <<<"$page" | head -n 1)"
  [[ -n "$form" && -n "$token" ]] || return 1
  body="__RequestVerificationToken=$token&username=admin&password=$DEMO_PASSWORD"
  reply="$({
    printf 'POST /login/submit HTTP/1.0\r\nHost: 127.0.0.1\r\nCookie: %s\r\nContent-Type: application/x-www-form-urlencoded\r\nContent-Length: %d\r\n\r\n%s' \
      "$form" "${#body}" "$body" >&3
    cat <&3
  } 3<>"/dev/tcp/127.0.0.1/$PORT")"
  COOKIE="$(sed -n 's/^[Ss]et-[Cc]ookie: \(.AspNetCore.Cookies=[^;]*\);.*/\1/p' <<<"$reply" | head -n 1)"
  [[ -n "$COOKIE" ]] && http GET /api/status >/dev/null
}

wait_until() { # <seconds> <what> <command...>
  local deadline=$(( $(date +%s) + $1 )) what="$2"; shift 2
  until "$@" >/dev/null 2>&1; do
    (( $(date +%s) < deadline )) || fail "timed out waiting for $what"
    sleep 0.5
  done
}

# A string field of a JSON file. System.Text.Json writes "+" as \u002B, which base64 values contain.
json_field() { sed -n "s/.*\"$1\": *\"\([^\"]*\)\".*/\1/p" "$2" | head -n 1 | sed 's/\\u002[Bb]/+/g'; }

start() { # <name> <command...>: in the background, its output in logs/<name>.log
  local name="$1"; shift
  "$@" >"$ROOT/logs/$name.log" 2>&1 &
}

# answer_updates <node>: the update helper's part of a pushed update, without installing anything. The agent claims a helper
# while its marker exists (DevFakeRuntime:UpdateHelperMarker), and this loop answers the order the agent leaves in its spool
# with a failure, as a helper reports an installer that failed (docs/multinode/agent-updates.md U7). The agent does not
# restart.
answer_updates() {
  touch "$ROOT/$1/update-helper"
  ( set +e
    spool="$ROOT/$1/state/update"
    while sleep 2; do
      [[ -f "$spool/order.sig" ]] && op="$(cat "$spool/operation" 2>/dev/null)" && [[ -n "$op" ]] || continue
      ! grep -qx "operation=$op" "$spool/result" 2>/dev/null || continue
      printf 'operation=%s\nexit=1\nlog:\n%s\n' "$op" "The demo has no update helper: nothing was installed." >"$spool/result.part" &&
        mv -f "$spool/result.part" "$spool/result"
    done ) &
}

# The agent of this architecture, from the bundle the master serves to Linux nodes (self-contained, one file).
case "$(uname -m)" in
  x86_64) rid=linux-x64 ;;
  aarch64) rid=linux-arm64 ;;
  *) echo "The demo has no agent for $(uname -m)." >&2; exit 1 ;;
esac

trap 'kill $(jobs -p) 2>/dev/null; exit 0' TERM INT
rm -rf "$ROOT"
mkdir -p "$ROOT/logs" "$ROOT/bootstrap" "$ROOT/join" "$ROOT/agent"
tar -xzf "/app/agent-bundles/$rid.tar.gz" -C "$ROOT/agent" --strip-components=1 --wildcards '*/mirbadllm-agent'
AGENT="$ROOT/agent/mirbadllm-agent"
for node in demo-dgx demo-pc ${JOINERS[0]:+demo-lab}; do
  mkdir -p "$ROOT/$node/models/fake-model" "$ROOT/$node/cache" "$ROOT/$node/state"
  printf '%s\n' '{"architectures":["LlamaForCausalLM"],"model_type":"llama"}' >"$ROOT/$node/models/fake-model/config.json"
done

# The three users of the Development seed (MirbadLLM:DevSeed:UserPassword), for show only: this password is public.
DEMO_PASSWORD=demo-password
echo "MirbadLLM demo: fake nodes, fake models and generated traffic. Keep the port on loopback."
has firstrun || echo "Sign in as admin, operator or viewer with the password $DEMO_PASSWORD."
export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development
# jobs and library: every agent's fake models answer at 4 ms a token (agent.*.json say 20), so the real benchmark and
# tuning runs below take about 100 s instead of about 5 min. Their figures mean nothing either way.
if has jobs || has library; then export MIRBADLLM_AGENT_DevFakeRuntime__TokenDelay=00:00:00.004; fi

start_master() { # [NAME=value...]: more settings for this start
  local users="$DEMO_PASSWORD"
  ! has firstrun || users=""
  ( cd /app && exec env \
      ASPNETCORE_HTTP_PORTS="$PORT" \
      MirbadLLM__DataPath="$ROOT/master" \
      MirbadLLM__Backup__Directory="$ROOT/backups" \
      MirbadLLM__Backup__HostName=demo \
      MirbadLLM__HostAgentSocket="$ROOT/no-hostd.sock" \
      MirbadLLM__Nodes__BootstrapNodeId=demo-dgx \
      MirbadLLM__Enrollment__Port=8443 \
      MirbadLLM__Enrollment__BootstrapDirectory="$ROOT/bootstrap" \
      MirbadLLM__Enrollment__BootstrapEnrollEndpoint=https://127.0.0.1:8443 \
      MirbadLLM__Enrollment__BootstrapAgentAddress=https://127.0.0.1:9443 \
      MirbadLLM__DevJoinTokens__Nodes__0=demo-pc \
      MirbadLLM__DevJoinTokens__OutputDirectory="$ROOT/join" \
      MirbadLLM__Almanac__Origin="$PORTAL" \
      MirbadLLM__Almanac__PublisherToken="$CREDENTIAL" \
      MirbadLLM__DevSeed__UserPassword="$users" \
      MirbadLLM__Mail__Host=mail.invalid \
      MirbadLLM__Mail__From=mirbadllm@demo.invalid \
      MirbadLLM__Mail__PublicUrl="${MirbadLLM__Mail__PublicUrl:-http://127.0.0.1:8080}" \
      "$@" dotnet MirbadLLM.Web.dll ) >>"$ROOT/logs/master.log" 2>&1 &
  MASTER=$!
  wait_until 90 "the master" http GET /healthz
}

join() { # <node> <agent port>: enrolls the node with the join helper's token; it then waits for approval
  local file="$ROOT/join/$1.join.json"
  wait_until 90 "the join token of $1" test -f "$file"
  MIRBADLLM_JOIN_TOKEN="$(json_field token "$file")" "$AGENT" join \
    --enroll-url "$(json_field enrollUrl "$file")" --ca-hash "$(json_field caHash "$file")" \
    --node-id "$1" --state-dir "$ROOT/$1/state" --address "https://127.0.0.1:$2" >"$ROOT/logs/join-$1.log" 2>&1 ||
    fail "$1 could not join"
}

definition() { # <id> <node> <GPU of a discrete node, or empty> <memory budget in GiB>: a model definition
  local placement="{\"nodeId\":\"$2\"}"
  [[ -z "$3" ]] || placement="{\"nodeId\":\"$2\",\"gpuUuids\":[\"$3\"]}"
  echo "{\"id\":\"$1\",\"servedName\":\"$1\",\"modelPath\":\"fake-model\",\"memoryBudgetGiB\":$4,\"maxModelLen\":8192,\"maxNumSeqs\":4,\"placement\":$placement}"
}

# Refused until the node is approved and has reported its memory and GPUs: retry.
add_model() { wait_until 120 "node $2 to accept $1" http POST /api/models "$(definition "$@")"; } # as definition

# 503 or 409 while the node is not Online yet or another start holds its start slot: retry.
start_model() { wait_until 120 "a start of $1" http POST "/api/models/$1/start"; }

model_is() { [[ "$(http GET /api/status)" == *"\"id\":\"$1\",\"state\":\"$2\""* ]]; } # <id> <state>

# The fake portal, in every state, so nothing the master's publisher does leaves the container. Its log is logs/portal.log.
mkdir -p "$ROOT/portal"
start portal perl "$HERE/portal.pl" "$PORTAL_PORT" "$ROOT/portal"

if has recovery; then
  step "Starting the master alone, in recovery mode (DEMO_STATES=recovery)"
  start_master MirbadLLM__Recovery__Mode=FleetRestore
  touch "$ROOT/ready"
  step "Up: MirbadLLM in recovery mode, with no fleet. Open the port you published, for example http://127.0.0.1:8080/"
  wait -n || true
  fail "the master exited"
fi

if has firstrun; then
  step "Starting the master alone, without users (DEMO_STATES=firstrun)"
  start_master
  touch "$ROOT/ready"
  step "Up: MirbadLLM before its first Admin, with no fleet. Open the port you published, for example http://127.0.0.1:8080/"
  wait -n || true
  fail "the master exited"
fi

# The image's commit (the bundle's BUILD-INFO; the master was built with the same SOURCE_REVISION), or "unknown".
revision="$(tar -xzf "/app/agent-bundles/$rid.tar.gz" -O --wildcards '*/BUILD-INFO' 2>/dev/null | sed -n 's/^revision=//p' | head -n 1)"

# backups, restoring, restored: three earlier daily backups of the fleet, written as a scheduled run names them
# (mirbadllm-backup-<host>-<UTC stamp>.json; the page reads the date from the name). The content is backups/fleet.json, a
# backup in the product's format with no secrets; only its createdAt differs between the copies. The newest is the one the
# restore states restore. backups then makes the directory read-only, so the run below fails with the product's cause.
restore=""
if has backups || has restoring || has restored; then
  mkdir -p "$ROOT/backups"
  for days in 3 2 1; do
    stamp="$(date -u -d "$days days ago" +%Y%m%d)-030000"
    restore="mirbadllm-backup-demo-$stamp.json"
    sed "s/\"createdAt\": \"[^\"]*\"/\"createdAt\": \"$(date -u -d "$days days ago" +%Y-%m-%d)T03:00:00+00:00\"/" "$HERE/backups/fleet.json" >"$ROOT/backups/$restore"
  done
  ! has backups || chmod a-w "$ROOT/backups"
fi

# releases and unlisted: the release notes the master reads at its start (ReleaseNotes, /app/release-notes.json, which the
# demo image lets this user write). releases lists this build; unlisted drops its line.
if has releases || has unlisted; then
  if has releases; then sed "s/\"RUNNING\"/\"$revision\"/" "$HERE/release-notes.json"; else sed '/"RUNNING"/d' "$HERE/release-notes.json"; fi \
    >/app/release-notes.json || fail "the release notes could not be written"
  [[ "$revision" != unknown && -n "$revision" ]] || ! has releases ||
    echo "    This image does not know its commit: no release is marked Running. Build it with SOURCE_REVISION, as tools/ui-check/preview.sh does for releases."
fi

step "Starting the master"
settings=()
for i in "${!JOINERS[@]}"; do settings+=("MirbadLLM__DevJoinTokens__Nodes__$(( i + 1 ))=${JOINERS[$i]}"); done
# The Development seed (MirbadLLM:DevSeed, refused outside Development) does at the master's start what only a page's button
# does: backups runs one backup (into the read-only directory, so it fails), access saves four tokens (made-up values; the
# names huggingface, ngc and github are those the models of access and runtimes name). The restore is given to the last
# start only (below), once the nodes are up.
if has backups; then settings+=(MirbadLLM__DevSeed__BackUp=true); fi
if has access; then
  settings+=(MirbadLLM__DevSeed__Tokens__huggingface=demo-hf-token-not-a-secret-q7Zp MirbadLLM__DevSeed__Tokens__ngc=demo-ngc-key-not-a-secret-W3n8
    MirbadLLM__DevSeed__Tokens__github=demo-ghcr-token-not-a-secret-L5vd MirbadLLM__DevSeed__Tokens__old-hf=demo-old-token-not-a-secret-a1Bc)
  access_token=MirbadLLM__DevSeed__RestoreToken=huggingface
fi
# Every node enrolls once on the enroll listener, all from 127.0.0.1 and within a minute when no jobs or library runs sit
# between them: demo-dgx, demo-pc and the joiners. The product allows 5 attempts per address a minute; with more nodes
# (attention and runtimes: 6) this master allows one per node, so the last join is not refused "Too many enroll attempts".
(( ${#JOINERS[@]} + 2 <= 5 )) || settings+=("MirbadLLM__Enrollment__RateLimitPermits=$(( ${#JOINERS[@]} + 2 ))")
start_master "${settings[@]}" ${JOINERS[0]:+MirbadLLM__DevJoinTokens__AutoApprove=false}
sign_in || fail "the demo's Admin could not sign in"

# runtimes: demo-dgx also offers NIM, with the image of fake-nim approved (Agent:EnableNim and Agent:ApprovedImages, a
# real node's settings), and demo-pc also reports a native llama.cpp with two versions and reads GGUF headers
# (DevFakeRuntime:ProcessRuntimes), as a Windows PC does. Their other models are unchanged: a launch without a digest
# needs no approval on these nodes (AllowTagPulls).
dgx_settings=() pc_settings=()
if has runtimes; then
  dgx_settings=(MIRBADLLM_AGENT_Agent__EnableNim=true
    MIRBADLLM_AGENT_Agent__ApprovedImages__0=nvcr.io/nim/meta/llama-3.1-8b-instruct@sha256:a6fcf7dc0f7cadde3b9ca8b412c21446ffdeb060a5757a42ea21a106adc1fb7e)
  pc_settings=(MIRBADLLM_AGENT_DevFakeRuntime__ProcessRuntimes__llamacpp__0=b7120
    MIRBADLLM_AGENT_DevFakeRuntime__ProcessRuntimes__llamacpp__1=b7050)
fi

# imagepin: demo-dgx's fake Docker Engine lists the tag of fake-pinned on another image than the model pinned.
if has imagepin; then
  dgx_settings+=(MIRBADLLM_AGENT_DevFakeRuntime__Images__0__Ref=lmsysorg/sglang:v0.5.4
    MIRBADLLM_AGENT_DevFakeRuntime__Images__0__Id=sha256:9f8e7d6c5b4a39281706f5e4d3c2b1a09f8e7d6c5b4a39281706f5e4d3c2b1a0)
fi

# restoring and restored: downloads on demo-pc are fake (DevFakeRuntime:DownloadTime): nothing is fetched, and fake-big's
# checkpoint takes three hours (restoring) or 20 seconds (restored).
if has restoring; then pc_settings+=(MIRBADLLM_AGENT_DevFakeRuntime__DownloadTime=03:00:00); fi
if has restored; then pc_settings+=(MIRBADLLM_AGENT_DevFakeRuntime__DownloadTime=00:00:20); fi

step "Starting node demo-dgx (128 GiB unified memory)"
start agent-demo-dgx env "${dgx_settings[@]}" "$AGENT" --config "$HERE/agent.demo-dgx.json"

step "Joining and starting node demo-pc (two 24 GiB GPUs)"
join demo-pc 9444
[[ -z "${JOINERS[0]:-}" ]] || http POST /api/nodes/demo-pc/approve >/dev/null
start agent-demo-pc env "${pc_settings[@]}" "$AGENT" --config "$HERE/agent.demo-pc.json"

step "Adding and starting the fake models"
for entry in $MODELS; do
  IFS=: read -r model node gpu budget <<<"$entry"
  add_model "$model" "$node" "$gpu" "$budget"
  start_model "$model"
  echo "    $model on $node"
done
served() { local list; list="$(http GET /v1/models)" && for entry in $MODELS; do [[ "$list" == *"\"${entry%%:*}\""* ]] || return 1; done; }
wait_until 90 "the fake models in /v1/models" served

if has runtimes; then
  step "Adding a stopped model of each runtime (DEMO_STATES=runtimes)"
  # demo-mac: MLX as a native process and no Docker (agent.demo-mac.json).
  mkdir -p "$ROOT/demo-mac/models" "$ROOT/demo-mac/cache" "$ROOT/demo-mac/state"
  join demo-mac 9449
  http POST /api/nodes/demo-mac/approve >/dev/null
  start agent-demo-mac "$AGENT" --config "$HERE/agent.demo-mac.json"
  # The checkpoint folders the models name, as small fakes the product's readers accept: the agent's folder inspection
  # reads config.json and the sizes of the *.safetensors files (sparse here: they take no disk), the GGUF reader the
  # header that gguf.sh writes. Only the folders the model editor reads are made; the other folders a model names (its
  # draft, adapter and extra checkpoints) are names only, as on a node that has not downloaded them yet.
  checkpoint() { # <node> <folder> <architecture> <layers> <hidden> <heads> <kv heads> <weights in bytes> [quantization JSON]
    local dir="$ROOT/$1/models/$2"
    mkdir -p "$dir"
    printf '{"architectures":["%s"],"model_type":"qwen3","hidden_size":%d,"num_hidden_layers":%d,"num_attention_heads":%d,"num_key_value_heads":%d,"head_dim":128,"max_position_embeddings":40960,"vocab_size":151936,"torch_dtype":"bfloat16"%s}\n' \
      "$3" "$5" "$4" "$6" "$7" "${9:+,$9}" >"$dir/config.json"
    (( $8 == 0 )) || truncate -s "$8" "$dir/model.safetensors"
  }
  fp8='"quantization_config":{"quant_method":"fp8","activation_scheme":"dynamic"}'
  checkpoint demo-pc demo-qwen3-4b-fp8 Qwen3ForCausalLM 36 2560 32 8 4400000000 "$fp8"
  checkpoint demo-dgx demo-qwen3-8b Qwen3ForCausalLM 36 4096 32 8 16400000000
  checkpoint demo-pc demo-qwen3-8b-basalt Qwen3ForCausalLM 36 4096 32 8 0
  truncate -s 5200000000 "$ROOT/demo-pc/models/demo-qwen3-8b-basalt/qwen3-8b.basalt"
  checkpoint demo-mac demo-qwen3-8b-mlx-4bit Qwen3ForCausalLM 36 4096 32 8 4600000000 '"quantization":{"group_size":64,"bits":4}'
  gguf="$ROOT/demo-pc/models/demo-qwen3-8b-gguf"
  mkdir -p "$gguf"
  bash "$HERE/gguf.sh" "$gguf/Qwen3-8B-Q4_K_M.gguf" "Qwen3 8B" 15 12 36 40960 4096 32 8 2000000
  bash "$HERE/gguf.sh" "$gguf/Qwen3-8B-Q8_0.gguf" "Qwen3 8B" 7 8 36 40960 4096 32 8 2000000
  bash "$HERE/gguf.sh" "$gguf/Qwen3-0.6B-Q8_0.gguf" "Qwen3 0.6B" 7 8 28 40960 1024 16 8 586000
  # The definitions (deploy/demo/runtimes/<id>.json) go through POST /api/models, the call the editor's save makes, once
  # each node has reported the runtime. None sets autoStart, so a master restart does not start them, and no traffic asks
  # for them, so "Start on request" never fires.
  for model in fake-vllm fake-llamacpp fake-basalt fake-sglang fake-nim fake-tensorfold fake-mlx; do
    wait_until 120 "the node of $model to accept it" http POST /api/models "$(cat "$HERE/runtimes/$model.json")"
    echo "    $model"
  done
  # An embedding model and a reranker (vLLM on demo-pc, stopped, start on request; deploy/demo/pooling/<id>.json), so
  # Connect shows each kind with its path (/v1/embeddings, /v1/rerank). The fake model server answers /v1/embeddings and
  # has no /v1/rerank; nothing here starts either of them.
  checkpoint demo-pc demo-qwen3-embedding-0.6b Qwen3ForCausalLM 28 1024 16 8 1200000000
  checkpoint demo-pc demo-qwen3-reranker-0.6b Qwen3ForCausalLM 28 1024 16 8 1200000000
  for pooled in fake-embedding fake-reranker; do
    wait_until 120 "the node of $pooled to accept it" http POST /api/models "$(cat "$HERE/pooling/$pooled.json")"
    echo "    $pooled"
  done
fi

if has imagepin; then
  step "Adding a model whose image changed (DEMO_STATES=imagepin)"
  # The definition goes through POST /api/models, which drops the pin of a model new on its node, then the same body
  # through PUT /api/models/<id> (the API's update; the model stays on demo-dgx), which keeps it. Nothing starts it.
  wait_until 120 "demo-dgx to accept fake-pinned" http POST /api/models "$(cat "$HERE/imagepin/fake-pinned.json")"
  http PUT /api/models/fake-pinned "$(cat "$HERE/imagepin/fake-pinned.json")" >/dev/null || fail "fake-pinned could not be pinned"
fi

if has jobs || has library; then
  step "Running benchmarks and a tuning run (DEMO_STATES=jobs or library)"
  # Real runs through the API the Benchmark and Tune pages call, one job per node at a time, the two nodes side by side.
  # jobs: two benchmarks of fake-coder (so Benchmark can compare two runs), then a Quick tuning run of it; on demo-pc the
  # runs whose results the finished jobs below carry as their technical baselines. library alone: one benchmark of
  # fake-coder and of fake-assistant and the tuning run, which it files again under fixed ids. Each benchmark adds the
  # prefix-cache sweep, as a job's baseline does. The fake model cannot call tools, so every tuning candidate is rejected
  # and there is no winner.
  runs() { { ls "$ROOT/master/$1/$2" 2>/dev/null || true; } | sort; } # <benchmarks|tuning> <model>: its saved runs, oldest first
  more_runs() { (( $(runs "$1" "$2" | wc -l) > $3 )); }
  measure() { # <benchmark|tune> <model> [json]: starts the run (retried while the node is busy) and waits for its record
    local kind=benchmarks path="/api/models/$2/benchmark?prefillSweep=true" before
    [[ "$1" == benchmark ]] || { kind=tuning; path="/api/models/$2/tune"; }
    before=$(runs "$kind" "$2" | wc -l)
    wait_until 120 "a $1 run of $2 to start" http POST "$path" "${3:-}"
    wait_until 240 "the $1 run of $2" more_runs "$kind" "$2" "$before"
  }
  dgx_runs="benchmark benchmark tune" pc_models="fake-assistant fake-assistant fake-chat-small fake-chat-small fake-chat-small"
  has jobs || { dgx_runs="benchmark tune"; pc_models="fake-assistant"; }
  ( for kind in $dgx_runs; do
      if [[ "$kind" == tune ]]; then measure tune fake-coder '{"search":"Quick"}'; else measure benchmark fake-coder; fi
    done ) & dgx=$!
  ( for model in $pc_models; do measure benchmark "$model"; done ) & pc=$!
  wait "$dgx" && wait "$pc" || fail "the benchmark and tuning runs of DEMO_STATES=$DEMO_STATES did not finish"

  # What the records of jobs and library below are written with, in the formats the product writes.
  now=$(date +%s)
  at() { date -u -d "@$1" +%Y-%m-%dT%H:%M:%S+00:00; }
  put() { # <folder> <id>, the JSON on stdin: written whole, so a page never reads half a record
    mkdir -p "$ROOT/master/$1"
    cat >"$ROOT/master/$1/.${2//-/}.tmp" && mv "$ROOT/master/$1/.${2//-/}.tmp" "$ROOT/master/$1/${2//-/}.json"
  }
  value() { # <file> <key>: a top-level value of a JSON file the product wrote (two-space indents), as written
    awk -v key="  \"$2\": " 'found && (/^  "/ || /^}/) { exit }
      index($0, key) == 1 { found = 1; $0 = substr($0, length(key) + 1) }
      found { if (out != "") print out; out = $0 }
      END { sub(/,$/, "", out); print out }' "$1"
  }
  body() { http GET "$1" | sed '1,/^\r$/d'; }
  ledger="$ROOT/master/scenario-revisions/f9548a1d407f4cae8504f1931eed4402.json" # the built-in "Reconcile two ledgers"
  wait_until 30 "the built-in scenarios" test -f "$ledger"
  for model in fake-chat-large fake-coder fake-chat-small fake-assistant; do
    wait_until 60 "the capability probe of $model" test -f "$ROOT/master/capability-probes/$model/Chat.json"
    printf -v "def_${model//-/_}" '%s' "$(body "/api/models/$model")"
    printf -v "hash_${model//-/_}" '%s' "$(json_field configurationDigest "$ROOT/master/capability-probes/$model/Chat.json")"
  done
  result() { value "$ROOT/master/benchmarks/$1/$(runs benchmarks "$1" | sed -n "$2p")" result; } # <model> <nth run>
  answer="$(printf 'this is a fake answer from the mirbadllm dev runtime %.0s' {1..12})this is a fake answer from the mirbadllm"
  trial() { # <window> <repetition> <seed> [error, JSON-escaped]: a measured trial, or a failed one
    if [[ -n "${4:-}" ]]; then
      printf '{ "window": %d, "repetition": %d, "sample": null, "error": "%s", "provenance": null, "checks": null, "qualityScore": null }' "$1" "$2" "$4"
      return
    fi
    local elapsed=$(( 5300 + $3 % 9 * 100 + $3 * 37 % 100 )) first=$(( 50 + $3 % 4 * 10 + $3 * 13 % 10 ))
    printf '{ "window": %d, "repetition": %d, "sample": { "elapsedSeconds": 0.%04d, "firstTokenSeconds": 0.%04d, "inputTokens": 8, "outputTokens": 128, "output": "%s", "finishReason": "stop", "fixtureHash": null, "cachedTokens": null, "noisy": null, "lastTokenSeconds": 0.%04d }, "error": null, "provenance": null, "checks": null, "qualityScore": "0 \\u00B7 invalid JSON" }' \
      "$1" "$2" "$elapsed" "$first" "$answer" "$(( elapsed - 3 ))"
  }
  trials() { # <seed> <window:repetition...>: measured trials, comma-separated
    local seed=$1 list="" cell; shift
    for cell in "$@"; do list+="${list:+, }$(trial "${cell%:*}" "${cell#*:}" "$seed")"; seed=$(( seed + 1 )); done
    echo "$list"
  }
  all6="4096:1 4096:2 4096:3 8192:1 8192:2 8192:3"
  execution() { # <id> <job> <model> <started> <finished> <status> <trials> [scenario revision file, window]: a scenario run of a job
    local def="def_${3//-/_}" windows="4096, 8192" repetitions=3 limit=768
    [[ -z "${8:-}" ]] || { windows="$9" repetitions=1 limit=null; } # a saved scenario of library: one trial, no built-in cap
    put scenario-executions "$1" <<EOF
{ "id": "$1", "scenario": $(cat "${8:-$ledger}"), "model": ${!def}, "startedAt": "$(at "$4")", "trials": [ $7 ], "status": "$6",
  "finishedAt": "$(at "$5")", "note": null, "provenance": null, "restorePending": false, "unloadAfterJob": false, "jobId": "$2",
  "protocol": { "windows": [ $windows ], "repetitions": $repetitions, "outputLimit": $limit, "presetProtocol": false, "version": 1, "concurrency": 1,
    "temperature": 0, "thinking": "off-requested", "clock": "client monotonic clock, from request send" } }
EOF
  }
  # A failed benchmark run of fake-coder: the product saves one when the run stops on an error, here the model leaving
  # Ready mid-run, which the fake runtime never does. Its settings and provenance are the newest real run's.
  failed_run() { # <start time>
    local real="$ROOT/master/benchmarks/fake-coder/$(runs benchmarks fake-coder | tail -n 1)" id
    id="$(date -u -d "@$1" +%Y%m%dT%H%M%SZ)"
    put benchmarks/fake-coder "$id" <<EOF
{ "id": "$id", "modelId": "fake-coder", "origin": "OnDemand", "startedAt": "$(at "$1")", "finishedAt": "$(at $(( $1 + 9 )))",
  "settings": $(value "$real" settings), "configHash": "$hash_fake_coder", "result": null,
  "error": "fake-coder stopped being Ready (state: Failed).", "cancelled": false, "preset": null, "proxy": "agent-mtls-loopback",
  "provenance": $(value "$real" provenance) }
EOF
  }
  pause() { local hash="hash_${1//-/_}"; echo "{ \"id\": \"$1\", \"name\": \"$1\", \"configHash\": \"${!hash}\", \"placementGeneration\": 0 }"; }
  fits() { # <model>: the capacity line the serving-impact check prints for it in this fleet
    case "$1" in
      fake-chat-large) echo '"fake-chat-large: Fits on demo-dgx: needs 48 GiB, 96 GiB free after the 8 GiB reserve."' ;;
      fake-coder) echo '"fake-coder: Fits on demo-dgx: needs 24 GiB, 72 GiB free after the 8 GiB reserve."' ;;
      fake-chat-small) echo '"fake-chat-small: Fits on demo-pc: needs 12 GiB per GPU (GPU 0: 23.5 GiB free after the 0 GiB reserve); host RAM needs 6 GiB (estimate), 62 GiB free after the reserve."' ;;
      fake-assistant) echo '"fake-assistant: Fits on demo-pc: needs 16 GiB per GPU (GPU 1: 23.5 GiB free after the 0 GiB reserve); host RAM needs 6 GiB (estimate), 62 GiB free after the reserve."' ;;
    esac
  }
  preview() { # <dgx models> <pc models>, each comma-separated or empty: the serving-impact check of a scenario plan
    local node models list="" m pauses capacity
    for node in demo-dgx demo-pc; do
      models="$1"; shift
      [[ -n "$models" ]] || continue
      pauses="" capacity=""
      for m in ${models//,/ }; do pauses+="${pauses:+, }$(pause "$m")"; capacity+="${capacity:+, }$(fits "$m")"; done
      [[ "$node" == demo-dgx ]] && serving='"fake-chat-large", "fake-coder"' || serving='"fake-chat-small", "fake-assistant"'
      list+="${list:+, }{ \"nodeId\": \"$node\", \"serving\": [ $serving ], \"pauses\": [ $pauses ], \"capacity\": [ $capacity ], \"blocker\": null }"
    done
    echo "$list"
  }
  outcome() { echo "{ \"modelId\": \"$1\", \"name\": \"$1\", \"state\": \"$2\", \"reason\": null, \"next\": null }"; }
fi

if has jobs; then
  step "Writing finished jobs (DEMO_STATES=jobs)"
  # Written by hand: the suite, four finished jobs of it and their scenario runs. Only the job runner page queues a job
  # (ModelJobService.QueueScenarioPlanAsync has no API), and a job that really runs here ends "Interrupted" with its
  # restoration retried 30 s later, because restoring two models of one node races their starts. So these are the
  # records such jobs leave, in the formats the product writes (ScenarioJob, ScenarioExecution, ScenarioSuite), with
  # fixed ids. Their trials carry the fake runtime's answer and times like those it measures at 4 ms a token, no
  # provenance (no publication), and the technical baselines are the results of the benchmark runs above (the same
  # measurement on the same model, which a job's baseline takes at each window).
  suite=00000000-0000-0000-0000-000000d3b100 completed=00000000-0000-0000-0000-000000d3b001
  failed=00000000-0000-0000-0000-000000d3b002 baseline=00000000-0000-0000-0000-000000d3b003
  cancelled=00000000-0000-0000-0000-000000d3b004
  plan() { # <models, comma-separated> <include baseline>: the suite's plan
    echo "{ \"revisions\": [ \"f9548a1d-407f-4cae-8504-f1931eed4402\" ], \"modelIds\": [ \"${1//,/\", \"}\" ], \"windows\": [ 4096, 8192 ],
    \"repetitions\": 3, \"presetProtocol\": false, \"useMemoryReserve\": false, \"suiteId\": \"$suite\", \"includeBaseline\": $2 }"
  }

  put scenario-suites "$suite" <<EOF
{ "id": "$suite", "name": "Ledger suite", "revisions": [ "f9548a1d-407f-4cae-8504-f1931eed4402" ], "windows": [ 4096, 8192 ],
  "repetitions": 3, "presetProtocol": false }
EOF

  # Completed, two days ago: three deployments on two nodes, 18 trials, and a technical baseline at both windows.
  t=$(( now - 2 * 86400 - 6 * 3600 ))
  execution 00000000-0000-0000-0000-000000d3c101 "$completed" fake-coder $(( t + 15 )) $(( t + 42 )) Completed "$(trials 1 $all6)"
  execution 00000000-0000-0000-0000-000000d3c102 "$completed" fake-assistant $(( t + 125 )) $(( t + 151 )) Completed "$(trials 11 $all6)"
  execution 00000000-0000-0000-0000-000000d3c103 "$completed" fake-chat-small $(( t + 212 )) $(( t + 239 )) Completed "$(trials 21 $all6)"
  base() { echo "{ \"modelId\": \"$1\", \"window\": $2, \"result\": $(result "$1" "$3"), \"error\": null, \"provenance\": null }"; }
  put scenario-jobs "$completed" <<EOF
{ "id": "$completed", "plan": $(plan fake-coder,fake-assistant,fake-chat-small true),
  "preview": [ $(preview fake-coder fake-assistant,fake-chat-small) ],
  "startedAt": "$(at "$t")", "evaluation": "Completed", "restoration": "Verified", "nodeId": "demo-pc", "note": null, "roster": null,
  "recoveryNote": null, "allowPauses": true, "activeModel": null,
  "baselines": [ $(base fake-coder 4096 1), $(base fake-coder 8192 2), $(base fake-assistant 4096 1), $(base fake-assistant 8192 2),
    $(base fake-chat-small 4096 1), $(base fake-chat-small 8192 2) ],
  "suiteName": "Ledger suite",
  "outcomes": [ $(outcome fake-coder Completed), $(outcome fake-assistant Completed), $(outcome fake-chat-small Completed) ] }
EOF

  # Failed, yesterday: fake-chat-large completed; fake-coder's second 4K trial failed with the answer the fake model
  # gives while it loads; then fake-coder's stop could not be confirmed, which ends a job (ScenarioUnloadException), so
  # demo-pc was never reached and fake-chat-small's six trials did not run. Restoration then brought both back.
  t=$(( now - 86400 - 4 * 3600 ))
  loading='The model returned HTTP 503: {\"error\":{\"message\":\"The fake model is still loading\",\"type\":\"server_error\"}}'
  execution 00000000-0000-0000-0000-000000d3c201 "$failed" fake-chat-large $(( t + 15 )) $(( t + 41 )) Completed "$(trials 31 $all6)"
  execution 00000000-0000-0000-0000-000000d3c202 "$failed" fake-coder $(( t + 70 )) $(( t + 96 )) Partial \
    "$(trials 41 4096:1), $(trial 4096 2 0 "$loading"), $(trials 43 4096:3 8192:1 8192:2 8192:3)"
  put scenario-jobs "$failed" <<EOF
{ "id": "$failed", "plan": $(plan fake-chat-large,fake-coder,fake-chat-small false),
  "preview": [ $(preview fake-chat-large,fake-coder fake-chat-small) ],
  "startedAt": "$(at "$t")", "evaluation": "Failed", "restoration": "Verified", "nodeId": "demo-dgx",
  "note": "fake-coder is still loaded after its stop, so the remaining deployments were not started.", "roster": null,
  "recoveryNote": null, "allowPauses": true, "activeModel": null, "baselines": null, "suiteName": "Ledger suite",
  "outcomes": [ $(outcome fake-chat-large Completed), $(outcome fake-coder Partial) ] }
EOF

  # Baseline only, three days ago: fake-chat-small at its saved 8K context, so nothing was paused or relaunched.
  t=$(( now - 3 * 86400 - 5 * 3600 ))
  put scenario-jobs "$baseline" <<EOF
{ "id": "$baseline", "plan": { "revisions": [], "modelIds": [ "fake-chat-small" ], "windows": [ 8192 ], "repetitions": 1,
    "presetProtocol": true, "useMemoryReserve": false, "suiteId": null, "includeBaseline": true },
  "preview": [ { "nodeId": "demo-pc", "serving": [ "fake-chat-small", "fake-assistant" ], "pauses": [],
    "capacity": [ "fake-chat-small: reuse the ready deployment." ], "blocker": null } ],
  "startedAt": "$(at "$t")", "evaluation": "Completed", "restoration": "Verified", "nodeId": "demo-pc", "note": null, "roster": null,
  "recoveryNote": null, "allowPauses": false, "activeModel": null, "baselines": [ $(base fake-chat-small 8192 3) ], "suiteName": null,
  "outcomes": [ $(outcome fake-chat-small Completed) ] }
EOF

  # Cancelled, four days ago, during fake-coder's third 4K trial. While it ran, fake-coder's saved settings changed, so
  # restoration left it to the operator ("Operator takeover") instead of relaunching the old ones; demo-pc was not reached.
  t=$(( now - 4 * 86400 - 2 * 3600 ))
  execution 00000000-0000-0000-0000-000000d3c401 "$cancelled" fake-coder $(( t + 15 )) $(( t + 33 )) Cancelled "$(trials 51 4096:1 4096:2)"
  put scenario-jobs "$cancelled" <<EOF
{ "id": "$cancelled", "plan": $(plan fake-coder,fake-chat-small false), "preview": [ $(preview fake-coder fake-chat-small) ],
  "startedAt": "$(at "$t")", "evaluation": "Cancelled", "restoration": "Operator takeover", "nodeId": "demo-dgx", "note": null,
  "roster": null, "recoveryNote": "fake-coder changed since the reservation. Its current deployment was left with the operator.",
  "allowPauses": true, "activeModel": null, "baselines": null, "suiteName": "Ledger suite", "outcomes": [] }
EOF

  # A failed benchmark run of fake-coder, yesterday.
  failed_run $(( now - 86400 - 7 * 3600 ))
fi

if has library; then
  step "Writing the library: saved runs, publications, scenarios and outputs to review (DEMO_STATES=library)"
  # Written by hand, in the formats the product writes (BenchmarkRun, TuningRun, PublicationRecord, ScenarioRevision,
  # ScenarioInputData, ScenarioExecution, ScenarioJob, ReviewBallot), with fixed ids, so the pages' notes and the UI checks
  # can name them (docs/design/2026-12-redesign/option-c/phase4/demo.md). No API makes them: a run takes its id from the
  # moment it starts, scenarios and reviews are saved from their pages, a job is queued from the job runner page, and a
  # publication is recorded only when a portal confirms it. The saved runs are the real runs above, filed again under a
  # fixed id and start time; each publication record comes with the fake portal's answer for it.
  real=("$ROOT"/master/benchmarks/*/*.json "$ROOT"/master/tuning/*/*.json)
  epoch() { date -u -d "${1:0:4}-${1:4:2}-${1:6:2}T${1:9:2}:${1:11:2}:${1:13:2}Z" +%s; } # <run id>: its start time
  refile() { # <benchmarks|tuning> <real model> <model> <fixed id>: the newest real run of a model, under a fixed id (and model)
    local from="$ROOT/master/$1/$2/$(runs "$1" "$2" | tail -n 1)" t took
    t=$(epoch "$4")
    took=$(( $(date -d "$(value "$from" finishedAt | tr -d '"')" +%s) - $(date -d "$(value "$from" startedAt | tr -d '"')" +%s) ))
    sed -e "s/^  \"id\": .*/  \"id\": \"$4\",/" -e "s/^  \"startedAt\": .*/  \"startedAt\": \"$(at "$t")\",/" \
      -e "s/^  \"finishedAt\": .*/  \"finishedAt\": \"$(at $(( t + took )))\",/" -e "s/$2/$3/g" "$from" | put "$1/$3" "$4"
  }
  # fake-coder: a completed benchmark (published), a failed one and a completed tuning run (withdrawn); fake-assistant: a
  # completed benchmark (never published); fake-retired, a model that is no longer registered: a benchmark (its status
  # cannot be read) and a tuning run.
  refile benchmarks fake-coder fake-coder 20261212T091500Z
  failed_run "$(epoch 20261211T143000Z)"
  refile tuning fake-coder fake-coder 20261210T100000Z
  refile benchmarks fake-assistant fake-assistant 20261212T100000Z
  refile benchmarks fake-assistant fake-retired 20261208T090000Z
  refile tuning fake-coder fake-retired 20261208T093000Z
  has jobs || rm -f "${real[@]}" # alone, the real runs were only the material of these; jobs keeps its own

  # The publication ledger (PublicationLedger.cs: publications/<SHA-256 of the source>.json) and what the fake portal
  # answers for each source under the same key: the receipt of a live publication, a withdrawn one, or a 503, so its
  # status reads "Not checked". A source the portal has no file for is 404: "Not published here".
  publication() { # <source, JSON-escaped> <publication id> <recorded> <portal: active, withdrawn or a status> [withdrawn]
    local key withdrawn=null
    key="$(printf '%b' "$1" | sha256sum | cut -c1-64)"
    [[ -z "${5:-}" ]] || withdrawn="\"$(at "$5")\""
    put publications "$key" <<<"{ \"source\": \"$1\", \"publicationId\": \"$2\", \"recordedAt\": \"$(at "$3")\", \"withdrawnAt\": $withdrawn }"
    case "$4" in
      active) echo "{\"id\":\"$2\",\"withdrawn\":0}" ;;
      withdrawn) echo "{\"id\":\"$2\",\"withdrawn\":1}" ;;
      *) echo "$4" ;;
    esac >"$ROOT/portal/$key"
  }
  publication 'benchmark\nfake-coder\n20261212T091500Z' 00000000-0000-0000-0000-000000d4e001 "$(epoch 20261212T101500Z)" active
  publication tuning/fake-coder/20261210T100000Z 00000000-0000-0000-0000-000000d4e002 "$(epoch 20261210T110000Z)" withdrawn \
    "$(epoch 20261211T090000Z)"
  publication 'benchmark\nfake-retired\n20261208T090000Z' 00000000-0000-0000-0000-000000d4e003 "$(epoch 20261208T100000Z)" 503
  publication scenario/00000000-0000-0000-0000-000000d4c101/4096/1 00000000-0000-0000-0000-000000d4e004 \
    "$(epoch 20261210T120000Z)" active

  # Scenarios (Scenarios.cs: scenario-revisions/<revision>.json, the inputs in scenario-inputs/<input>.json with the file
  # and the text the product reads from it, an archived scenario's marker in scenario-archive/<id>).
  esc() { sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' -e 's/\t/\\t/g' -e 's/\f/\\f/g' -e 's/\r//g' | awk 'NR > 1 { printf "\\n" } { printf "%s", $0 }'; }
  revision() { # <id> <revision> <saved at> <title> <description> <prompt> [inputs] [expected] [rubric]: JSON-escaped text, JSON values
    put scenario-revisions "$2" <<EOF
{ "id": "$1", "revision": "$2", "savedAt": "$(at "$3")", "title": "$4", "description": "$5", "prompt": "$6",
  "inputs": ${7:-null}, "expected": ${8:-null}, "rubric": ${9:-null} }
EOF
  }
  criterion() { echo "{ \"name\": \"$1\", \"low\": \"$2\", \"middle\": \"$3\", \"high\": \"$4\" }"; }
  input() { # <input id> <file of deploy/demo/library>, the text the product reads from it on stdin
    local text; text="$(esc)"
    put scenario-inputs "$1" <<<"{ \"original\": \"$(base64 -w0 "$HERE/library/$2")\", \"prepared\": { \"text\": \"$text\", \"imageUrl\": null } }"
  }
  page=00000000-0000-0000-0000-000000d4a100 bank=00000000-0000-0000-0000-000000d4a200 sales=00000000-0000-0000-0000-000000d4a300
  notes=00000000-0000-0000-0000-000000d4a400 badge=00000000-0000-0000-0000-000000d4a500
  brief="Write a one-page website for Crumb and Co., a neighbourhood bakery: a header, today's bread, opening hours and a contact line. Plain HTML and CSS in one file."
  as_files='Return JSON {\"files\":[{\"name\":\"index.html\",\"content\":\"...\"}]}.'
  rubric="[ $(criterion Layout "Sections are hard to find" "Clear on a wide screen" "Clear on a phone and a wide screen"),
    $(criterion Copy "Placeholder or wrong facts" "Right facts, flat wording" "Right facts, inviting wording"),
    $(criterion Accessibility "No headings or labels" "Headings, some low contrast" "Headings, labels and good contrast") ]"
  # The landing page: three revisions; the third adds the review criteria, and its outputs are the ones to review.
  revision "$page" 00000000-0000-0000-0000-000000d4a101 "$(epoch 20261205T090000Z)" "Landing page for a bakery" \
    "A one-page site for a neighbourhood bakery." "$brief"
  revision "$page" 00000000-0000-0000-0000-000000d4a102 "$(epoch 20261206T140000Z)" "Landing page for a bakery" \
    "A one-page site for a neighbourhood bakery, returned as a file." "$brief $as_files"
  revision "$page" 00000000-0000-0000-0000-000000d4a103 "$(epoch 20261209T103000Z)" "Landing page for a bakery" \
    "A one-page site for a neighbourhood bakery, returned as a file and judged by people." "$brief $as_files" "" "" "$rubric"
  # A PDF statement read as text (by the image's pdftotext, as the product reads it), with expected answer fields.
  pdftotext -f 1 -l 1 -layout -enc UTF-8 "$HERE/library/statement.pdf" - | input 00000000-0000-0000-0000-000000d4a210 statement.pdf
  revision "$bank" 00000000-0000-0000-0000-000000d4a201 "$(epoch 20261207T110000Z)" "Read a bank statement" \
    "Find the closing balance in a PDF statement." \
    'Read the attached statement. Return only JSON {\"closing_balance\": number, \"currency\": text}.' \
    '[ { "id": "00000000-0000-0000-0000-000000d4a210", "name": "statement.pdf", "mode": "pdf-text", "selection": "1" } ]' \
    '"{\"closing_balance\":4210.55,\"currency\":\"SAR\"}"'
  # A spreadsheet range (the cells as the product lists them: address, tab, value).
  input 00000000-0000-0000-0000-000000d4a310 sales.xlsx <"$HERE/library/sales.txt"
  revision "$sales" 00000000-0000-0000-0000-000000d4a301 "$(epoch 20261208T130000Z)" "Total quarterly sales" \
    "Add up a sales sheet by region." \
    "Using the attached sheet, give each region's total for Q1 to Q3 and the grand total, as CSV with the header region,total." \
    '[ { "id": "00000000-0000-0000-0000-000000d4a310", "name": "sales.xlsx", "mode": "worksheet", "selection": "Sales!A1:D4" } ]'
  # Archived.
  revision "$notes" 00000000-0000-0000-0000-000000d4a401 "$(epoch 20261201T090000Z)" "Summarise a meeting" \
    "Five bullet points from a page of meeting notes." \
    "Summarise these notes in five bullet points: the team agreed to move the release to Thursday, Sara owns the changelog, the demo needs a new data set, support asked for a status page, and the next review is in two weeks."
  mkdir -p "$ROOT/master/scenario-archive" && : >"$ROOT/master/scenario-archive/${notes//-/}"
  # The badge: an image answer, judged by people.
  revision "$badge" 00000000-0000-0000-0000-000000d4a501 "$(epoch 20261209T140000Z)" "Badge for the team page" \
    "A small square badge, judged by people." \
    'Draw a 96 by 96 pixel PNG badge for the platform team: a disc in the team colour with a bar across it. Return JSON {\"files\":[{\"name\":\"badge.png\",\"base64\":\"...\"}]}.' \
    "" "" "[ $(criterion "Fits the brief" "Not a badge" "A badge, off brief" "The badge the brief asks for"),
    $(criterion Legibility "Unreadable at 96 px" "Readable up close" "Clear at 96 px") ]"

  # Two finished jobs whose outputs wait for review (ScenarioReviews.razor lists the trials with an output of a finished
  # run whose scenario has review criteria, grouped by revision, window and repetition): the landing page on fake-coder
  # (HTML, so the interactive preview opens) and fake-assistant (plain text), a group of two models, so a blind comparison
  # can start; the badge on fake-assistant alone (a PNG in base64). The trials carry the real runs' provenance.
  prov_coder="$(value "$ROOT/master/benchmarks/fake-coder/20261212T091500Z.json" provenance)"
  prov_assistant="$(value "$ROOT/master/benchmarks/fake-assistant/20261212T100000Z.json" provenance)"
  reply() { # <output, JSON-escaped> <provenance> <seconds> <output tokens>: one finished trial at 4K
    printf '{ "window": 4096, "repetition": 1, "sample": { "elapsedSeconds": %s, "firstTokenSeconds": 0.061, "inputTokens": 96, "outputTokens": %d, "output": "%s", "finishReason": "stop", "fixtureHash": null, "cachedTokens": null, "noisy": null, "lastTokenSeconds": %s }, "error": null, "provenance": %s, "checks": null, "qualityScore": null }' \
      "$3" "$4" "$1" "$3" "$2"
  }
  html="$(esc <<'EOF'
{"files":[{"name":"index.html","content":"<!doctype html><html lang='en'><head><meta charset='utf-8'><title>Crumb and Co.</title><style>body{font-family:Georgia,serif;margin:0;color:#2b2118;background:#fbf6ee}header{background:#7a4b2a;color:#fff;padding:24px}main{padding:8px 24px 24px;max-width:640px}li{margin:4px 0}</style></head><body><header><h1>Crumb and Co.</h1><p>Neighbourhood bakery since 2009</p></header><main><h2>Today's bread</h2><ul><li>Sourdough loaf</li><li>Seeded rye</li><li>Cardamom buns</li></ul><h2>Opening hours</h2><p>Every day from 7:00 to 15:00, closed on Fridays.</p><h2>Contact</h2><p>12 Olive Street, hello@crumb.example</p></main></body></html>"}]}
EOF
)"
  text="$(esc <<'EOF'
Crumb and Co. - neighbourhood bakery since 2009

Today's bread: sourdough loaf, seeded rye and cardamom buns.
Opening hours: every day from 7:00 to 15:00, closed on Fridays.
Contact: 12 Olive Street, hello@crumb.example

Put these sections in a header and three blocks of your page.
EOF
)"
  png="$(esc <<<"{\"files\":[{\"name\":\"badge.png\",\"base64\":\"$(base64 -w0 "$HERE/library/badge.png")\"}]}")"
  reviews=00000000-0000-0000-0000-000000d4b001 drawing=00000000-0000-0000-0000-000000d4b002
  coder_page=00000000-0000-0000-0000-000000d4c101 assistant_page=00000000-0000-0000-0000-000000d4c102
  t=$(epoch 20261209T110000Z)
  execution "$coder_page" "$reviews" fake-coder $(( t + 15 )) $(( t + 31 )) Completed "$(reply "$html" "$prov_coder" 1.912 402)" \
    "$ROOT/master/scenario-revisions/00000000000000000000000000d4a103.json" 4096
  execution "$assistant_page" "$reviews" fake-assistant $(( t + 140 )) $(( t + 152 )) Completed "$(reply "$text" "$prov_assistant" 0.734 96)" \
    "$ROOT/master/scenario-revisions/00000000000000000000000000d4a103.json" 4096
  job() { # <id> <revision> <dgx models> <pc models> <started>: a finished one-window job of a saved scenario, at 4K
    local models="${3:+$3,}$4"
    put scenario-jobs "$1" <<EOF
{ "id": "$1", "plan": { "revisions": [ "$2" ], "modelIds": [ "${models//,/\", \"}" ], "windows": [ 4096 ], "repetitions": 1,
    "presetProtocol": false, "useMemoryReserve": false, "suiteId": null, "includeBaseline": false },
  "preview": [ $(preview "$3" "$4") ], "startedAt": "$(at "$5")", "evaluation": "Completed", "restoration": "Verified",
  "nodeId": "demo-pc", "note": null, "roster": null, "recoveryNote": null, "allowPauses": true, "activeModel": null,
  "baselines": null, "suiteName": null, "outcomes": [ $(for m in ${models//,/ }; do outcome "$m" Completed; done | paste -sd, -) ] }
EOF
  }
  job "$reviews" 00000000-0000-0000-0000-000000d4a103 fake-coder fake-assistant "$t"
  t=$(epoch 20261209T150000Z)
  execution 00000000-0000-0000-0000-000000d4c201 "$drawing" fake-assistant $(( t + 15 )) $(( t + 22 )) Completed \
    "$(reply "$png" "$prov_assistant" 0.388 160)" "$ROOT/master/scenario-revisions/00000000000000000000000000d4a501.json" 4096
  job "$drawing" 00000000-0000-0000-0000-000000d4a501 "" fake-assistant "$t"
  # A saved rating and a blind preference of the landing page (ScenarioReviews.cs: scenario-reviews/<revision>/<window>/
  # <repetition>/<ballot>.json): Mona rated fake-coder's page; Omar preferred it to fake-assistant's without knowing which.
  put scenario-reviews/00000000000000000000000000d4a103/4096/1 00000000-0000-0000-0000-000000d4d001 <<EOF
{ "id": "00000000-0000-0000-0000-000000d4d001", "at": "$(at "$(epoch 20261210T080000Z)")", "run": "$coder_page", "opponent": null,
  "reviewer": "Mona", "scores": [ 4, 5, 3 ], "comment": "Clear and warm. The bread list needs prices.", "shareComment": true,
  "winner": null, "cannotJudge": false }
EOF
  put scenario-reviews/00000000000000000000000000d4a103/4096/1 00000000-0000-0000-0000-000000d4d002 <<EOF
{ "id": "00000000-0000-0000-0000-000000d4d002", "at": "$(at "$(epoch 20261210T081000Z)")", "run": "$coder_page",
  "opponent": "$assistant_page", "reviewer": "Omar", "scores": [], "comment": "", "shareComment": false, "winner": "$coder_page",
  "cannotJudge": false }
EOF
fi

if has attention; then
  step "Adding what needs the operator (DEMO_STATES=attention)"
  # Starting: demo-lab's models take an hour to load (agent.demo-lab.json).
  join demo-lab 9445
  http POST /api/nodes/demo-lab/approve >/dev/null
  start agent-demo-lab "$AGENT" --config "$HERE/agent.demo-lab.json"
  add_model fake-reasoner demo-lab "" 32
  start_model fake-reasoner
  wait_until 30 "fake-reasoner to be Starting" model_is fake-reasoner Starting
  # Failed: demo-dgx gives its third model port 18102, which fake-reasoner holds (demo-lab's port range is that one port),
  # so the start fails as a container's does when its published port is taken. It keeps failing until fake-reasoner stops.
  add_model fake-vision demo-dgx "" 16
  http POST /api/models/fake-vision/start >/dev/null 2>&1 || true
  wait_until 60 "fake-vision to be Failed" model_is fake-vision Failed
  # Stopped: added, never started.
  add_model fake-embed demo-dgx "" 8
  # Pending approval: enrolled, and nobody approves it. Its agent does not run.
  join demo-new 9446
  # Offline: approved and given a model, and its agent never runs.
  join demo-old 9447
  http POST /api/nodes/demo-old/approve >/dev/null
  add_model fake-archive demo-old "" 16
  # A job that needs recovery. Written by hand, because no API queues a benchmark job: the two files a master leaves
  # when it stops while a job runs fake-archive on demo-old, the job's record and its hold on the model. The restart
  # below finds them as a real master would: it marks the job "Recovery required", pauses demo-old for the serving
  # restoration and waits for the node, which never comes back.
  job=00000000-0000-0000-0000-000000d3a001
  now="$(date -u +%Y-%m-%dT%H:%M:%S+00:00)"
  mkdir -p "$ROOT/master/scenario-jobs"
  cat >"$ROOT/master/scenario-jobs/${job//-/}.json" <<EOF
{
  "id": "$job",
  "plan": { "revisions": [ "f9548a1d-407f-4cae-8504-f1931eed4402" ], "modelIds": [ "fake-archive" ], "windows": [ 4096 ],
    "repetitions": 1, "presetProtocol": true },
  "preview": [ { "nodeId": "demo-old", "serving": [], "pauses": [], "capacity": [], "blocker": null } ],
  "startedAt": "$now",
  "evaluation": "Running",
  "restoration": "Pending",
  "nodeId": "demo-old",
  "roster": { "serving": [], "controlled": [ $(definition fake-archive demo-old "" 16) ], "touched": [ "fake-archive" ] },
  "activeModel": "fake-archive"
}
EOF
  cat >"$ROOT/master/ownership.json" <<EOF
{ "schemaVersion": 1, "records": [ { "id": "scenario-${job//-/}-fake-archive", "kind": "job", "modelId": "fake-archive",
  "nodeUids": [], "placementGeneration": 0, "stage": "benchmark", "outstandingOperationIds": [], "startedAt": "$now",
  "updatedAt": "$now", "actor": "system:job", "description": "a benchmark scenario plan", "referenceId": "${job//-/}" } ] }
EOF
fi

if has takeover; then
  step "Adding a node that follows another master (DEMO_STATES=takeover)"
  # Written by hand: the file an agent keeps of the master it obeys (fencing.json in its state folder), naming another
  # master at a higher epoch, as it would after a second master took the node over. This master's commands are refused
  # until an Admin takes over.
  join demo-away 9448
  http POST /api/nodes/demo-away/approve >/dev/null
  printf '{"schemaVersion":1,"masterInstanceId":"%s","epoch":7,"bootId":"%s","acceptedAt":"%s"}\n' \
    0000000000000000000000000000d3a0 0000000000000000000000000000b007 "$(date -u +%Y-%m-%dT%H:%M:%SZ)" >"$ROOT/demo-away/state/fencing.json"
  # demo-lab's file under another id, port and state folder: the node runs no model, so it needs no more of its own.
  MIRBADLLM_AGENT_Agent__NodeId=demo-away MIRBADLLM_AGENT_Agent__Port=9448 MIRBADLLM_AGENT_Agent__StateDirectory="$ROOT/demo-away/state" \
    start agent-demo-away "$AGENT" --config "$HERE/agent.demo-lab.json"
fi

if has operate; then
  step "Adding what the Operate screens are for (DEMO_STATES=operate)"
  # demo-edge's GPUs: GPU 1 is replaced below. demo-edge and demo-rack report another build than this master's
  # (Agent:AgentVersion in their agent.*.json).
  EDGE0="GPU-00000000-0000-0000-0000-0000000ed000" EDGE1="GPU-00000000-0000-0000-0000-0000000ed001"
  EDGE2="GPU-00000000-0000-0000-0000-0000000ed002"
  for node in demo-edge demo-rack; do mkdir -p "$ROOT/$node/models" "$ROOT/$node/cache" "$ROOT/$node/state"; done
  # demo-edge's host services: a fake hostd on the socket its agent reads (hostd.pl), up before the agent, which would
  # otherwise report hostd missing.
  start hostd-demo-edge perl "$HERE/hostd.pl" "$ROOT/demo-edge/hostd.sock"
  wait_until 10 "the fake hostd of demo-edge" test -S "$ROOT/demo-edge/hostd.sock"
  # demo-edge's update helper answers an update with a failure (answer_updates).
  answer_updates demo-edge
  join demo-edge 9450
  http POST /api/nodes/demo-edge/approve >/dev/null
  # Commands in demo-edge's history (the node page's Operations tab): an agent update the master refuses, because the agent
  # does not run yet, then its host RAM reserve set, drained and back.
  ! http POST /api/nodes/demo-edge/agent-update '{}' >/dev/null || fail "the master sent an agent update to a node that is not up"
  start agent-demo-edge "$AGENT" --config "$HERE/agent.demo-edge.json"
  edge=$!
  join demo-rack 9451
  http POST /api/nodes/demo-rack/approve >/dev/null
  start agent-demo-rack "$AGENT" --config "$HERE/agent.demo-rack.json"
  http PATCH /api/nodes/demo-edge '{"memoryReserveGiB":4}' >/dev/null
  http POST /api/nodes/demo-edge/drain >/dev/null
  http POST /api/nodes/demo-edge/undrain >/dev/null
  # GPU missing: fake-speech is placed on GPU 1, then the agent comes back with that card replaced (another UUID), as
  # after a swap. fake-ocr is placed on GPU 0 and loads for twelve hours (StartDelay), so its launch stays open.
  add_model fake-speech demo-edge "$EDGE1" 6
  add_model fake-ocr demo-edge "$EDGE0" 8
  kill "$edge"
  wait "$edge" 2>/dev/null || true
  start agent-demo-edge env "MIRBADLLM_AGENT_DevFakeRuntime__GpuUuids__1=$EDGE2" "$AGENT" --config "$HERE/agent.demo-edge.json"
  swapped() { [[ "$(http GET /api/nodes/demo-edge)" == *"$EDGE2"* ]]; }
  wait_until 90 "demo-edge to come back with GPU 1 replaced" swapped
  start_model fake-ocr
  wait_until 30 "fake-ocr to be Starting" model_is fake-ocr Starting
fi

if has updatefail; then
  step "Adding two nodes whose agent update will not finish (DEMO_STATES=updatefail)"
  # Both claim an update helper (their marker files) and run another build (agent.demo-bad.json, agent.demo-dark.json), so
  # the master can update them from here. demo-bad's helper answers with a failure (answer_updates); demo-dark has no answer:
  # its agent is stopped once the update arrives (below, after the master's last start, which would otherwise close both).
  for node in demo-bad demo-dark; do mkdir -p "$ROOT/$node/models" "$ROOT/$node/cache" "$ROOT/$node/state"; done
  answer_updates demo-bad
  touch "$ROOT/demo-dark/update-helper"
  join demo-bad 9452
  http POST /api/nodes/demo-bad/approve >/dev/null
  start agent-demo-bad "$AGENT" --config "$HERE/agent.demo-bad.json"
  join demo-dark 9453
  http POST /api/nodes/demo-dark/approve >/dev/null
  start agent-demo-dark "$AGENT" --config "$HERE/agent.demo-dark.json"
  dark=$!
fi

if has access; then
  step "Adding API keys and a model that names a saved token (DEMO_STATES=access)"
  # Through the API Keys page's calls. The response carries the new key once; only the Inference key is kept, in a variable,
  # for the traffic below (from now on /v1 needs a key). Nothing here prints a key.
  new_key() { # <name> <scope>: the new key's id; its value is left in $created
    local reply
    reply="$(http POST /api/keys "{\"name\":\"$1\",\"scope\":\"$2\"}")" || fail "the API key '$1' could not be made"
    created="$(sed -n 's/.*"fullKey":"\([^"]*\)".*/\1/p' <<<"$reply")"
    sed -n 's/.*"record":{"id":"\([^"]*\)".*/\1/p' <<<"$reply"
  }
  new_key "Open WebUI" Inference >/dev/null
  V1_KEY="$created"
  new_key Grafana Metrics >/dev/null
  new_key "Claude Code" McpOperator >/dev/null
  http POST "/api/keys/$(new_key "Old laptop" Inference)/revoke" >/dev/null
  http POST "/api/keys/$(new_key "CI script" McpRead)/revoke" >/dev/null
  created=""
  # A stopped SGLang model on demo-dgx whose HF_TOKEN is the saved token "huggingface" (the Tokens page's "used by").
  wait_until 120 "demo-dgx to accept fake-gated" http POST /api/models "$(cat "$HERE/fake-gated.json")"
fi

version="$(http GET /api/releases | sed -n 's/.*"controller":"\([^"]*\)".*/\1/p' | head -n 1)"
# operate and updatefail: a master that does not know its commit (an image built without SOURCE_REVISION) compares no builds.
[[ "${version:-}" == *+[0-9a-f]* ]] || ! { has operate || has updatefail; } ||
  echo "    This image does not know its commit (${version:-no version}): no agent shows as from another build. Build it with SOURCE_REVISION, as tools/ui-check/preview.sh does for operate and updatefail."

# The restore states restart the master too: the seed starts a restore when the master starts, and the nodes are up now.
has restoring || has restored || restore=""
if has attention || has restoring || has restored; then
  step "Restarting the master${restore:+ (it restores $restore)}"
  kill "$MASTER"
  wait "$MASTER" 2>/dev/null || true
  # With access, the restore picks the saved token huggingface, so Tokens lists the running restore under it.
  start_master "${settings[@]}" ${JOINERS[0]:+MirbadLLM__DevJoinTokens__AutoApprove=false} \
    ${restore:+MirbadLLM__DevSeed__Restore=$restore} ${restore:+${access_token:-}}
  wait_until 90 "the fake models in /v1/models" served
  ! has attention || wait_until 60 "the master to mark the job" grep -q '"Recovery required"' "$ROOT/master/scenario-jobs/${job//-/}.json"
fi

# restoring and restored: wait for the restore the seed started (GET /api/backup/status).
restore_is() { [[ "$(http GET /api/backup/status)" == *"$1"* ]]; }
if [[ -n "$restore" ]]; then
  if has restoring; then wait_until 240 "the restore to download fake-big" restore_is '"state":"Downloading"'; fi
  if has restored; then wait_until 240 "the restore to finish" restore_is '"finishedAt":"'; fi
fi

# Generated traffic: two callers per model, each asking for a streamed reply of random length, then pausing.
traffic() {
  while :; do
    http POST /v1/chat/completions \
      "{\"model\":\"$1\",\"messages\":[{\"role\":\"user\",\"content\":\"A demo request\"}],\"max_tokens\":$(( RANDOM % 200 + 40 )),\"stream\":true}" \
      >/dev/null 2>&1 || true
    sleep $(( RANDOM % 4 + 1 ))
  done
}
for entry in $MODELS; do traffic "${entry%%:*}" & traffic "${entry%%:*}" & done

if has running; then
  step "Keeping a tuning run of fake-coder going (DEMO_STATES=running)"
  # The Tune page's call. A Full search tries seven candidates, restarting fake-coder for each, so a run lasts about
  # 6 min (3 with jobs); when one ends, the next starts, and demo-dgx stays paused for tuning.
  ( while :; do http POST /api/models/fake-coder/tune '{"search":"Full"}' >/dev/null 2>&1 || true; sleep 5; done ) &
  tuning() { [[ "$(http GET /api/tuning)" == *'"current":{'* ]]; }
  wait_until 120 "the tuning run to start" tuning
fi

if has updatefail; then
  step "Sending demo-bad and demo-dark an agent update (DEMO_STATES=updatefail)"
  # The Nodes page's Auto-update switch: every minute the master updates the first node of another build that
  # can be updated, one at a time, demo-bad first (node ids in order). demo-bad's helper fails the update; demo-dark's agent
  # is stopped once the update is in its spool, so it never reports. Then the switch goes off again, before the master
  # reaches demo-edge (operate). Neither update ends on the master today: its record waits for the agent.
  http PUT /api/agent-updates/settings '{"automatic":true}' >/dev/null || fail "automatic agent updates could not be turned on"
  wait_until 180 "demo-bad's update to fail" grep -q '^exit=1$' "$ROOT/demo-bad/state/update/result"
  wait_until 180 "demo-dark's update to arrive" test -f "$ROOT/demo-dark/state/update/order.sig"
  kill "$dark"
  wait "$dark" 2>/dev/null || true
  http PUT /api/agent-updates/settings '{"automatic":false}' >/dev/null || fail "automatic agent updates could not be turned off"
fi

touch "$ROOT/ready"
step "Up: MirbadLLM ${version:-} with a fake fleet${DEMO_STATES:+ (states: $DEMO_STATES)}. Open the port you published, for example http://127.0.0.1:8080/"

# The container lives as long as the master and the agents left running do.
wait -n || true
fail "a demo process exited"
