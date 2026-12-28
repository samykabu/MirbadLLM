#!/usr/bin/env bash
# Publish the existing arm64 manifest unchanged in a disposable daemon.
set -euo pipefail
umask 077
echo "::add-mask::${MIRROR%%/*}"
echo "::add-mask::$MIRROR"
echo "::add-mask::$(hostname)"
host="${MIRROR%%/*}"
test -n "$INGRESS" && test -n "$PUSH_PASSWORD" || exit 1
test "$(curl -so /dev/null -w '%{http_code}' --resolve "$host:443:$INGRESS" -m 10 "https://$host/v2/")" = 401
echo 'Verified TLS access to private ingress'
test -n "$MIRROR" && test -n "$PULL_PASSWORD" && test -n "$PULL_USER" || exit 1
test "$(df -BG --output=avail "$(docker info --format '{{.DockerRootDir}}')" | tail -1 | tr -cd '0-9')" -gt 185
catalog=$(python3 deploy/runtime-catalog.py)
daemon="mirbad-cold-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
socket="$daemon-socket"
dind=docker.io/library/docker@sha256:7278248384185bcbb54c7a76b2f0a7d354c4aac920605cc1ab48968d961052fb
docker pull -q --platform linux/arm64 "$dind"
docker volume create "$socket" >/dev/null
clean() {
  docker rm -fv "$daemon" >/dev/null 2>&1 || true
  docker volume rm "$socket" >/dev/null
}
trap clean EXIT
docker run -d --name "$daemon" --add-host "${MIRROR%%/*}:$INGRESS" --cap-add SYS_ADMIN --security-opt apparmor=unconfined --memory=9g --memory-swap=9g \
  -v "$socket:/probe" --entrypoint dockerd "$dind" -H unix:///probe/docker.sock --group=root \
  --bridge=none --iptables=false --ip6tables=false --ip-masq=false --ip-forward=false >/dev/null
cold() { docker exec -i "$daemon" docker -H unix:///probe/docker.sock "$@"; }
for i in $(seq 1 45); do
  if cold info >/dev/null 2>&1; then break; fi
  sleep 1
done
if ! cold info >/dev/null 2>&1; then
  docker logs --tail 20 "$daemon" 2>&1 | sed -E 's/([0-9]{1,3}\.){3}[0-9]{1,3}/<ip>/g'
  exit 1
fi
test "$(cold info --format '{{.Images}}')" = 0
publish() {
  local src="$1" dst="$MIRROR/$2" pin="sha256:$3"
  printf %s "$PULL_PASSWORD" | cold login "$host" --username "$PULL_USER" --password-stdin
  if cold manifest inspect "${dst%:*}@$pin" >/dev/null 2>&1; then
    echo "Already published $src at approved digest"
    return
  fi
  local result
  if result="$(cold manifest inspect "$dst" 2>&1)" || ! grep -Eqi 'no such manifest|manifest unknown|manifest_unknown' <<<"$result"; then
    echo "Refusing to overwrite an existing or unverifiable tag for $src"
    exit 1
  fi
  test "$(docker inspect --type image --format '{{.Architecture}} {{.Id}}' "$src")" = "arm64 $pin"
  docker image inspect "$src" | python3 -c '
import json,sys,re
c=json.load(sys.stdin)[0]["Config"]
for pair in c.get("Env", []):
    key, _, value = pair.partition("=")
    if key in ("TIKTOKEN_CACHE_DIR","TIKTOKEN_RS_CACHE_DIR") and re.fullmatch(r"/[a-zA-Z0-9_./-]+", value):
        continue
    if re.search("TOKEN|PASSWORD|SECRET|API_KEY",key,re.I) and value:
        sys.exit("Review image environment")
'
  echo "Loading original archive for $src"
  docker image save "$src" | cold image load -q
  test "$(cold inspect --type image --format '{{.Id}}' "$src")" = "$pin" || { echo "Archive identity mismatch"; exit 1; }
  echo "Pushing verified image $src"
  printf %s "$PUSH_PASSWORD" | cold login "$host" --username "$PUSH_USER" --password-stdin
  cold image tag "$src" "$dst"
  if ! cold manifest inspect "${dst%:*}@$pin" >/dev/null 2>&1; then
    if ! cold push -q "$dst" 2>&1 | sed -E 's/https?:[^ "]+/<registry>/g;s/([0-9]{1,3}\.){3}[0-9]{1,3}/<ip>/g'; then exit 1; fi
  fi
  printf %s "$PULL_PASSWORD" | cold login "$host" --username "$PULL_USER" --password-stdin
  cold pull -q --platform linux/arm64 "${dst%:*}@$pin"
  test "$(cold inspect --type image --format '{{.Id}}' "${dst%:*}@$pin")" = "$pin"
  echo "Verified read-only pull $src"
}

# docker exec -i must not consume subsequent catalog rows.
processed=0
while read -r src target pin; do
  publish "$src" "$target" "$pin" </dev/null
  processed=$((processed + 1))
done <<<"$catalog"
test "$processed" -eq "$(wc -l <<<"$catalog")"
echo "Verified all $processed approved runtime images"
