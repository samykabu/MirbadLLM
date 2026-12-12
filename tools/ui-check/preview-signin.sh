#!/usr/bin/env bash
# Starts the demo image that preview.sh built, with admin login ON, to look at the pages a signed-in admin sees
# (Sign in, Admin profile, the account menu) in a browser. preview.sh's demo has no admin password.
#
#   PORT=8094 NAME=mirbadllm-p1-auth IMAGE=mirbadllm-demo:p1-auth tools/ui-check/preview-signin.sh
#   ADMIN_PASSWORD=... to choose the password; the default is printed. Stop it with preview.sh --stop.
#
# How: the demo's entrypoint seeds its fake fleet over the admin API with no login, so the password cannot be set
# from the start. This runs a copy of that entrypoint which, once the fleet is seeded, stops the master and starts it
# again with the same settings plus MirbadLLM__AdminPassword, the product's own setting. Nothing in the image or the
# product changes. The password is a throwaway for this container on loopback, not a credential of anything else.
set -euo pipefail

PORT="${PORT:-8090}"
NAME="${NAME:-mirbadllm-preview}"
IMAGE="${IMAGE:-mirbadllm-demo:preview}"
ADMIN_PASSWORD="${ADMIN_PASSWORD:-preview-admin-password}"

# The copy of demo.sh: remember the master's process, and before the demo is declared ready restart it with the password.
PATCH='
set -euo pipefail
src=/opt/mirbadllm-demo/demo.sh
grep -q "dotnet MirbadLLM.Web.dll ) >\"\$ROOT/logs/master.log\" 2>&1 &" "$src" && grep -q "^touch \"\$ROOT/ready\"" "$src" ||
  { echo "demo.sh changed: preview-signin.sh no longer knows where to restart the master." >&2; exit 1; }
sed -e "s|^HERE=.*|HERE=/opt/mirbadllm-demo|" \
    -e "/dotnet MirbadLLM.Web.dll ) >\"\$ROOT\/logs\/master.log\" 2>&1 &/a MASTER_PID=\$!" \
    -e "/^touch \"\$ROOT\/ready\"/i step \"Restarting the master with admin login on\"\nmapfile -d \"\" MASTER_ENV </proc/\$MASTER_PID/environ\nkill \$MASTER_PID; wait \$MASTER_PID 2>/dev/null || true\n( cd /app \\&\\& exec env \"\${MASTER_ENV[@]}\" MirbadLLM__AdminPassword=\"\$PREVIEW_ADMIN_PASSWORD\" dotnet MirbadLLM.Web.dll ) >>\"\$ROOT/logs/master.log\" 2>\\&1 \\&\nwait_until 90 \"the master with admin login on\" http GET /healthz" \
    "$src" >/tmp/demo-signin.sh
exec bash /tmp/demo-signin.sh
'

docker image inspect "$IMAGE" >/dev/null 2>&1 || { echo "No image $IMAGE: run tools/ui-check/preview.sh first (it builds it)." >&2; exit 1; }
for id in $(docker ps -q --filter "publish=$PORT"); do
  name="$(docker inspect -f '{{.Name}}' "$id")"; name="${name#/}"
  [[ "$name" == "$NAME" ]] || { echo "Port $PORT is held by the container '$name'. Stop it or set PORT." >&2; exit 1; }
done
docker rm -f "$NAME" >/dev/null 2>&1 || true

echo "==> starting $NAME on http://127.0.0.1:$PORT with admin login on"
MSYS_NO_PATHCONV=1 docker run -d --rm --name "$NAME" -p "127.0.0.1:$PORT:8080" -e PREVIEW_ADMIN_PASSWORD="$ADMIN_PASSWORD" \
  --entrypoint bash "$IMAGE" -c "$PATCH" >/dev/null

deadline=$(( $(date +%s) + 300 ))
while :; do
  state="$(docker inspect -f '{{.State.Health.Status}}' "$NAME" 2>/dev/null || echo gone)"
  case "$state" in
    healthy) echo "==> ready: http://127.0.0.1:$PORT/login  admin password: $ADMIN_PASSWORD"; exit 0 ;;
    gone|unhealthy) echo "The preview did not start (state: $state). Last lines:" >&2; docker logs --tail 40 "$NAME" >&2 || true; exit 1 ;;
  esac
  (( $(date +%s) < deadline )) || { echo "Timed out waiting for the preview to be healthy." >&2; docker logs --tail 40 "$NAME" >&2 || true; exit 1; }
  sleep 2
done
