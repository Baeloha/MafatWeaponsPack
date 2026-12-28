#!/usr/bin/env bash
# Build the DLLs, run the core tests, pack dist/MafatWeaponsPack.zip and print its sha256 (for a NOMNOM manifest).
#   ./build.sh                      # uses ../nuclear-planner/raw/game (a copy of the game files)
#   GAME_DIR="/path/to/Nuclear Option" ./build.sh
set -euo pipefail
cd "$(dirname "$0")"
DOTNET="$(command -v dotnet || echo "$HOME/.dotnet/dotnet")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
ARGS=(-c Release --nologo -v quiet)
if [ -n "${GAME_DIR:-}" ]; then ARGS+=("-p:GameDir=$GAME_DIR"); fi
"$DOTNET" build Mafat/MafatWeaponsPack.csproj -o dist "${ARGS[@]}"
"$DOTNET" build CubC7/CubC7.csproj -o "dist/cub" "${ARGS[@]}"
"$DOTNET" build LionL1/LionL1.csproj -o "dist/lion" "${ARGS[@]}"
rm -f dist/*.pdb dist/*.deps.json
"$DOTNET" test PackCore.Tests --nologo -v quiet
rm -rf dist/pack dist/MafatWeaponsPack.zip
# The zip opens to one folder, which goes into BepInEx/plugins as it is.
mkdir -p "dist/pack/Mafat Pack/Cub C7"
cp dist/MafatWeaponsPack.dll "dist/pack/Mafat Pack/"
cp dist/cub/CubC7.dll CubC7/README.md "dist/pack/Mafat Pack/Cub C7/"
mkdir -p "dist/pack/Mafat Pack/Lion L1"
cp dist/lion/LionL1.dll LionL1/README.md "dist/pack/Mafat Pack/Lion L1/"
(cd dist/pack && zip -qrX ../MafatWeaponsPack.zip "Mafat Pack")
echo "dist/MafatWeaponsPack.zip  sha256:$(shasum -a 256 dist/MafatWeaponsPack.zip | cut -d' ' -f1)"
