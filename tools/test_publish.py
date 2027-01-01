"""Tests publish.py against a fake gh in a temporary repository, and that the workflows pin what they use. Nothing here can reach GitHub."""
import io
import json
import os
import pathlib
import re
import stat
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile

import known

HERE = pathlib.Path(__file__).resolve().parent
WINDOWS, MAC, LINUX = (f"Scores-0.9.1-{k}" for k in ("windows.zip", "macos.zip", "linux.tar.gz"))
PAPERS = ["README.txt", "CREDITS.txt", "licences/Godot.txt", "licences/dotNET.txt"]
NOTES = "## What is new\n## Never tried\n- a match over Epic\n## Known limits\n"

# Serves what publish.py asks for from files in $FAKE and records everything that would change GitHub.
GH = r'''
import json, os, pathlib, sys
fake, a = pathlib.Path(os.environ["FAKE"]), sys.argv[1:]
done, files = fake / "released", fake / "files"
if a[:2] == ["release", "create"]:
    assert a[a.index("-R") + 1] == "me/public"
    (fake / "arguments.json").write_text(json.dumps(a))
    for f in a:
        if "Scores-" in f or f.endswith("SUMS.txt"): (done / pathlib.Path(f).name).write_bytes(pathlib.Path(f).read_bytes())
elif "PUT" in a:
    body = json.load(sys.stdin)
    if body.get("sha") == "0" * 40: sys.exit("gh: " + (fake / "write.txt").read_text())
    (files / a[3].split("/")[-1]).write_text(json.dumps(body))
elif a[1:] == ["repos/me/public"]: print((fake / "about.json").read_text())
elif a[1:] == ["repos/me/public/commits?per_page=1"]: sys.exit((fake / "empty.txt").read_text() if (fake / "empty.txt").exists() else 0)
elif "/contents/" in a[1]: sys.exit(1)
elif "/matching-refs/" in a[1]: print((fake / "tags.json").read_text())
elif "/releases/tags/" in a[1]:
    print(json.dumps({"html_url": "fake", "assets": [{"name": f.name, "browser_download_url": f.as_uri()} for f in done.iterdir()]}))
else: sys.exit("unexpected call " + " ".join(a))
'''


def pack(file, names):
    if file.suffix == ".zip":
        with zipfile.ZipFile(file, "w") as z:
            for name in names:
                z.writestr("Scores/" + name, name)
    else:
        with tarfile.open(file, "w:gz") as t:
            for name in names:
                info = tarfile.TarInfo("Scores/" + name)
                info.size = len(name)
                t.addfile(info, io.BytesIO(name.encode()))


