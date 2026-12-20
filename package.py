"""Build the Thunderstore package: dist/<team>-PlaneImagePluginFixed-<version>.zip.

    python3 package.py [--team Gamemastery]

LordAshes' Plane Image Plugin 2.0.1 is downloaded from Thunderstore (kept in build/), checked to be exactly the release
the fix was made for, patched by patcher/ (dotnet), checked to be exactly the patched build that was tested, and
packaged with his files (CC0) beside ours: manifest.json, icon.png (256x256), README.md, CHANGELOG.md, LICENSE,
PlaneImagePlugin.dll and his plugins/CustomData samples. The plugin's own id is unchanged, so its settings file and
the planes saved on boards carry over from his release.
"""
import argparse
import hashlib
import io
import json
import re
import struct
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
ORIGINAL_URL = "https://thunderstore.io/package/download/LordAshes/PlaneImagePlugin/2.0.1/"
# PlaneImagePlugin.dll in LordAshes' 2.0.1, and after the fix: the build stops if either differs
ORIGINAL_DLL = "78d9e264beb7ec7e1b7e2ace371e0caeef39b461c68a98b611bc3b246f85213e"
PATCHED_DLL = "e1d1a6cb6a78af07c55ab66c28703558fe7eefe1e6876f24e727d1695eb75e11"


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def png_size(data: bytes) -> tuple[int, int]:
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        sys.exit("icon.png is not a PNG")
    return struct.unpack(">II", data[16:24])


def original() -> zipfile.ZipFile:
    cached = ROOT / "build/LordAshes-PlaneImagePlugin-2.0.1.zip"
    if not cached.exists():
        cached.parent.mkdir(exist_ok=True)
        # (Thunderstore refuses Python's default User-Agent)
        request = urllib.request.Request(ORIGINAL_URL, headers={"User-Agent": "plane-image-plugin-fixed/1"})
        with urllib.request.urlopen(request, timeout=60) as r:
            cached.write_bytes(r.read())
    return zipfile.ZipFile(io.BytesIO(cached.read_bytes()))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--team", default="Gamemastery", help="the Thunderstore team (namespace) it is uploaded under")
    team = ap.parse_args().team

    manifest = json.loads((ROOT / "package/manifest.json").read_text(encoding="utf-8"))
    name, version = manifest["name"], manifest["version_number"]
    problems = []
    if not re.fullmatch(r"[A-Za-z0-9_]+", name):
        problems.append(f"name {name!r}: letters, digits and underscores only")
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        problems.append(f"version {version!r}: must be major.minor.patch")
    if len(manifest["description"]) > 250:
        problems.append(f"description is {len(manifest['description'])} characters (250 at most)")
    for dep in manifest["dependencies"]:
        if not re.fullmatch(r"[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+", dep):
            problems.append(f"dependency {dep!r}: must be Team-Name-major.minor.patch")
    icon = (ROOT / "package/icon.png").read_bytes()
    if png_size(icon) != (256, 256):
        problems.append("icon.png must be 256x256")
    if f"## {version}" not in (ROOT / "CHANGELOG.md").read_text(encoding="utf-8"):
        problems.append(f"CHANGELOG.md has no entry for {version}")

    src = original()
    dll = src.read("PlaneImagePlugin.dll")
    if sha(dll) != ORIGINAL_DLL:
        problems.append("the downloaded PlaneImagePlugin.dll is not LordAshes' 2.0.1 the fix was made for")
    if problems:
        sys.exit("not packaged:\n  " + "\n  ".join(problems))

    work = ROOT / "build/PlaneImagePlugin.dll"
    work.write_bytes(dll)
    run = subprocess.run(["dotnet", "run", "--project", str(ROOT / "patcher"), "--", str(work)], capture_output=True, text=True)
    if run.returncode != 0:
        sys.exit(f"the patcher failed:\n{run.stdout}{run.stderr}")
    patched = work.read_bytes()
    if sha(patched) != PATCHED_DLL:
        sys.exit("the patched DLL is not the build that was tested (a different Mono.Cecil?): check it in game, then "
                 f"update PATCHED_DLL to {sha(patched)}")

    out = ROOT / "dist" / f"{team}-{name}-{version}.zip"
    out.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.write(ROOT / "package/manifest.json", "manifest.json")
        z.writestr("icon.png", icon)
        readme = (ROOT / "README.md").read_text(encoding="utf-8")
        z.writestr("README.md", readme + "\n---\n\n# LordAshes' README (2.0.1)\n\n" + src.read("README.md").decode("utf-8", "replace"))
        changelog = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
        z.writestr("CHANGELOG.md", changelog + "\n## LordAshes' releases\n\n" + src.read("CHANGELOG.MD").decode("utf-8", "replace"))
        z.writestr("LICENSE", src.read("LICENSE.TXT"))
        z.writestr("PlaneImagePlugin.dll", patched)
        for info in src.infolist():
            if info.filename.startswith("plugins/") and not info.is_dir():
                z.writestr(info.filename, src.read(info.filename))
    print(out)


if __name__ == "__main__":
    main()
