"""Run on Linux with python3 tests/recipe_checkpoint_test.py. Uses no network or GPU."""
import hashlib
import os
import runpy
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest.mock import Mock

hub = types.ModuleType("huggingface_hub")
hub.hf_hub_download = Mock()
sys.modules[hub.__name__] = hub
prepare = runpy.run_path(str(Path(__file__).resolve().parents[1] /
                              "src/MirbadLLM.NodeRuntime/Downloads/recipe_checkpoint.py"))["prepare"]


class CheckpointTests(unittest.TestCase):
    def test_pinned_files_alias_reuse_and_conflicts(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp, "model")
            root.mkdir()
            cached = Path(temp, "cached")
            cached.write_bytes(b"abc")
            hub.hf_hub_download.return_value = cached
            files = [{"path": "tokenizer-compat/tokenizer.json", "size": 3,
                      "digest": hashlib.sha1(b"blob 3\0abc").hexdigest()}]
            fd = os.open(root, os.O_DIRECTORY)
            try:
                prepare(fd, "org/repo", "pin", files, True)
                prepare(fd, "org/repo", "pin", files, True)
                self.assertEqual((root / "tokenizer.json").read_bytes(), b"abc")
                hub.hf_hub_download.assert_called_once()
                (root / "tokenizer.json").write_bytes(b"bad")
                with self.assertRaisesRegex(ValueError, "digest mismatch"):
                    prepare(fd, "org/repo", "pin", files, True)
                self.assertEqual((root / "tokenizer.json").read_bytes(), b"bad")
                (root / "link").symlink_to(temp, target_is_directory=True)
                with self.assertRaises(RuntimeError):
                    prepare(fd, "org/repo", "pin", [dict(files[0], path="link/escaped")], False)
                self.assertFalse(Path(temp, "escaped").exists())
            finally:
                os.close(fd)


if __name__ == "__main__":
    unittest.main()
