#!/usr/bin/env bash
# Build the release DLL into dist/, run the core tests, and print the DLL's sha256 (for a NOMNOM manifest).
#   ./build.sh                      # uses ../nuclear-planner/raw/game (a copy of the game files)
#   GAME_DIR="/path/to/Nuclear Option" ./build.sh
set -euo pipefail
cd "$(dirname "$0")"
DOTNET="$(command -v dotnet || echo "$HOME/.dotnet/dotnet")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
ARGS=(-c Release -o dist --nologo -v quiet)
if [ -n "${GAME_DIR:-}" ]; then ARGS+=("-p:GameDir=$GAME_DIR"); fi
"$DOTNET" build Mafat/MafatWeaponsPack.csproj "${ARGS[@]}"
rm -f dist/*.pdb dist/*.deps.json
"$DOTNET" test PackCore.Tests --nologo -v quiet
echo "dist/MafatWeaponsPack.dll  sha256:$(shasum -a 256 dist/MafatWeaponsPack.dll | cut -d' ' -f1)"
