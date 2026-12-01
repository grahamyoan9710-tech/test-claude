#!/usr/bin/env bash
# Copies the game's assets into the Unity project (unity/Assets/Resources/{Sprites,Audio}, unity/Assets/Fonts).
# The copies are git-ignored: edit assets/, never the copies. rsync keeps file times, so Unity only reimports
# what changed, and it leaves the .meta files Unity writes next to each copy. These three folders belong to the
# sync (--delete removes anything else): write generated assets, such as SDF fonts, somewhere else.
# Usage: scripts/unity_sync_assets.sh
set -euo pipefail
cd "$(dirname "$0")/.."
copy() { mkdir -p "$2" && rsync -a --delete --exclude='*.meta' "${@:3}" "$1/" "$2/"; }
# Unity ships only the 2 playable characters, Hakuen (h01) and p02 (yoyo, 1 Dec 2026): hide the others so --delete drops them
copy assets/sprites unity/Assets/Resources/Sprites --filter='H *p0[378]_*'
copy assets/audio unity/Assets/Resources/Audio
copy assets/fonts unity/Assets/Fonts
