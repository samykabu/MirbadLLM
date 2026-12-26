"""Staging only. Check actual CUDA release in the pinned image, including tokenizer caches."""
import torch
from server import pool, release

for key in ("harf-sy", "harf-sa") * 2:
    voice = pool.loaders[key]()
    loaded = torch.cuda.memory_allocated()
    del voice
    release()
    remaining = torch.cuda.memory_allocated()
    reserved = torch.cuda.memory_reserved()
    print(key, "loaded, remaining and reserved MiB:", loaded >> 20, remaining >> 20, reserved >> 20)
    if loaded < 2**30 or remaining > 64 * 2**20 or reserved > 256 * 2**20:
        raise RuntimeError("Voice weights did not load or release cleanly")
