#!/usr/bin/env bash
# Puts the .NET SDK and every NuGet package a game needs beside a published editor, so the editor can build games
# on a machine where .NET is not installed (and without internet).
#
#   scripts/bundle-sdk.sh <rid of the editor> <published editor folder>
#
# Adds <editor>/sdk (the SDK, with its runtime) and <editor>/packages (the NuGet cache). The packages are filled by
# publishing the generated game for every platform the Build window offers, so nothing is downloaded at build time.
# Native AOT is not bundled: it needs a C++ toolchain on the machine anyway.
set -euo pipefail

rid=${1:?usage: bundle-sdk.sh <rid> <editor folder>}
editor=$(cd "${2:?usage: bundle-sdk.sh <rid> <editor folder>}" && pwd)
here=$(cd "$(dirname "$0")/.." && pwd)
SDK_VERSION=8.0.414
TARGETS=(win-x64 linux-x64 osx-arm64 osx-x64)   # GameBuilder.Platforms

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# 1. The SDK (the same archive the official installers use)
if [[ $rid == win-x64 ]]; then ext=zip; else ext=tar.gz; fi
echo "Downloading the .NET SDK $SDK_VERSION for $rid"
curl -sSfL --retry 4 -o "$work/sdk.$ext" \
    "https://builds.dotnet.microsoft.com/dotnet/Sdk/$SDK_VERSION/dotnet-sdk-$SDK_VERSION-$rid.$ext"
mkdir -p "$editor/sdk"
if [[ $ext == zip ]]; then
    7z x -y -o"$editor/sdk" "$work/sdk.zip" > /dev/null
else
    tar -xzf "$work/sdk.tar.gz" -C "$editor/sdk"
fi
dotnet=$editor/sdk/dotnet
[[ $rid == win-x64 ]] && dotnet=$dotnet.exe
[[ -f $dotnet ]] || { echo "::error::No dotnet in $editor/sdk after unpacking the SDK"; exit 1; }
"$dotnet" --list-sdks

# 2. The NuGet packages: publish the generated game for every platform, into a cache kept with the editor
export DOTNET_ROOT="$editor/sdk"
export DOTNET_MULTILEVEL_LOOKUP=0 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export NUGET_PACKAGES="$editor/packages"
for target in "${TARGETS[@]}"; do
    echo "Filling the package cache for $target"
    "$dotnet" publish "$here/SolciteEngine/Generated/GeneratedGame/GeneratedGame.csproj" \
        -c Release -r "$target" -o "$work/game-$target" --nologo -v minimal
done

# 3. Report what was bundled
[[ -d $editor/packages ]] || { echo "::error::No package cache was made"; exit 1; }
du -sh "$editor/sdk" "$editor/packages"
