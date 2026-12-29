"""Checks the Mac package without a Mac: python3 tools/mac.py build/packages/Fixture-VERSION-macos.zip

GitHub hardly ever has a Mac with Apple's processor to spare, and this machine is none. But what stops a program from starting there can be read from its files, the way macOS
reads them: Apple's processor runs nothing whose signature does not fit to the last byte, nothing made for another one, and nothing that lacks a library or the right to
translate .NET code while it runs. What it cannot tell is how the game looks and runs. For that the workflow Mac keeps asking for a machine.
"""
import hashlib
import pathlib
import plistlib
import posixpath
import re
import struct
import sys
import zipfile

ARM64 = 0x0100000C
GUIDE = pathlib.Path(__file__).parent.parent / "docs" / "guide.md"
APP = "Fixture.app/Contents/"
RIGHTS = ["allow-jit", "allow-unsigned-executable-memory", "disable-library-validation"]


def machine(code):
    """The part of a program or library for Apple's processor, or None. One file can hold the same for several processors."""
    magic = code[:4]
    if magic == b"\xca\xfe\xba\xbe":
        for i in range(struct.unpack(">I", code[4:8])[0]):
            kind, _, start, size, _ = struct.unpack(">5I", code[8 + 20 * i:28 + 20 * i])
            if kind == ARM64:
                return code[start:start + size]
        return None
    return code if magic == b"\xcf\xfa\xed\xfe" and struct.unpack("<I", code[4:8])[0] == ARM64 else None


def commands(code):
    at = 32
    for _ in range(struct.unpack("<I", code[16:20])[0]):
        kind, size = struct.unpack("<2I", code[at:at + 8])
        yield kind & 0x7FFFFFFF, code[at:at + size]
        at += size


def text(data):
    return data.split(b"\0")[0].decode()


