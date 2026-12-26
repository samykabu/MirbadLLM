"""One GPU, a single outstanding cold start, and compare-and-swap eviction."""
import threading
import time
import uuid
from collections import Counter
from contextlib import contextmanager


class Unavailable(Exception):
    pass


class SpeechPool:
    def __init__(self, loaders, allocated, release):
        self.loaders, self.allocated, self.release = loaders, allocated, release
        self.gpu = threading.Lock()
        self.changed = threading.Condition()
        self.pending = None
        self.users = Counter()
        self.models = {}
        self.residents = {}

    @contextmanager
    def use(self, key, timeout=25):
        with self.changed:
            self.users[key] += 1
        try:
            with self.gpu:
                with self.changed:
                    if key not in self.models:
                        ticket = {"id": str(uuid.uuid4()), "key": key}
                        self.pending = ticket
                        self.changed.notify_all()
                        if not self.changed.wait_for(lambda: self.pending is None, timeout):
                            self.pending = None
                        if key not in self.models:
                            raise Unavailable(ticket.get("missing", 0))
                yield self.models[key]
        finally:
            with self.changed:
                self.users[key] -= 1
                if key in self.residents:
                    self.residents[key].update(last=time.monotonic(), epoch=str(uuid.uuid4()))

    def next_start(self, timeout=10):
        with self.changed:
            if self.changed.wait_for(lambda: self.pending is not None, timeout):
                return self.pending.copy()

    def decide(self, ticket_id, allow, missing=0):
        # Hold the condition through loading. A timed-out waiter cannot leave a late load behind.
        with self.changed:
            if not self.pending or self.pending["id"] != ticket_id:
                return False
            key = self.pending["key"]
            try:
                if allow:
                    before = self.allocated()
                    self.models[key] = self.loaders[key]()
                    self.residents[key] = dict(gib=max(0, self.allocated() - before) / 2**30,
                                               last=time.monotonic(), epoch=str(uuid.uuid4()))
                else:
                    self.pending["missing"] = missing
            except Exception:
                self.models.pop(key, None)
                self.release()
                raise
            finally:
                self.pending = None
                self.changed.notify_all()
            return True

    def state(self):
        with self.changed:
            return [dict(key=k, epoch=r["epoch"], gib=r["gib"], busy=bool(self.users[k]),
                         age=time.monotonic() - r["last"]) for k, r in self.residents.items()]

    def unload(self, key, epoch):
        with self.changed:
            if self.users[key] or self.residents.get(key, {}).get("epoch") != epoch:
                return False
            del self.residents[key], self.models[key]
            self.release()
            return True