class Publish(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.repo, self.fake = (pathlib.Path(temp.name) / n for n in ("repo", "fake"))
        self.packages = self.repo / "build" / "packages"
        for d in (self.repo / "godot", self.repo / "releases", self.repo / "docs", self.packages, self.fake / "released", self.fake / "files", self.fake / "bin"):
            d.mkdir(parents=True)
        gh = self.fake / "bin" / "gh"
        gh.write_text(f"#!{sys.executable}\n{GH}")
        gh.chmod(gh.stat().st_mode | stat.S_IXUSR)
        (self.fake / "tags.json").write_text("[]")
        (self.fake / "about.json").write_text('{"private": false}')
        (self.fake / "write.txt").write_text("README.md does not match (HTTP 409)")
        self.env = dict(os.environ, FAKE=str(self.fake), RELEASES_REPO="me/public", PATH=f"{gh.parent}{os.pathsep}{os.environ['PATH']}")
        for name, text in {".gitignore": "build/", "godot/project.godot": 'config/version="0.9.1"\n', "releases/v0.9.1.md": NOTES, "releases/README.md": "hello",
                           "docs/match.jpg": "picture", "CREDITS.txt": "thanks"}.items():
            (self.repo / name).write_text(text)
        pack(self.packages / WINDOWS, ["Scores.exe", "Scores.pck", "data/EOSSDK-Win64-Shipping.dll", *PAPERS])
        pack(self.packages / MAC, ["Info.plist", "Scores.pck", "data/libEOSSDK-Mac-Shipping.dylib", *PAPERS])
        pack(self.packages / LINUX, ["Scores.x86_64", "Scores.pck", "data/libEOSSDK-Linux-Shipping.so", *PAPERS])
        self.git("init", "-q")
        self.target = self.commit()

    def git(self, *args):
        return subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@example.com", "-c", "commit.gpgsign=false", *args],
                              cwd=self.repo, check=True, capture_output=True, text=True).stdout.strip()

    def commit(self):
        self.git("add", "-A")
        self.git("commit", "-qm", "x")
        return self.git("rev-parse", "HEAD")

    def tool(self, *args, error=None):
        r = subprocess.run([sys.executable, str(HERE / "publish.py"), self.target, *args], cwd=self.repo, env=self.env, capture_output=True, text=True)
        if error is None:
            self.assertEqual(r.returncode, 0, r.stderr)
        else:
            self.assertNotEqual(r.returncode, 0, "should have been refused")
            self.assertIn(error, r.stderr)
            self.assertEqual(self.released(), set())
        return r.stdout

    def released(self):
        return {f.name for f in (self.fake / "released").iterdir()}

    def test_checking_publishes_nothing(self):
        self.assertIn("Nothing was published", self.tool())
        self.assertEqual(self.released(), set())
        self.assertEqual(list((self.fake / "files").iterdir()), [])

    def test_publishes_the_tested_packages_as_the_latest_release_with_their_digests(self):
        self.assertEqual(self.tool("--publish").count("PASS anybody can download"), 3)
        self.assertEqual(self.released(), {WINDOWS, MAC, LINUX, "SHA256SUMS.txt"})
        for name in (WINDOWS, MAC, LINUX):
            self.assertEqual((self.fake / "released" / name).read_bytes(), (self.packages / name).read_bytes())
            self.assertIn(name, (self.fake / "released" / "SHA256SUMS.txt").read_text())
        arguments = json.loads((self.fake / "arguments.json").read_text())
        self.assertNotIn("--prerelease", arguments)
        self.assertIn("--latest", arguments)
        self.assertIn("Scores 0.9.1", arguments)
        self.assertEqual({f.name for f in (self.fake / "files").iterdir()}, {"README.md", "match.jpg", "CREDITS.txt"})

    def test_beside_the_source_it_leaves_the_front_page(self):
        self.env["GITHUB_REPOSITORY"] = "me/public"
        self.assertEqual(self.tool("--publish").count("PASS anybody can download"), 3)
        self.assertEqual(list((self.fake / "files").iterdir()), [])
        arguments = json.loads((self.fake / "arguments.json").read_text())
        self.assertEqual(arguments[arguments.index("--target") + 1], self.target)
        self.assertIn(f"Built from commit {self.target}", pathlib.Path(arguments[arguments.index("--notes-file") + 1]).read_text())

    def test_wants_a_match_over_epic_or_a_word_that_there_was_none(self):
        (self.repo / "releases/v0.9.1.md").write_text("## What is new\n- Epic\n## Never tried\n- a real Mac\n## Known limits\n- Epic\n")
        self.commit()
        self.tool("--publish", error="no run of Epic has played these packages")
        self.env["ONLINE"] = ""
        self.tool("--publish", error="no run of Epic has played these packages")
        self.env["ONLINE"] = "1"
        self.tool()

    def test_refuses_a_token_that_cannot_write_and_a_repository_that_is_not_ready(self):
        (self.fake / "write.txt").write_text("Resource not accessible by personal access token (HTTP 403)")
        self.tool("--publish", error="the token cannot write")
        (self.fake / "empty.txt").write_text("Git Repository is empty. (HTTP 409)")
        self.tool("--publish", error="no commit yet")
        (self.fake / "about.json").write_text('{"private": true}')
        self.tool("--publish", error="private")

    def test_refuses_a_game_that_changed_after_the_tested_build(self):
        (self.repo / "releases/v0.9.1.md").write_text(NOTES + "more")
        self.commit()
        self.tool()
        for file in ("docs/engineering.md", "AGENTS.md"):
            (self.repo / file).write_text("x")
        self.commit()
        self.tool()
        (self.repo / "docs/guide.md").write_text("x")
        (self.repo / "godot/New.cs").write_text("x")
        self.commit()
        self.tool("--publish", error="changed since the tested build: docs/guide.md, godot/New.cs")

    def test_refuses_a_package_without_online_play_or_licences(self):
        pack(self.packages / MAC, ["Info.plist", "Scores.pck", "licences/Godot.txt"])
        self.tool("--publish", error=f"{MAC} lacks libEOSSDK-Mac-Shipping.dylib, README.txt, CREDITS.txt, dotNET.txt")

    def test_refuses_missing_packages_unfinished_notes_and_a_version_that_is_out(self):
        (self.fake / "tags.json").write_text('[{"ref": "refs/tags/v0.9.1"}]')
        self.tool("--publish", error="v0.9.1 is published already")
        (self.packages / LINUX).rename(self.packages / "other")
        self.tool("--publish", error="expected")
        (self.repo / "releases/v0.9.1.md").write_text("## What is new\n")
        self.tool("--publish", error="has no section '## Never tried'")


