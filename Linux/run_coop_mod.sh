#!/bin/sh
# Starts Patrick's Parabox (native Linux build) with BepInEx, so the co-op mod is loaded.
#
# Put this file into the game folder (next to "Patrick's Parabox.x86_64" and run_bepinex.sh)
# and set the Steam launch option to:
#     ./run_coop_mod.sh %command%
#
# Why not BepInEx's own run_bepinex.sh? Used as a Steam launch option it loads BepInEx into
# Steam's whole launch chain (Steam Linux Runtime container); on some systems the game then
# closes a few seconds after it started. This script only swaps the game file in Steam's
# command for itself (--game) and loads BepInEx right before the game starts.
GAME="Patrick's Parabox.x86_64"
G="$(cd "$(dirname "$0")" && pwd)"

if [ "$1" = "--game" ]; then
  shift
  export DOORSTOP_ENABLED=1
  export DOORSTOP_TARGET_ASSEMBLY="$G/BepInEx/core/BepInEx.Preloader.dll"
  export DOORSTOP_IGNORE_DISABLED_ENV=0
  export LD_LIBRARY_PATH="$G${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
  export LD_PRELOAD="libdoorstop.so${LD_PRELOAD:+:$LD_PRELOAD}"
  exec "$G/$GAME" "$@"
fi

# newer glibc refuses the executable stack of the game's sound library (fmod)
[ -n "$GLIBC_TUNABLES" ] || export GLIBC_TUNABLES=glibc.rtld.execstack=2

# started without Steam's command (e.g. from a terminal): start the game directly
if [ $# -eq 0 ]; then exec "$G/run_coop_mod.sh" --game; fi

n=$#
for a in "$@"; do
  case "$a" in
    *"$GAME") set -- "$@" "$G/run_coop_mod.sh" --game ;;
    *) set -- "$@" "$a" ;;
  esac
done
shift "$n"
exec "$@"
