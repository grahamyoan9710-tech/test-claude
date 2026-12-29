#!/bin/sh
# Shiden's bare-hand moves from skel/<move>.json: sh moves.sh MOVE:ACTION ...   2 seeds each, 3 generations a seed. Never submits twice.
cd "$(dirname "$0")/.." || exit 1
LOOK="an adult man with short messy spiky lavender-white hair, two curved violet horns, violet eyes, a short white hooded jacket with short wide sleeves, black and gold shoulder patches, violet lining and gold studs, a long white and violet cloth tail hanging behind it, a violet crop top, a bare stomach, a violet belt with a gold buckle and hanging violet straps, baggy dark violet-grey cargo trousers with side pockets, black and violet fingerless gloves, both hands closed in fists, big black, violet and white boots"
for m in "$@"; do for s in 1 5; do
    python3 ../tools/pxcli.py skel "h03/${m%%:*}_a$s" --src base/h03_guard256.png --keys "h03/skel/${m%%:*}.json" --action "${m#*:}" \
        --direction south-east --seed $s --desc "$LOOK" --no-wait
done; done
for m in "$@"; do for s in 1 5; do python3 ../tools/pxcli.py wait "h03/${m%%:*}_a$s"; done; done
