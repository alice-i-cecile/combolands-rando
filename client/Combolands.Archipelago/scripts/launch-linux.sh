#!/bin/bash
# Launch Combolands under Proton with BepInEx 5's Doorstop injection enabled.
#
# Two things make this necessary on Linux:
#
#   1. WINEDLLOVERRIDES="winhttp=n,b" — Doorstop injects by shadowing winhttp.dll. Without the
#      override, Proton uses its own winhttp and BepInEx never loads. The game starts normally and
#      BepInEx/LogOutput.log is simply never created, which is a confusing way to fail.
#
#   2. Steam Linux Runtime 4 — "Proton - Experimental" requires GLIBC 2.38. On hosts with an older
#      glibc (Ubuntu 22.04 ships 2.35) running proton directly fails with
#      "wine: could not load ntdll.so: ... version `GLIBC_2.38' not found".
#      Steam normally hides this by wrapping the game in the sniper runtime; when launching by hand
#      we have to go through that runtime's entry point ourselves.
#
# Usage:  ./launch-linux.sh [extra Combolands args]
set -u

GAME_DIR="${COMBO_LANDS_DIR:-$HOME/.steam/steam/steamapps/common/Combolands}"
RUNTIME="${STEAM_LINUX_RUNTIME:-$HOME/.steam/steam/steamapps/common/SteamLinuxRuntime_4/_v2-entry-point}"
PROTON="${PROTON_PATH:-$HOME/.local/share/Steam/steamapps/common/Proton - Experimental/proton}"
COMPAT_DATA="${STEAM_COMPAT_DATA_PATH:-$HOME/.steam/steam/steamapps/compatdata/4075620}"

for path in "$GAME_DIR/Combolands.exe" "$RUNTIME" "$PROTON"; do
    if [ ! -e "$path" ]; then
        echo "error: not found: $path" >&2
        echo "Override with COMBO_LANDS_DIR / STEAM_LINUX_RUNTIME / PROTON_PATH." >&2
        exit 1
    fi
done

if [ ! -f "$GAME_DIR/winhttp.dll" ]; then
    echo "warning: $GAME_DIR/winhttp.dll missing — BepInEx is not installed, so no mods will load." >&2
fi

export STEAM_COMPAT_CLIENT_INSTALL_PATH="${STEAM_COMPAT_CLIENT_INSTALL_PATH:-$HOME/.local/share/Steam}"
export STEAM_COMPAT_DATA_PATH="$COMPAT_DATA"
export SteamAppId=4075620
export SteamGameId=4075620
export WINEDLLOVERRIDES="winhttp=n,b"

cd "$GAME_DIR" || exit 1
exec "$RUNTIME" --verb=waitforexitandrun -- "$PROTON" waitforexitandrun ./Combolands.exe "$@"
