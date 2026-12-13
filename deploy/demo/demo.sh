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
#   jobs       finished evaluation work: saved benchmark runs and a tuning run of fake-coder, run for real through the API
#              (about 100 s more at start, so the fake models answer at 4 ms a token instead of 20 in this state), and four
#              finished benchmark jobs of a saved suite: Completed with a technical baseline, Failed, baseline only, and
#              Cancelled. Not with empty. tools/ui-check/README.md lists the job ids.
#   running    a tuning run of fake-coder that keeps running: when one ends, the next starts. Not with empty.
#
# Every state comes from the product's own code: the same API calls and agents as the calm fleet. Some files are written
# by hand, in the formats the product writes, because no API produces them: the record of the interrupted job of
# "attention" with its hold on the model, the fencing file of "takeover", and the suite, the jobs, their scenario runs and
# one failed benchmark run of "jobs" (each below, with the reason).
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
    attention | takeover | empty | password | recovery | jobs | running) ;;
    *) echo "DEMO_STATES: '$state' is not a state. The states are attention, takeover, empty, password, recovery, jobs and running." >&2; exit 1 ;;
  esac
done
if has empty; then
  for other in attention jobs running; do
    if has "$other"; then echo "DEMO_STATES: 'empty' and '$other' do not go together." >&2; exit 1; fi
  done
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
# jobs: every agent's fake models answer at 4 ms a token (agent.*.json say 20), so the real benchmark and tuning runs
# below take about 100 s instead of about 5 min. Their figures mean nothing either way.
if has jobs; then export MIRBADLLM_AGENT_DevFakeRuntime__TokenDelay=00:00:00.004; fi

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

