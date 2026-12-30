"""Packs the exports in build/windows, build/macos and build/linux for players: one archive per system in build/packages, each with the guide, the
credits and all licences. Run it where the game was exported, because it takes the licences of Godot, .NET and Epic's SDK from there."""
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from concurrent.futures import ThreadPoolExecutor

ROOT = pathlib.Path(__file__).resolve().parent.parent
BUILD, OUT = ROOT / "build", ROOT / "build" / "packages"
LEVEL = 6
VERSION = re.search(r'^config/version="([^"]+)"', (ROOT / "godot" / "project.godot").read_text(), re.M)[1]


def papers(folder):
    """What goes with the game on every system: returns the files by the name they get."""
    files = {"README.txt": ROOT / "docs" / "guide.md", "CREDITS.txt": ROOT / "CREDITS.txt", "CHANGELOG.txt": ROOT / "CHANGELOG.md"}
    godot = folder / "Godot.txt"
    subprocess.run([os.environ.get("GODOT", "godot"), "--headless", "--script", ROOT / "tools" / "licences.gd", "--", godot], check=True, stdout=subprocess.DEVNULL)
    files["licences/Godot.txt"] = godot
    files["licences/Inter.txt"] = ROOT / "godot" / "fonts" / "Inter-OFL.txt"
    files["licences/Archivo.txt"] = ROOT / "godot" / "fonts" / "Archivo-OFL.txt"
    files["licences/Lucide.txt"] = ROOT / "godot" / "fonts" / "Lucide-LICENSE.txt"
    files["licences/Microsoft Rocketbox.txt"] = ROOT / "godot" / "models" / "Heads-LICENSE.txt"
    dotnet = pathlib.Path(shutil.which("dotnet")).resolve().parent
    files["licences/dotNET.txt"] = dotnet / "LICENSE.txt"
    files["licences/dotNET third parties.txt"] = dotnet / "ThirdPartyNotices.txt"
    if (BUILD / "eos").exists():
        notices = [p for p in sorted((BUILD / "eos" / "ThirdPartyNotices").rglob("*")) if p.is_file()]
        if not notices:
            sys.exit("FAIL Epic's SDK is here without the licences that have to go with it")
        files.update({f"licences/Epic Online Services/{p.name}": p for p in notices})
    return files


def clean():
    """No token that this machine works with may end up in what players get. Epic's keys for clients have to be in the game."""
    tokens = [value.encode(code) for name, value in os.environ.items() if name.endswith("_TOKEN") and len(value) > 15 for code in ("utf-8", "utf-16-le")]
    for file in (p for system in ("windows", "macos", "linux") for p in (BUILD / system).rglob("*") if p.is_file()):
        inside = [file.read_bytes()]
        if file.suffix == ".zip":
            with zipfile.ZipFile(file) as z:
                inside = [z.read(n) for n in z.namelist()]
        if any(token in data for data in inside for token in tokens):
            sys.exit(f"FAIL {file.relative_to(BUILD)} holds a token")


def main():
    shutil.rmtree(OUT, ignore_errors=True)
    OUT.mkdir(parents=True)
    with tempfile.TemporaryDirectory() as folder:
        extra = papers(pathlib.Path(folder))
        name = f"Scores-{VERSION}"

        def files(system):
            return sorted(p for p in (BUILD / system).rglob("*") if p.is_file())

        def windows():
            with zipfile.ZipFile(OUT / f"{name}-windows.zip", "w", zipfile.ZIP_DEFLATED, compresslevel=LEVEL) as z:
                for file in files("windows"):
                    z.write(file, f"Scores/{file.relative_to(BUILD / 'windows').as_posix()}")
                for title, file in extra.items():
                    z.write(file, f"Scores/{title}")

        def macos():
            # Godot has packed and signed the app already: nothing inside it may change.
            shutil.copy(BUILD / "macos" / "Scores.zip", OUT / f"{name}-macos.zip")
            with zipfile.ZipFile(OUT / f"{name}-macos.zip", "a", zipfile.ZIP_DEFLATED, compresslevel=LEVEL) as z:
                for title, file in extra.items():
                    z.write(file, title)

        def linux():
            with tarfile.open(OUT / f"{name}-linux.tar.gz", "w:gz", compresslevel=LEVEL) as t:
                for file in files("linux"):
                    t.add(file, f"Scores/{file.relative_to(BUILD / 'linux').as_posix()}")
                for title, file in extra.items():
                    t.add(file, f"Scores/{title}")

        # Compressing leaves Python's lock, so they really run side by side.
        with ThreadPoolExecutor() as pool:
            for done in [pool.submit(system) for system in (windows, macos, linux)]:
                done.result()
    clean()
    for file in sorted(OUT.iterdir()):
        print(f"{file.name}  {file.stat().st_size / 1e6:.0f} MB")


main()
