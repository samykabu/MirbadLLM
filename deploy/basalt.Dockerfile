# Basalt v0.7.3 for Linux Arm64 (DGX Spark / GB10).
FROM nvidia/cuda:13.0.2-runtime-ubuntu24.04

WORKDIR /opt/basalt
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl python3-venv \
    && rm -rf /var/lib/apt/lists/* \
    && curl -fsSL -o /tmp/basalt.tar.gz https://github.com/jesdga95/basalt/releases/download/v0.7.3/basalt-v0.7.3-linux-arm64.tar.gz \
    && echo "1a325d51989301e7b1d88ceb0cd96084d939b0511259c461e49722657210b20a  /tmp/basalt.tar.gz" | sha256sum -c - \
    && tar -xzf /tmp/basalt.tar.gz --strip-components=1 \
    && rm /tmp/basalt.tar.gz \
    && python3 -m venv .venv \
    && .venv/bin/pip install --no-cache-dir -r requirements.txt

ENV PYTHONUNBUFFERED=1
ENTRYPOINT ["/opt/basalt/bin/basalt"]
