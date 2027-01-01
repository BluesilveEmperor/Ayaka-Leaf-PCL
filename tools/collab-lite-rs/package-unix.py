"""Build a portable Ayaka directory from a Cargo build and pinned EasyTier assets."""
import argparse
import hashlib
import io
from pathlib import Path
import shutil
import tarfile
import tempfile
import tomllib
import urllib.request
import zipfile

HASHES = {
    "linux-aarch64": "f533ec25a7ea714e09f645615012200278058525795cc3bb690ff011aec1a70f",
    "linux-x86_64": "61b659eaedba658fa66fe47d17e1426cdd77e5d02fa15fed447bb4357c09dfd6",
    "macos-aarch64": "4be1882d1aa36d31c1d6ba0596f2cf8a097e371f8da124212324b2e0f8df7e4b",
    "macos-x86_64": "89fc28a6e6995259d76ce3f11775220e8a21c760e94df91a6a9db30a69b6982e",
}
ROOT = Path(__file__).resolve().parent
VERSION = tomllib.loads((ROOT / "Cargo.toml").read_text(encoding="utf-8-sig"))["package"]["version"]


def package(platform, binaries, output, cli_only):
    cache = ROOT / "target/components"
    cache.mkdir(parents=True, exist_ok=True)
    asset = f"easytier-{platform}-v2.6.4.zip"
    file = cache / asset
    if not file.exists():
        url = "https://github.com/EasyTier/EasyTier/releases/download/v2.6.4/" + asset
        with urllib.request.urlopen(url, timeout=90) as source:
            data = source.read()
        if hashlib.sha256(data).hexdigest() != HASHES[platform]:
            raise ValueError("EasyTier download checksum mismatch")
        file.write_bytes(data)
    data = file.read_bytes()
    if hashlib.sha256(data).hexdigest() != HASHES[platform]:
        raise ValueError(f"EasyTier checksum mismatch: {file}")
    output.mkdir(exist_ok=True, parents=True)
    flavor = "CLI" if cli_only else "Desktop"
    dest = output / f"Ayaka-{flavor}-{VERSION}-{platform}.tar.gz"
    with tempfile.TemporaryDirectory() as tmp:
        folder = Path(tmp) / "Ayaka"
        network = folder / "easytier"
        network.mkdir(parents=True)
        with zipfile.ZipFile(io.BytesIO(data)) as archive:
            for tool in ("easytier-core", "easytier-cli"):
                entry, = [item for item in archive.namelist() if Path(item).name == tool]
                (network / tool).write_bytes(archive.read(entry))
            for item in archive.namelist():
                if Path(item).name.lower().startswith(("license", "copying")):
                    (network / Path(item).name).write_bytes(archive.read(item))
        shutil.copyfile(binaries / "ayaka", folder / "ayaka")
        if not cli_only:
            shutil.copyfile(binaries / "collab-lite", folder / "collab-lite")
        shutil.copyfile(ROOT / "PORTABLE.md", folder / "README.md")
        with tarfile.open(dest, "w:gz") as tar:
            for path in sorted(folder.rglob("*")):
                if path.is_file():
                    info = tar.gettarinfo(str(path), "Ayaka/" + path.relative_to(folder).as_posix())
                    info.mode = 0o644 if path.suffix == ".md" else 0o755
                    with path.open("rb") as stream:
                        tar.addfile(info, stream)
    checksum = hashlib.sha256(dest.read_bytes()).hexdigest()
    dest.with_name(dest.name + ".sha256").write_text(f"{checksum}  {dest.name}\n", encoding="ascii")
    print(dest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("platform", choices=HASHES)
    parser.add_argument("--bin-dir", type=Path, default=ROOT / "target/release")
    parser.add_argument("--out", type=Path, default=ROOT / "target/portable")
    parser.add_argument("--cli-only", action="store_true")
    args = parser.parse_args()
    package(args.platform, args.bin_dir, args.out, args.cli_only)
