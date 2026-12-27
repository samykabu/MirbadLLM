#!/bin/bash
# Invoked only in the pinned ARM64 CUDA development container. No host paths, GPU or Docker socket.
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive HOME=/build
mkdir -p /build/zig
cd /build
apt-get -o Acquire::Retries=3 update -qq
apt-get install -y -qq --no-install-recommends git ca-certificates curl xz-utils
curl --retry 3 -fsSL https://ziglang.org/download/0.17.0/zig-aarch64-linux-0.17.0.tar.xz -o zig.tar.xz
echo '9e8d11661d4ae3bd57702a3832781e23ad151dde5798e16a5ccd503f65234ff8  zig.tar.xz' | sha256sum -c -
tar -xJf zig.tar.xz --strip-components=1 -C zig
# The upstream release tar omits test imports used by build.zig.
git clone --quiet --depth 1 --branch v1.4.10 https://github.com/ashhart/TensorFold.git source
cd source
test "$(git rev-parse HEAD)" = 32e087d24ca4fac4c1f20ffdad836a561830d492
test "$(cat .zig-version)" = 0.17.0
/build/zig/zig build nemochonk-cuda-serve -Dnemochonk-nvcc=/usr/local/cuda/bin/nvcc -Dnemochonk-sm=121 -Doptimize=ReleaseFast -j4
exe=zig-out/bin/tensorfold-nemochonk
digest=$(sha256sum "$exe" | cut -d ' ' -f1)
# Only publish a complete binary. Never truncate an existing executable or follow a pre-existing link.
tmp=$(mktemp -d /dest/.install.XXXXXXXX)
install -m 0555 "$exe" "$tmp/tensorfold-nemochonk"
mv -Tf "$tmp/tensorfold-nemochonk" /dest/tensorfold-nemochonk
rmdir "$tmp"
echo "$digest  /dest/tensorfold-nemochonk" | sha256sum -c -
echo "mirbad-nemochonk-sha256=$digest"
