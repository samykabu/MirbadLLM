#!/usr/bin/env bash
# Builds the demo image (deploy/Dockerfile, target "demo": a master and two fake nodes in one container, no GPU)
# from this checkout and starts it on 127.0.0.1:8090, in place of a preview that is already running.
#
#   tools/ui-check/preview.sh            build, replace, wait until healthy
#   tools/ui-check/preview.sh --stop     stop the preview
#   PORT=8091 NAME=mirbadllm-c-phase2 tools/ui-check/preview.sh
#   DEMO_STATES=attention tools/ui-check/preview.sh    the states the calm fleet does not show (README.md here)
#
# The demo runs in the Development environment with users whose password is public (signin.py): keep it on loopback. Downloads, image pulls
# and host services do not work in it. It never touches a real node or the live console.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
PORT="${PORT:-8090}"
NAME="${NAME:-mirbadllm-preview}"
IMAGE="${IMAGE:-mirbadllm-demo:preview}"

stop_previews() {
  # Only containers of this product are stopped: anything else on the port is the user's and is left alone.
  local id name
  for id in $(docker ps -q --filter "publish=$PORT"); do
    name="$(docker inspect -f '{{.Name}}' "$id")"; name="${name#/}"
    case "$name" in
      mirbadllm-*) echo "==> stopping $name"; docker stop "$id" >/dev/null ;;
      *) echo "Port $PORT is held by the container '$name', which is not a MirbadLLM preview. Stop it or set PORT." >&2; exit 1 ;;
    esac
  done
  docker rm -f "$NAME" >/dev/null 2>&1 || true
}

if [[ "${1:-}" == "--stop" ]]; then
  stop_previews
  exit 0
fi

# operate and updatefail show agents from another build than the master's, and a master compares builds only when it knows
# its commit; releases marks the release this build is. Those states' image is built with the commit. Without them it stays
# "unknown", so the agent bundles' build layers are reused.
revision=unknown states=" ${DEMO_STATES:-} "
for state in operate releases updatefail; do
  [[ "${states//,/ }" != *" $state "* ]] || revision="$(git -C "$ROOT" rev-parse --short=12 HEAD)"
done
echo "==> building $IMAGE from $ROOT"
docker build -f "$ROOT/deploy/Dockerfile" --target demo --build-arg "SOURCE_REVISION=$revision" -t "$IMAGE" "$ROOT"
stop_previews
echo "==> starting $NAME on http://127.0.0.1:$PORT"
docker run -d --rm --name "$NAME" -p "127.0.0.1:$PORT:8080" ${DEMO_STATES:+-e "DEMO_STATES=$DEMO_STATES"} "$IMAGE" >/dev/null

deadline=$(( $(date +%s) + 630 ))
while :; do
  state="$(docker inspect -f '{{.State.Health.Status}}' "$NAME" 2>/dev/null || echo gone)"
  case "$state" in
    healthy) echo "==> ready: http://127.0.0.1:$PORT  (sample of the option C parts: /dev/kit)"; exit 0 ;;
    gone|unhealthy) echo "The preview did not start (state: $state). Last lines:" >&2; docker logs --tail 40 "$NAME" >&2 || true; exit 1 ;;
  esac
  (( $(date +%s) < deadline )) || { echo "Timed out waiting for the preview to be healthy." >&2; docker logs --tail 40 "$NAME" >&2 || true; exit 1; }
  sleep 2
done
