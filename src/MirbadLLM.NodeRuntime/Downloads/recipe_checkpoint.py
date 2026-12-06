"""Mirbad's existing Hub helper verifies one recipe checkpoint in its single writable mount."""
import contextlib
import hashlib
import json
import os
import stat
import sys
import uuid

from huggingface_hub import hf_hub_download


@contextlib.contextmanager
def parent(root, path):
    parts = path.split("/")
    if any(part in ("", ".", "..") or "\\" in part for part in parts):
        raise ValueError("Invalid checkpoint path")
    directory = os.dup(root)
    try:
        for part in parts[:-1]:
            try:
                os.mkdir(part, dir_fd=directory)
            except FileExistsError:
                pass
            child = os.open(part, os.O_DIRECTORY | os.O_NOFOLLOW, dir_fd=directory)
            os.close(directory)
            directory = child
        yield directory, parts[-1]
    finally:
        os.close(directory)


def verify(file, size, digest, output=None):
    if not stat.S_ISREG(os.fstat(file.fileno()).st_mode) or os.fstat(file.fileno()).st_size != size:
        raise ValueError("Unexpected file type or size")
    checksum = hashlib.sha256() if len(digest) == 64 else hashlib.sha1(f"blob {size}\0".encode())
    while chunk := file.read(4 * 1024 * 1024):
        checksum.update(chunk)
        if output is not None:
            output.write(chunk)
    if checksum.hexdigest() != digest:
        raise ValueError("Checkpoint digest mismatch")


def open_file(directory, name):
    return os.fdopen(os.open(name, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK, dir_fd=directory), "rb")


def install(root, file, fetch):
    with parent(root, file["path"]) as (directory, name):
        try:
            existing = open_file(directory, name)
        except FileNotFoundError:
            pass
        else:
            with existing:
                verify(existing, file["size"], file["digest"])
            return
        temporary = ".mirbad-" + uuid.uuid4().hex
        with fetch() as source:
            descriptor = os.open(temporary, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o644, dir_fd=directory)
            try:
                with os.fdopen(descriptor, "wb") as staged:
                    verify(source, file["size"], file["digest"], staged)
                    staged.flush()
                    os.fsync(staged.fileno())
                os.link(temporary, name, src_dir_fd=directory, dst_dir_fd=directory)
            finally:
                os.unlink(temporary, dir_fd=directory)


def prepare(root, repo, revision, files, tokenizer):
    by_path = {file["path"]: file for file in files}
    for path, file in by_path.items():
        def fetch():
            cached = hf_hub_download(repo, filename=path, revision=revision, endpoint="https://huggingface.co",
                                     token=os.environ.get("HF_TOKEN") or False)
            return open(cached, "rb")
        try:
            install(root, file, fetch)
        except (OSError, ValueError) as error:
            raise RuntimeError(f"Cannot verify {path}: {error}") from error
    if tokenizer:
        for name in ("tokenizer.json", "chat_template.jinja"):
            if name in by_path:
                continue
            source = by_path.get("tokenizer-compat/" + name)
            if source is None:
                if name == "tokenizer.json":
                    raise ValueError("Missing tokenizer-compat/tokenizer.json")
                continue
            with parent(root, source["path"]) as (directory, leaf):
                install(root, dict(source, path=name), lambda: open_file(directory, leaf))


if __name__ == "__main__":
    repo, revision, manifest, role = sys.argv[1:]
    root = os.open("/snapshot", os.O_DIRECTORY | os.O_NOFOLLOW)
    try:
        prepare(root, repo, revision, json.loads(manifest), role == "tokenizer")
    finally:
        os.close(root)