class Workflows(unittest.TestCase):
    FILES = sorted((HERE.parent / ".github").glob("*/**/*.yml"))

    def test_let_every_failure_show(self):
        """bash -e ignores a command that fails on the left of && or ||, and does not look inside a pipe without pipefail, which "shell: bash" sets."""
        for file in self.FILES:
            text = file.read_text()
            for line in text.splitlines():
                self.assertNotRegex(line, r"export \w+=\$\(", f"{file.name}: export hides the failure of the command")
                self.assertNotRegex(line, r"continue-on-error|\|\| *(true|:|echo)|&& *echo|set \+e", file.name)
                if file.name != "action.yml" and re.search(r"\b(tar|openssl|godot|dotnet|python3|curl)\b[^|]*\|(?!\|)", line):
                    self.assertRegex(text, r"(?m)^defaults:\n  run:\n    shell: bash$", f"{file.name}: {line.strip()}")

    def test_pin_what_comes_from_outside(self):
        """A tag can be moved to other code, a commit or a digest cannot."""
        self.assertTrue(self.FILES)
        for file in self.FILES:
            for source, name in re.findall(r"^[ -]*(uses|container|image): +(?!\./)(\S.*)$", file.read_text(), re.M):
                self.assertRegex(name, r"^\S+@[0-9a-f]{40} # v\d+$" if source == "uses" else r"^\S+@sha256:[0-9a-f]{64}$", file.name)

    def test_run_every_scenario(self):
        """The scenarios are shared out among several machines by name."""
        there = re.search(r"Action\[\] all = \[(.*?)\]", (HERE.parent / "godot/Checks/Scenarios.cs").read_text("utf-8"), re.S)[1].replace(",", " ").split()
        parts = re.search(r"        part:\n((?:          - .+\n)+)", (HERE.parent / ".github/workflows/build.yml").read_text())[1].replace("- ", " ").split()
        self.assertEqual(sorted(there), sorted(parts))


class Known(unittest.TestCase):
    """Only what tools/known.txt names may fail, only with the message it names, and only in a check that came to its end."""
    OLD, NEW = "  FAIL he walks on air\n", "  FAIL the ball is round\n"
    # As xunit says it by itself and under "dotnet test".
    ALONE = "    FootballSim.Tests.Passes.Arrive(kind: \"loft\") [FAIL]\n      {}\n      Stack Trace:\n        x.cs(1,0): at X\nTotal: 9, Errors: 0, Failed: 1, Skipped: 0\n"
    UNDER = "\x1b[31mfailed\x1b[m FootballSim.Tests.Passes.Arrive(kind: \"loft\") \x1b[90m(1m 2s 3ms)\x1b[m\n  from /x/FootballSim.Tests.dll (net11.0|x64)\n  {}\n    at X\n  failed: 1\n"

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.addCleanup(setattr, known, "LIST", known.LIST)
        known.LIST = pathlib.Path(temp.name) / "known.txt"
        known.LIST.write_text("he walks on air # legs\nSit: at most \\d cm deep # bench\nPasses\\.Arrive\\(kind: \"loft\"\\) => kept: 8\\d has to be above 90 # lobs\n")

    def test_listed_failures_are_told_from_new_ones(self):
        listed, new = known.judge(self.OLD + self.NEW + "SCENARIOS FAILED (2)\n")
        self.assertEqual((len(listed), new), (1, ["the ball is round"]))
        self.assertEqual(known.judge(self.OLD + "SCENARIOS FAILED (1)\n")[1], [])
        for form in (self.ALONE, self.UNDER):
            self.assertEqual(known.judge(form.format("kept: 85 has to be above 90"))[1], [])
            self.assertEqual(known.judge(form.format("kept: 85 has to be above 90").replace("Arrive", "Leave"))[1], ['Passes.Leave(kind: "loft"): kept: 85 has to be above 90'])

    def test_what_broke_off_or_got_worse_is_no_known_failure(self):
        known.LIST.write_text(known.LIST.read_text() + "joints are soft => 1\\d snaps # knees\n")
        self.assertEqual([len(k) for k in known.judge("  FAIL joints are soft => 12 snaps\nSCENARIOS FAILED (1)\n")], [1, 0])
        self.assertEqual([len(k) for k in known.judge("  FAIL joints are soft => 22 snaps\nSCENARIOS FAILED (1)\n")], [0, 1])
        self.assertIsNone(known.judge(self.OLD))
        self.assertIsNone(known.judge(self.OLD + "SCENARIOS FAILED (2)\n"))
        self.assertIsNone(known.judge(self.OLD + "Unhandled exception\nSCENARIOS FAILED (1)\n"))
        self.assertEqual(len(known.judge("  FAIL Sit: at most 31 cm deep\nSCENARIOS FAILED (1)\n")[1]), 1)
        for form in (self.ALONE, self.UNDER):
            self.assertEqual(known.judge(form.format("kept: 61 has to be above 90"))[1], ['Passes.Arrive(kind: "loft"): kept: 61 has to be above 90'])
            listed, new = known.judge(form.format("kept: 85 has to be above 90 | fast: 4 has to be below 3"))
            self.assertEqual((len(listed), new), (1, ['Passes.Arrive(kind: "loft"): fast: 4 has to be below 3']))

    def test_what_is_mended_is_named(self):
        self.assertEqual(known.mended("  ok   he walks on air\n"), ["he walks on air"])
        self.assertEqual(known.mended(self.OLD + "SCENARIOS FAILED (1)\n"), [])
        self.assertEqual(len(known.mended('passed FootballSim.Tests.Passes.Arrive(kind: "loft") (3ms)\n')), 1)
        self.assertEqual(len(known.mended("Total: 9, Errors: 0, Failed: 0\n", ran="Passes")), 1)
        self.assertEqual(known.mended(self.ALONE.format("kept: 85 has to be above 90"), ran="Passes"), [])
        self.assertEqual(known.mended(self.ALONE.format("kept: 61 has to be above 90"), ran="Passes"), [])


if __name__ == "__main__":
    unittest.main()
