#!/bin/sh
# Fuyuri's bare-hand and glaive ultimates: ten runs of 14 drawings, 3 generations each. A run already sent is not sent again.
cd "$(dirname "$0")/../.." || exit 1
desc=$(python3 -c "import json; print(json.load(open('pxa/h02/skillc_a1/job.json'))['args']['description'])")
for seed in 1 5; do
    for move in spirita spiritb moona moonb ultfix; do
        python3 tools/pxcli.py skel pxa/h02/${move}_a$((seed / 5 + 1)) --src pxa/base/h02_guard256.png --desc "$desc" \
            --keys pxa/h02/skel/$move.json --direction south-east --seed $seed || exit 1
    done
done
