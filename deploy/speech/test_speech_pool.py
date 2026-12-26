import unittest
from concurrent.futures import ThreadPoolExecutor

from speech_pool import SpeechPool, Unavailable


class SpeechPoolTests(unittest.TestCase):
    def setUp(self):
        self.loads, self.releases = [], []
        self.pool = SpeechPool({"sy": lambda: self.loads.append("sy") or object(),
                                "sa": lambda: self.loads.append("sa") or object()},
                               lambda: len(self.loads) * 2**30, lambda: self.releases.append(True))

    def run_voice(self, key):
        with self.pool.use(key, timeout=2) as voice:
            return voice

    def test_single_load_for_concurrent_users_and_stale_eviction(self):
        self.assertEqual(self.pool.state(), [])
        with ThreadPoolExecutor(2) as executor:
            first, second = [executor.submit(self.run_voice, "sy") for _ in range(2)]
            ticket = self.pool.next_start(1)
            self.assertFalse(self.pool.decide("expired", True))
            self.assertTrue(self.pool.decide(ticket["id"], True))
            self.assertIs(first.result(), second.result())
        self.assertEqual(self.loads, ["sy"])
        old, = self.pool.state()
        self.assertEqual(old["gib"], 1)
        with self.pool.use("sy"):
            self.assertTrue(self.pool.state()[0]["busy"])
            self.assertFalse(self.pool.unload("sy", old["epoch"]))
        self.assertFalse(self.pool.unload("sy", old["epoch"]))
        self.assertTrue(self.pool.unload("sy", self.pool.state()[0]["epoch"]))
        self.assertEqual(self.releases, [True])
        self.assertEqual(self.pool.state(), [])
        with ThreadPoolExecutor(1) as executor:
            again = executor.submit(self.run_voice, "sy")
            self.pool.decide(self.pool.next_start(1)["id"], True)
            self.assertIsNot(first.result(), again.result())
        self.assertEqual(self.loads, ["sy", "sy"])

    def test_fail_closed_on_refusal_timeout_or_load_error(self):
        with self.assertRaises(Unavailable), self.pool.use("sy", timeout=0):
            self.fail()
        with ThreadPoolExecutor(1) as executor:
            refused = executor.submit(self.run_voice, "sa")
            self.pool.decide(self.pool.next_start(1)["id"], False, 2)
            with self.assertRaisesRegex(Unavailable, "2"):
                refused.result()
            self.pool.loaders["sa"] = lambda: 1 / 0
            failed = executor.submit(self.run_voice, "sa")
            with self.assertRaises(ZeroDivisionError):
                self.pool.decide(self.pool.next_start(1)["id"], True)
            with self.assertRaises(Unavailable):
                failed.result()
        self.assertEqual(self.loads, [])
        self.assertEqual(self.pool.state(), [])
        self.assertIsNone(self.pool.next_start(0))
