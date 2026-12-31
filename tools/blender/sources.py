"""Downloads what the asset scripts read into build/sources, once.

    python sources.py              everything, about 1.6 GB
    python sources.py mpfb cmu     only these: mpfb (bodies, every script needs it), makehuman (skins, hair and kit), rocketbox (heads), cmu (movement),
                                   blender (the body). tools/turf.py and tools/skies.py fetch their own pictures

Git sources are pinned to a commit and the archive to its SHA-256. Licences are listed in CREDITS.txt.
"""
import hashlib
import io
import shutil
import sys
import tarfile
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MPFB = "30c159e4632ce72a6c0c6ec9650987cf432608cc"
ROCKETBOX = "0943055db6ec570bcef9f2c8b41c9e5467c808f9"
CMU = "09a07f54f3bbb58797325f009282d0b2048a2871"
PACK = ("https://github.com/Makehuman-2/MH2_Asset_Repository_CCO/releases/download/CC0/legacy-mh_system_CC0.zip",
        "d38970b0a2a06dbcb2d3f55aa3d673c45bc88e7bd1f4afa0368a0782938d55bc")
HUMANS = ("https://download.blender.org/demo/asset-bundles/human-base-meshes/human-base-meshes-bundle-v1.4.1.zip",
          "811f43accbb31a88266d932f8f5563b2d13586fca0ba2693aad1f5fe582b3515")
TAKES = ("02_03 02_04 09_01 10_01 10_02 10_03 10_05 10_06 11_01 35_01 35_22 74_04 74_05 75_09 78_12 78_13 78_29 79_69 82_12 87_03 90_18 "
         "104_37 104_48 118_20 "
         "127_05 127_07 127_15 127_17 127_23 139_16 140_09 141_33 143_02 "
         "40_12 41_11 137_28").split()

# The numbers of the heads, whose head each of them is, the mark of his pictures and whether he has loose strands of hair that are kept.
# The missing numbers are second men from the same photographs: see MIXED in heads.py.
MEN = {
    0: ("Adults/Male_Adult_06", "m011", True), 1: ("Adults/Male_Adult_08", "m014", True), 2: ("Adults/Male_Adult_07", "m013", True),
    3: ("Adults/Male_Adult_16", "m019", False), 4: ("Adults/Male_Adult_01", "m002", True), 6: ("Adults/Male_Adult_02", "m003", True),
    7: ("Adults/Male_Adult_20", "m027", False), 9: ("Professions/Business_Male_03", "m020", True), 11: ("Professions/Business_Male_06", "m025", False),
    12: ("Professions/Medical_Male_01", "m152", True), 15: ("Professions/Military_Male_03", "sm004", False),
    18: ("Adults/Male_Adult_11", "m001", False), 19: ("Professions/Police_Male_04", "m173", False), 21: ("Professions/Police_Male_06", "m175", False),
    22: ("Professions/Police_Male_07", "m176", False), 23: ("Professions/Sports_Male_01", "m021", False), 24: ("Professions/Sports_Male_02", "m301", False),
    26: ("Professions/Sports_Male_04", "m026", False), 28: ("Professions/Business_Male_01", "m005", True), 29: ("Professions/Pilot_Male_01", "m150", False),
    34: ("Professions/Military_Male_05", "sm022", False),
    # These wear their hair long or under a cap in the library. Here somebody else's grows on them: see HAIR in heads.py.
    8: ("Professions/Medical_Male_02", "m154", False), 13: ("Professions/Police_Male_03", "m172", False), 14: ("Professions/Medical_Male_04", "m162", False),
    20: ("Professions/Construction_Male_04", "m103", False), 31: ("Professions/Medical_Male_05", "m163", False),
}
# Who is not in the game himself and lends his hair.
LENDERS = {36: ("Professions/Police_Male_05", "m169", False)}


def fetch(url):
    print(url)
    with urllib.request.urlopen(url) as answer:
        return answer.read()


def fill(folder, write):
    """Runs write on a temporary folder, so that a broken download never looks like a finished one."""
    if folder.exists():
        return
    part = folder.with_name(folder.name + ".part")
    shutil.rmtree(part, ignore_errors=True)
    part.mkdir(parents=True)
    write(part)
    part.rename(folder)


def body(folder):
    """MPFB's base mesh, morph targets and weights."""
    inside = f"mpfb2-{MPFB}/src/mpfb/data/"
    with tarfile.open(fileobj=io.BytesIO(fetch(f"https://codeload.github.com/makehumancommunity/mpfb2/tar.gz/{MPFB}"))) as tar:
        for member in tar.getmembers():
            if member.isfile() and member.name.startswith(inside):
                member.name = member.name[len(inside):]
                tar.extract(member, folder, filter="data")


def men(folder):
    """The men of Microsoft Rocketbox whose heads heads.py uses."""
    whole = f"https://raw.githubusercontent.com/microsoft/Microsoft-Rocketbox/{ROCKETBOX}/Assets/Avatars/"
    for name, mark, loose in (MEN | LENDERS).values():
        colour = "head_color_acu" if name.endswith("Military_Male_05") else "head_color"
        for path in [f"Export/{name.split('/')[1]}_facial.fbx"] + [f"Textures/{mark}_{kind}.tga" for kind in (colour, "head_normal", "head_specular", "opacity_color")[:4 if loose else 3]]:
            (folder / name / path).parent.mkdir(parents=True, exist_ok=True)
            (folder / name / path).write_bytes(fetch(f"{whole}{name}/{path}"))


def pack(folder):
    """MakeHuman's own skins, eyes, hair and clothes."""
    data = fetch(PACK[0])
    if hashlib.sha256(data).hexdigest() != PACK[1]:
        sys.exit("The MakeHuman pack is not the expected file")
    zipfile.ZipFile(io.BytesIO(data)).extractall(folder)


def humans(folder):
    """The realistic male of Blender Studio."""
    data = fetch(HUMANS[0])
    if hashlib.sha256(data).hexdigest() != HUMANS[1]:
        sys.exit("The bundle of human meshes is not the expected file")
    with zipfile.ZipFile(io.BytesIO(data)) as bundle:
        name = next(n for n in bundle.namelist() if n.endswith(".blend"))
        (folder / "human_base_meshes_bundle.blend").write_bytes(bundle.read(name))


def takes(folder):
    """The motion capture that moves.py cuts its clips from."""
    for take in TAKES:
        subject = int(take.split("_")[0])
        url = f"https://raw.githubusercontent.com/una-dinosauria/cmu-mocap/{CMU}/data/{subject:03d}/{take}.bvh"
        (folder / f"{take}.bvh").write_bytes(fetch(url))


if __name__ == "__main__":
    parts = dict(mpfb=body, makehuman=pack, rocketbox=men, cmu=takes, blender=humans)
    for part in sys.argv[1:] or parts:
        fill(ROOT / "build" / "sources" / part, parts[part])
