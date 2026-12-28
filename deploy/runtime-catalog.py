"""Only versioned recipe images explicitly assigned a private repository are mirrored."""
import json
import re
from pathlib import Path


def approved_images(paths):
    approved = {}
    for path in paths:
        recipe = json.loads(path.read_text(encoding="utf-8"))
        if not (repo := recipe.get("mirrorRepository")):
            continue
        model = recipe["model"]
        image = recipe["localImage"]
        engine = model.get("container") or model.get("llamaCpp") or model
        digest = engine["imageDigest"]
        if not (recipe["id"] == model["id"] and recipe["arch"] == "arm64"
                and image == engine["image"] and recipe["imageBytes"] > 0
                and re.fullmatch(r"[a-z0-9][a-z0-9._/-]*:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}", image)
                and re.fullmatch(r"[a-z0-9][a-z0-9._-]*", repo)
                and re.fullmatch(r"sha256:[a-f0-9]{64}", digest)):
            raise ValueError(f"Invalid private runtime in {path.name}")
        target = repo + ":" + image.split(":")[1]
        if approved.setdefault(target, (image, digest)) != (image, digest):
            raise ValueError(f"Conflicting image pins for {target}")
    if not approved:
        raise ValueError("No approved private runtimes")
    return approved


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[1] / "src/MirbadLLM.Agent.Contracts/Recipes"
    for destination, (source, pin) in sorted(approved_images(root.glob("runtime-*.json")).items()):
        print(source, destination, pin.removeprefix("sha256:"))