def signature(code, sealed):
    """What is wrong with the signature of a program. sealed: what else it vouches for, by the number of its place."""
    where = [struct.unpack("<2I", c[8:16]) for kind, c in commands(code) if kind == 0x1D]
    if not where:
        return ["has no signature"], {}, 0
    start, size = where[0]
    blob, parts, books, wrong = code[start:start + size], {}, [], []
    if blob[:4] != b"\xfa\xde\x0c\xc0":
        return ["has a signature that cannot be read"], {}, 0
    for i in range(struct.unpack(">I", blob[8:12])[0]):
        slot, at = struct.unpack(">2I", blob[12 + 8 * i:20 + 8 * i])
        part = blob[at:at + struct.unpack(">I", blob[at + 4:at + 8])[0]]
        # Godot puts both lists of hashes, SHA-256 and SHA-1, in the first place.
        if part[:4] == b"\xfa\xde\x0c\x02":
            books.append(part)
        else:
            parts[slot] = part
    sealed = {**sealed, **{slot: parts[slot] for slot in (2, 5, 7) if slot in parts}}
    flags = 0
    if not any(b[37] == 2 for b in books):
        wrong.append("is not signed with SHA-256")
    for book in books:
        flags, hashes, _, special, pages, limit = struct.unpack(">6I", book[12:36])
        length, kind, _, power = book[36:40]
        digest = {1: hashlib.sha1, 2: hashlib.sha256}[kind]
        page = 1 << power
        if limit != start or pages != -(-limit // page):
            wrong.append("is not signed from beginning to end")
        for i in range(pages):
            if digest(code[i * page:min((i + 1) * page, limit)]).digest() != book[hashes + i * length:hashes + (i + 1) * length]:
                wrong.append(f"was changed after it was signed, at byte {i * page}")
                break
        for slot in range(1, special + 1):
            said = book[hashes - slot * length:hashes - (slot - 1) * length]
            if any(said) and (slot not in sealed or digest(sealed[slot]).digest() != said):
                wrong.append(f"does not fit what it was signed with, place {slot}")
        for slot in sealed:
            if slot > special or not any(book[hashes - slot * length:hashes - (slot - 1) * length]):
                wrong.append(f"does not vouch for place {slot}")
    return wrong, plistlib.loads(parts[5][8:]) if 5 in parts else {}, flags


def check(files, modes):
    """Everything that would keep the game from starting. files: the contents of the app by their path in it."""
    wrong = []
    info = plistlib.loads(files["Info.plist"])
    program, oldest = "MacOS/" + info["CFBundleExecutable"], info["LSMinimumSystemVersion"]
    seal = files["_CodeSignature/CodeResources"]

    def version(of):
        return tuple(int(n) for n in (of.split(".") + ["0"])[:2])

    promised = re.search(r"macOS (\d+) or later", GUIDE.read_text(encoding="utf-8"))[1]
    if version(oldest) != version(promised):
        wrong.append(f"the app wants macOS {oldest}, and docs/guide.md promises {promised}")
    # The seal names every file of the app but the program and itself.
    listed = plistlib.loads(seal)["files2"]
    for name in sorted(files.keys() - {program, "Info.plist", "PkgInfo", "_CodeSignature/CodeResources"} - listed.keys()):
        wrong.append(f"{name} was added after the app was signed")
    for name, said in listed.items():
        if name not in files:
            wrong.append(f"{name} was signed and is missing")
        elif (said if isinstance(said, bytes) else said["hash2"]) != hashlib.sha256(files[name]).digest():
            wrong.append(f"{name} was changed after the app was signed")
    codes = 0
    for name, data in files.items():
        if data[:4] not in (b"\xca\xfe\xba\xbe", b"\xcf\xfa\xed\xfe"):
            continue
        codes += 1
        code = machine(data)
        if code is None:
            wrong.append(f"{name} is not for Apple's processor")
            continue
        if not modes[name] & 0o100 and name == program:
            wrong.append(f"{name} may not be started")
        faults, rights, flags = signature(code, {1: files["Info.plist"], 3: seal} if name == program else {})
        wrong += [f"{name} {fault}" for fault in faults]
        # A hardened program may only do what it has asked for, and .NET translates code while it runs.
        if name == program and flags & 0x10000:
            wrong += [f"{name} lacks the right {r}" for r in RIGHTS if not rights.get("com.apple.security.cs." + r)]
        paths = [text(c[struct.unpack("<I", c[8:12])[0]:]) for kind, c in commands(code) if kind == 0x1C]
        for kind, c in commands(code):
            if kind == 0x32:
                platform, least = struct.unpack("<2I", c[8:16])
                if platform != 1 or (least >> 16, least >> 8 & 255) > version(oldest):
                    wrong.append(f"{name} is not for macOS {oldest}, or for another system")
            # 0x18: may be missing.
            if kind in (0xC, 0x1F, 0x23):
                library = text(c[struct.unpack("<I", c[8:12])[0]:])
                here = {"@loader_path": posixpath.dirname(name), "@executable_path": "MacOS"}
                tries = [p + library[6:] for p in [*paths, "@loader_path"]] if library.startswith("@rpath") else [library]
                inside = [posixpath.normpath(re.sub(r"^@\w+", lambda m: here.get(m[0], m[0]), t)) for t in tries]
                if not library.startswith(("/usr/lib/", "/System/Library/")) and not any(i in files for i in inside):
                    wrong.append(f"{name} needs {library}, which is not there")
    for name in ("libcoreclr", "libclrjit", "libhostfxr", "libhostpolicy", "libEOSSDK-Mac-Shipping"):
        if not any(f.endswith(f"/{name}.dylib") for f in files):
            wrong.append(f"{name}.dylib is missing")
    return wrong, codes, program


def main(path):
    with zipfile.ZipFile(path) as z:
        entries = [i for i in z.infolist() if i.filename.startswith(APP) and not i.is_dir()]
        files = {i.filename[len(APP):]: z.read(i) for i in entries}
        modes = {i.filename[len(APP):]: i.external_attr >> 16 for i in entries}
    wrong, codes, program = check(files, modes)
    for fault in wrong:
        print(f"FAIL {fault}")
    if wrong:
        return 1
    # A check that cannot fail proves nothing. So it has to notice each of these.
    library = next(f for f in files if f.endswith("/libcoreclr.dylib"))

    def spoilt(name, at):
        data = bytearray(files[name])
        data[at] ^= 1
        return {**files, name: bytes(data)}

    for what, bad in {
        "a changed byte in the program": spoilt(program, len(files[program]) // 2),
        "a changed byte in a library": spoilt(library, len(files[library]) // 2),
        "another Info.plist": {**files, "Info.plist": files["Info.plist"] + b"\n"},
        "a file too many": {**files, "Resources/more.txt": b""},
        "a missing library": {n: d for n, d in files.items() if n != library},
    }.items():
        if not check(bad, modes)[0]:
            print(f"FAIL {what} is not noticed")
            return 1
    print(f"PASS {codes} programs and libraries for Apple's processor, all of them signed to the last byte, with every library and right that they need; {len(files)} files are sealed")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