if has jobs; then
  step "Running benchmarks and a tuning run, and writing finished jobs (DEMO_STATES=jobs)"
  # Real runs through the API the Benchmark and Tune pages call, one job per node at a time, the two nodes side by side.
  # Two benchmarks of fake-coder (so Benchmark can compare two runs), then a Quick tuning run of it; on demo-pc the runs
  # whose results the finished jobs below carry as their technical baselines. Each benchmark adds the prefix-cache sweep,
  # as a job's baseline does. The fake model cannot call tools, so every tuning candidate is rejected and there is no winner.
  runs() { { ls "$ROOT/master/$1/$2" 2>/dev/null || true; } | sort; } # <benchmarks|tuning> <model>: its saved runs, oldest first
  more_runs() { (( $(runs "$1" "$2" | wc -l) > $3 )); }
  measure() { # <benchmark|tune> <model> [json]: starts the run (retried while the node is busy) and waits for its record
    local kind=benchmarks path="/api/models/$2/benchmark?prefillSweep=true" before
    [[ "$1" == benchmark ]] || { kind=tuning; path="/api/models/$2/tune"; }
    before=$(runs "$kind" "$2" | wc -l)
    wait_until 120 "a $1 run of $2 to start" http POST "$path" "${3:-}"
    wait_until 240 "the $1 run of $2" more_runs "$kind" "$2" "$before"
  }
  ( measure benchmark fake-coder && measure benchmark fake-coder && measure tune fake-coder '{"search":"Quick"}' ) & dgx=$!
  ( for model in fake-assistant fake-assistant fake-chat-small fake-chat-small fake-chat-small; do measure benchmark "$model"; done ) & pc=$!
  wait "$dgx" && wait "$pc" || fail "the benchmark and tuning runs of DEMO_STATES=jobs did not finish"

  # Written by hand: the suite, four finished jobs of it and their scenario runs. Only the job runner page queues a job
  # (ModelJobService.QueueScenarioPlanAsync has no API), and a job that really runs here ends "Interrupted" with its
  # restoration retried 30 s later, because restoring two models of one node races their starts. So these are the
  # records such jobs leave, in the formats the product writes (ScenarioJob, ScenarioExecution, ScenarioSuite), with
  # fixed ids. Their trials carry the fake runtime's answer and times like those it measures at 4 ms a token, no
  # provenance (no publication), and the technical baselines are the results of the benchmark runs above (the same
  # measurement on the same model, which a job's baseline takes at each window).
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
  suite=00000000-0000-0000-0000-000000d3b100 completed=00000000-0000-0000-0000-000000d3b001
  failed=00000000-0000-0000-0000-000000d3b002 baseline=00000000-0000-0000-0000-000000d3b003
  cancelled=00000000-0000-0000-0000-000000d3b004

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
  execution() { # <id> <job> <model> <started> <finished> <status> <trials>: one scenario run of a job
    local def="def_${3//-/_}"
    put scenario-executions "$1" <<EOF
{ "id": "$1", "scenario": $(cat "$ledger"), "model": ${!def}, "startedAt": "$(at "$4")", "trials": [ $7 ], "status": "$6",
  "finishedAt": "$(at "$5")", "note": null, "provenance": null, "restorePending": false, "unloadAfterJob": false, "jobId": "$2",
  "protocol": { "windows": [ 4096, 8192 ], "repetitions": 3, "outputLimit": 768, "presetProtocol": false, "version": 1, "concurrency": 1,
    "temperature": 0, "thinking": "off-requested", "clock": "client monotonic clock, from request send" } }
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
  plan() { # <models, comma-separated> <include baseline>: the suite's plan
    echo "{ \"revisions\": [ \"f9548a1d-407f-4cae-8504-f1931eed4402\" ], \"modelIds\": [ \"${1//,/\", \"}\" ], \"windows\": [ 4096, 8192 ],
    \"repetitions\": 3, \"presetProtocol\": false, \"useMemoryReserve\": false, \"suiteId\": \"$suite\", \"includeBaseline\": $2 }"
  }
  outcome() { echo "{ \"modelId\": \"$1\", \"name\": \"$1\", \"state\": \"$2\", \"reason\": null, \"next\": null }"; }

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

  # A failed benchmark run of fake-coder, yesterday: the product saves one when the run stops on an error, here the model
  # leaving Ready mid-run, which the fake runtime never does. Its settings and provenance are the first real run's.
  t=$(( now - 86400 - 7 * 3600 )); first="$ROOT/master/benchmarks/fake-coder/$(runs benchmarks fake-coder | head -n 1)"
  id="$(date -u -d "@$t" +%Y%m%dT%H%M%SZ)"
  put benchmarks/fake-coder "$id" <<EOF
{ "id": "$id", "modelId": "fake-coder", "origin": "OnDemand", "startedAt": "$(at "$t")", "finishedAt": "$(at $(( t + 9 )))",
  "settings": $(value "$first" settings), "configHash": "$hash_fake_coder", "result": null,
  "error": "fake-coder stopped being Ready (state: Failed).", "cancelled": false, "preset": null, "proxy": "agent-mtls-loopback",
  "provenance": $(value "$first" provenance) }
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

if has running; then
  step "Keeping a tuning run of fake-coder going (DEMO_STATES=running)"
  # The Tune page's call. A Full search tries seven candidates, restarting fake-coder for each, so a run lasts about
  # 6 min (3 with jobs); when one ends, the next starts, and demo-dgx stays paused for tuning.
  ( while :; do http POST /api/models/fake-coder/tune '{"search":"Full"}' >/dev/null 2>&1 || true; sleep 5; done ) &
  tuning() { [[ "$(http GET /api/tuning)" == *'"current":{'* ]]; }
  wait_until 120 "the tuning run to start" tuning
fi

touch "$ROOT/ready"
step "Up: MirbadLLM ${version:-} with a fake fleet${DEMO_STATES:+ (states: $DEMO_STATES)}. Open the port you published, for example http://127.0.0.1:8080/"

# The container lives as long as the master and the agents left running do.
wait -n || true
fail "a demo process exited"
