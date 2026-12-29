#!/bin/sh
# Shiden's walks from skel/walk_*.json: 2 seeds for each guard, 3 generations each. Never submits twice.
cd "$(dirname "$0")/.." || exit 1
LOOK="an adult man with short messy spiky lavender-white hair, two curved violet horns, violet eyes, a short white hooded jacket with short wide sleeves, black and gold shoulder patches, violet lining and gold studs, a long white and violet cloth tail hanging behind it, a violet crop top, a bare stomach, a violet belt with a gold buckle and hanging violet straps, baggy dark violet-grey cargo trousers with side pockets, big black, violet and white boots"
walk() {  # clip, base, skeletons, hands
    for s in 1 5; do
        python3 ../tools/pxcli.py skel "h03/$1_a$s" --src "base/h03_${2}256.png" --keys "h03/skel/$3.json" --action walk \
            --direction south-east --seed $s --desc "$LOOK, $4" --no-wait
    done
}
walk walk guard walk "black and violet fingerless gloves"
walk w0_walk w0two walk_w0 "a big mechanical power gauntlet with violet plates and gold rings on each hand and forearm"
walk w1_walk w1 walk_w1 "a big arm cannon with violet plates and a round gold muzzle on his near forearm, held from below by his other hand"
for j in walk w0_walk w1_walk; do for s in 1 5; do python3 ../tools/pxcli.py wait "h03/${j}_a$s"; done; done
