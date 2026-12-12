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
# it) with no admin password and no API key, so anyone who reaches the published port has full control of it. Publish
# the port on loopback, as above, and publish only 8080: the agents listen on the container's loopback, and the enroll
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
#   password   the admin password is "demo": Sign in, Sign out, the password change. The fleet is seeded first, then
#              the master restarts with MirbadLLM__AdminPassword.
#   recovery   the master alone, in recovery mode (MirbadLLM__Recovery__Mode=FleetRestore): the recovery banner. No fleet.
#
# Every state comes from the product's own code: the same API calls and agents as the calm fleet. Three files are
# written by hand, in the formats the product writes, because no API produces them: the record of the interrupted job
# of "attention" with its hold on the model, and the fencing file of "takeover" (each below, with the reason).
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
    attention | takeover | empty | password | recovery) ;;
    *) echo "DEMO_STATES: '$state' is not a state. The states are attention, takeover, empty, password and recovery." >&2; exit 1 ;;
  esac
done
if has empty; then
  if has attention; then echo "DEMO_STATES: 'empty' and 'attention' do not go together." >&2; exit 1; fi
  MODELS=""
fi
# The nodes that join besides demo-pc. With any of them the script approves nodes itself (POST /api/nodes/{id}/approve,
# the Nodes page's call), because the join helper's own approval would also approve the node that must stay pending.
JOINERS=()
if has attention; then JOINERS+=(demo-lab demo-old demo-new); fi
if has takeover; then JOINERS+=(demo-away); fi
password=""
if has password; then password=yes; fi

step() { echo "==> $*"; }

fail() {
  echo "The demo did not start: $*" >&2
  for log in "$ROOT"/logs/*.log; do echo "--- last lines of $log" >&2; tail -n 25 "$log" >&2 || true; done
  exit 1
}

# http <method> <path> [json]: the response (headers and body) on stdout; fails unless the status is 2xx.
# Plain bash on /dev/tcp, because the image has no curl. HTTP/1.0, so the master closes the connection after the answer.
http() {
  local body="${3:-}" status=""
  {
    printf '%s %s HTTP/1.0\r\nHost: 127.0.0.1\r\nContent-Type: application/json\r\nContent-Length: %d\r\n\r\n%s' \
      "$1" "$2" "${#body}" "$body" >&3 || return 1
    IFS= read -r status <&3 || return 1
    cat <&3
  } 3<>"/dev/tcp/127.0.0.1/$PORT"
  [[ "$status" == "HTTP/1."?" 2"* ]]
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

echo "MirbadLLM demo: fake nodes, fake models and generated traffic. No login: keep the port on loopback."
export ASPNETCORE_ENVIRONMENT=Development DOTNET_ENVIRONMENT=Development

start_master() { # [NAME=value...]: more settings for this start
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
node_is() { [[ "$(http GET "/api/nodes/$1")" == *"\"state\":\"$2\",\"draining\""* ]]; } # <id> <state>

if has recovery; then
  step "Starting the master alone, in recovery mode (DEMO_STATES=recovery)"
  start_master MirbadLLM__Recovery__Mode=FleetRestore
  touch "$ROOT/ready"
  step "Up: MirbadLLM in recovery mode, with no fleet. Open the port you published, for example http://127.0.0.1:8080/"
  wait -n || true
  fail "the master exited"
fi

step "Starting the master"
settings=()
for i in "${!JOINERS[@]}"; do settings+=("MirbadLLM__DevJoinTokens__Nodes__$(( i + 1 ))=${JOINERS[$i]}"); done
start_master "${settings[@]}" ${JOINERS[0]:+MirbadLLM__DevJoinTokens__AutoApprove=false}

step "Starting node demo-dgx (128 GiB unified memory)"
start agent-demo-dgx "$AGENT" --config "$HERE/agent.demo-dgx.json"

step "Joining and starting node demo-pc (two 24 GiB GPUs)"
join demo-pc 9444
[[ -z "${JOINERS[0]:-}" ]] || http POST /api/nodes/demo-pc/approve >/dev/null
start agent-demo-pc "$AGENT" --config "$HERE/agent.demo-pc.json"

step "Adding and starting the fake models"
for entry in $MODELS; do
  IFS=: read -r model node gpu budget <<<"$entry"
  add_model "$model" "$node" "$gpu" "$budget"
  start_model "$model"
  echo "    $model on $node"
done
served() { local list; list="$(http GET /v1/models)" && for entry in $MODELS; do [[ "$list" == *"\"${entry%%:*}\""* ]] || return 1; done; }
wait_until 90 "the fake models in /v1/models" served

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
  # until an operator takes over; that needs a signed-in session, so add "password" to do it.
  join demo-away 9448
  http POST /api/nodes/demo-away/approve >/dev/null
  printf '{"schemaVersion":1,"masterInstanceId":"%s","epoch":7,"bootId":"%s","acceptedAt":"%s"}\n' \
    0000000000000000000000000000d3a0 0000000000000000000000000000b007 "$(date -u +%Y-%m-%dT%H:%M:%SZ)" >"$ROOT/demo-away/state/fencing.json"
  # demo-lab's file under another id, port and state folder: the node runs no model, so it needs no more of its own.
  MIRBADLLM_AGENT_Agent__NodeId=demo-away MIRBADLLM_AGENT_Agent__Port=9448 MIRBADLLM_AGENT_Agent__StateDirectory="$ROOT/demo-away/state" \
    start agent-demo-away "$AGENT" --config "$HERE/agent.demo-lab.json"
fi

version="$(http GET /api/releases | sed -n 's/.*"controller":"\([^"]*\)".*/\1/p' | head -n 1)"

if has attention || has password; then
  step "Restarting the master${password:+ with the admin password \"demo\"}"
  kill "$MASTER"
  wait "$MASTER" 2>/dev/null || true
  start_master "${settings[@]}" ${JOINERS[0]:+MirbadLLM__DevJoinTokens__AutoApprove=false} ${password:+MirbadLLM__AdminPassword=demo}
  wait_until 90 "the fake models in /v1/models" served
  ! has attention || wait_until 60 "the master to mark the job" grep -q '"Recovery required"' "$ROOT/master/scenario-jobs/${job//-/}.json"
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

touch "$ROOT/ready"
step "Up: MirbadLLM ${version:-} with a fake fleet${DEMO_STATES:+ (states: $DEMO_STATES)}. Open the port you published, for example http://127.0.0.1:8080/"

# The container lives as long as the master and the agents left running do.
wait -n || true
fail "a demo process exited"
