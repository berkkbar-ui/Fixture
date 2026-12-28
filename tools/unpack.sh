#!/usr/bin/env bash
# Opens packages.sealed, which the workflow Build made, unpacks the game for this system as a player would, and prints the path of its program.
set -euo pipefail
mkdir -p build/packages build/try
openssl enc -d -aes-256-cbc -pbkdf2 -pass env:EOS_SDK_TOKEN -in packages.sealed | tar x -C build/packages
case "$(uname -s)" in
  Linux) tar xzf build/packages/*-linux.tar.gz -C build/try; game="build/try/Fixture/Fixture.x86_64" ;;
  Darwin) ditto -x -k build/packages/*-macos.zip build/try; game="build/try/Fixture.app/Contents/MacOS/Fixture" ;;
  # The runner has no unzip, but the tar of Windows itself opens zip files.
  *) "$SYSTEMROOT/System32/tar.exe" -xf build/packages/*-windows.zip -C build/try; game="build/try/Fixture/Fixture.exe" ;;
esac
test -x "$game"
echo "$PWD/$game"
