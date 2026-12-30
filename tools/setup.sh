#!/bin/bash
# Makes a bare Ubuntu machine ready to build, test and draw the game: .NET, Godot, a software graphics driver and a virtual screen.
# Some five minutes the first time, four of them Godot reading the pictures and models, and nothing after that. Run it as root:
#
#     bash tools/setup.sh
#
# The cloud machines cannot reach Microsoft's download server, so .NET comes out of Microsoft's own container image. Every file is checked by its hash.
set -euo pipefail
cd "$(dirname "$0")/.."

# The layers of mcr.microsoft.com/dotnet/sdk:11.0.101-resolute-amd64 that hold the runtime and the SDK. The version is that of global.json.
sdk=11.0.101
layers=(40ab1bb5fa981c351f0d1767bc405cbf1becfdf6a9f3f31de89de21a52fbd2fd e92f0c2792762fcca8e3243d9e56df897c6c2d1b185cba5af2d8f82cb3a86464)
godot=Godot_v4.8-stable_mono_linux_x86_64
godot_sha512=1f1c74707951bb597000bdeaabf5b2ce3df30db558abb5c6a8acd626893bd2cce17b53bca544e1f5ef7431e24670195220e77c236cf4c6eb84e07b0dd337ca6c

if ! dotnet --list-sdks 2>/dev/null | grep -q "^$sdk"; then
    mkdir -p /opt/dotnet
    for layer in "${layers[@]}"; do
        curl -fsSL --retry 3 "https://mcr.microsoft.com/v2/dotnet/sdk/blobs/sha256:$layer" -o /tmp/layer.tgz
        echo "$layer  /tmp/layer.tgz" | sha256sum -c --quiet
        tar xzf /tmp/layer.tgz -C /opt/dotnet --strip-components=3 --wildcards 'usr/share/dotnet/*'
    done
    rm /tmp/layer.tgz
    ln -sf /opt/dotnet/dotnet /usr/local/bin/dotnet
    # Where programs that are started without "dotnet" look for it.
    mkdir -p /etc/dotnet && echo /opt/dotnet > /etc/dotnet/install_location
fi

if ! command -v godot >/dev/null; then
    curl -fsSL --retry 3 "https://github.com/godotengine/godot/releases/download/4.8-stable/$godot.zip" -o /tmp/godot.zip
    echo "$godot_sha512  /tmp/godot.zip" | sha512sum -c --quiet
    mkdir -p /opt/godot
    python3 -m zipfile -e /tmp/godot.zip /opt/godot
    rm /tmp/godot.zip
    chmod +x /opt/godot/$godot/Godot_v4.8-stable_mono_linux.x86_64
    ln -sf /opt/godot/$godot/Godot_v4.8-stable_mono_linux.x86_64 /usr/local/bin/godot
fi

if ! command -v xvfb-run >/dev/null || [ ! -e /usr/share/vulkan/icd.d/lvp_icd.json ] && [ ! -e /usr/share/vulkan/icd.d/lvp_icd.x86_64.json ]; then
    apt-get update -qq || true
    DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends \
        xvfb xauth mesa-vulkan-drivers libvulkan1 libx11-6 libxcursor1 libxinerama1 libxrandr2 libxi6 libxext6 libgl1 libfontconfig1 libasound2t64 >/dev/null
fi

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 GODOT_SILENCE_ROOT_WARNING=1
dotnet build godot/Fixture.csproj -v q
[ -d godot/.godot/imported ] || godot --headless --path godot --import >/dev/null 2>&1
echo "Ready: dotnet $(dotnet --version), godot $(godot --version 2>/dev/null | tail -1)"
