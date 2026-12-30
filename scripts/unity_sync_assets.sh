#!/usr/bin/env bash
# Copies the game's assets into the Unity project (unity/Assets/Resources/{Sprites,Audio,Fonts}).
# The copies are git-ignored: edit assets/, never the copies. rsync keeps file times, so Unity only reimports
# what changed, and it leaves the .meta files Unity writes next to each copy. These three folders belong to the
# sync (--delete removes anything else): write generated assets, such as SDF fonts, somewhere else.
# Usage: scripts/unity_sync_assets.sh [head]
set -euo pipefail
cd "$(dirname "$0")/.."
copy() { mkdir -p "$2" && rsync -a --delete --exclude='*.meta' "${@:3}" "$1/" "$2/"; }
# Unity ships only the playable characters, Hakuen (h01), Fuyuri (h02) and Shiden (h03): hide the others so --delete drops them
copy assets/sprites unity/Assets/Resources/Sprites --filter='H *p0[2378]_*'
copy assets/audio unity/Assets/Resources/Audio
copy assets/fonts unity/Assets/Resources/Fonts
# head (zip releases): the checkout is shared with other sessions, so an asset left modified or new there is put
# back to its committed state in the copies: the release ships the commit, not someone's work in progress.
if [ "${1:-}" = head ]; then
  { git diff --name-only HEAD -- assets/sprites assets/audio assets/fonts; git ls-files --others --exclude-standard assets/sprites assets/audio assets/fonts; } |
  while read -r f; do
    dst=unity/Assets/Resources/$(echo "${f#assets/}" | sed 's/^sprites/Sprites/; s/^audio/Audio/; s/^fonts/Fonts/')
    case "$f" in *p0[2378]_*) continue ;; esac
    if git cat-file -e "HEAD:$f" 2>/dev/null; then git show "HEAD:$f" > "$dst"; else rm -f "$dst"; fi
    echo "sync head: $f"
  done
fi
