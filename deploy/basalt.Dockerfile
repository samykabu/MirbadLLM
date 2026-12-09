# Basalt v0.7.1 for Linux Arm64 (DGX Spark / GB10).
FROM nvidia/cuda:13.0.2-runtime-ubuntu24.04

WORKDIR /opt/basalt
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl python3-venv \
    && rm -rf /var/lib/apt/lists/* \
    && curl -fsSL -o /tmp/basalt.tar.gz https://github.com/jesdga95/basalt/releases/download/v0.7.1/basalt-v0.7.1-linux-arm64.tar.gz \
    && echo "3107ab4d3bf323c0e22cd127d12a354bb54ff530709621ab65ec1f0b427a3dd9  /tmp/basalt.tar.gz" | sha256sum -c - \
    && tar -xzf /tmp/basalt.tar.gz --strip-components=1 \
    && rm /tmp/basalt.tar.gz \
    && python3 -m venv .venv \
    && .venv/bin/pip install --no-cache-dir -r requirements.txt

ENV PYTHONUNBUFFERED=1
ENTRYPOINT ["/opt/basalt/bin/basalt"]
