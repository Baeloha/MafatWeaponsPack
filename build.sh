#!/usr/bin/env bash
# Build both DLLs, run the core tests, pack dist/MafatWeaponsPack.zip and print its sha256 (for a NOMNOM manifest).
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
rm -f dist/*.pdb dist/*.deps.json
"$DOTNET" test PackCore.Tests --nologo -v quiet
rm -rf dist/pack dist/MafatWeaponsPack.zip
mkdir -p "dist/pack/Cub C7"
cp dist/MafatWeaponsPack.dll dist/pack/
cp dist/cub/CubC7.dll CubC7/README.md "dist/pack/Cub C7/"
(cd dist/pack && zip -qrX ../MafatWeaponsPack.zip MafatWeaponsPack.dll "Cub C7")
echo "dist/MafatWeaponsPack.zip  sha256:$(shasum -a 256 dist/MafatWeaponsPack.zip | cut -d' ' -f1)"
