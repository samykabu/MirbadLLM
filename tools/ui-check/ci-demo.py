"""Starts the demo container of the CI job "UI checks" (.github/workflows/ci.yml) the way preview.sh does, without
bash, so it runs in the Windows runner's cmd.

  python tools/ui-check/ci-demo.py --name NAME --image IMAGE --port PORT

Runs IMAGE as NAME on 127.0.0.1:PORT (loopback only: the demo's password is public) with the DEMO_STATES of the
environment, and waits until it is healthy, as preview.sh does (630 s: the full state takes about 5 minutes). Exit
code 1, with the container's last lines, when it does not start. The job's last step removes the container and the
image; nothing else is touched.
"""
import os
import subprocess
import sys
import time

WAIT_SECONDS = 630


def docker(*args):
    return subprocess.run(["docker", *args], capture_output=True, text=True, encoding="utf-8", errors="replace", check=False)


def main(argv):
    opt = dict(zip(argv[::2], argv[1::2]))
    if not {"--name", "--image", "--port"} <= opt.keys():
        raise SystemExit(__doc__)
    name, states = opt["--name"], os.environ.get("DEMO_STATES", "")
    started = docker("run", "-d", "--name", name, "-p", f"127.0.0.1:{opt['--port']}:8080",
                     *(["-e", f"DEMO_STATES={states}"] if states else []), opt["--image"])
    if started.returncode != 0:
        print(f"The demo container did not start: {started.stderr.strip()}")
        return 1
    print(f"==> {name} on http://127.0.0.1:{opt['--port']}, states: {states or 'calm fleet'}", flush=True)
    began = time.monotonic()
    while True:
        state = docker("inspect", "-f", "{{.State.Health.Status}}", name)
        status = state.stdout.strip() if state.returncode == 0 else "gone"
        if status == "healthy":
            print(f"==> ready after {int(time.monotonic() - began)} s")
            return 0
        if status in ("gone", "unhealthy") or time.monotonic() - began > WAIT_SECONDS:
            out = docker("logs", "--tail", "60", name)
            print(f"The demo did not become healthy (state: {status}). Last lines:\n{out.stdout}{out.stderr}")
            return 1
        time.sleep(2)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
