#!/bin/sh
# Shiden's moves from skel/<move>.json: sh moves.sh MOVE ...   (a w0_ move wears the two gauntlets, a w1_ move the arm cannon)
# 2 seeds each, 3 generations a seed, 4 moves at a time. Never submits twice: run it again to go on after a stop.
cd "$(dirname "$0")/.." || exit 1
LOOK="an adult man with short messy spiky lavender-white hair, two curved violet horns, violet eyes, a short white hooded jacket with short wide sleeves, black and gold shoulder patches, violet lining and gold studs, a long white and violet cloth tail hanging behind it, a violet crop top, a bare stomach, a violet belt with a gold buckle and hanging violet straps, baggy dark violet-grey cargo trousers with side pockets, big black, violet and white boots"
action() {
    case "${1#w[01]_}" in
        run) echo "running fast, leaning forward" ;;      air) echo "jumping, falling and landing" ;;
        ward) echo "boxing guard and leaning back to dodge" ;;  glide) echo "ducking low and weaving forward" ;;
        pain) echo "hit hard, staggering back" ;;         down) echo "falling on his back, lying down, getting up" ;;
        hang) echo "hanging by one hand and climbing up" ;; throw*) echo "grabbing and throwing an opponent" ;;
        win) echo "victory pose, raising one fist" ;;     skilla|dsmash|skilld) echo "punching the ground" ;;
        utilt|usmash|uair|skillc|jab3) echo "uppercut punch" ;; nair) echo "jumping and spreading both fists" ;;
        fair|dair) echo "jumping and punching downward" ;; bair) echo "jumping and swinging a fist backward" ;;
        dtilt) echo "crouching and punching low" ;;       dashattack) echo "flying forward punch" ;;
        slam) echo "leaping uppercut, then diving and smashing both fists on the ground" ;;
        storm) echo "aiming a heavy arm cannon at the sky, then swinging it down and firing forward" ;;
        shot|aim|airaim) echo "aiming a heavy arm cannon and stepping back" ;; side) echo "flying forward punch with his free hand" ;;
        *) echo "heavy boxing punch" ;;
    esac
}
send() {
    case "$1" in
        w0_*) base=w0two; hands="a big mechanical power gauntlet with violet plates and gold rings on each hand and forearm, closed in fists" ;;
        w1_*) base=w1; hands="a big arm cannon with violet plates and a round gold muzzle on his near forearm, a black fingerless glove on his other hand" ;;
        *) base=guard; hands="black and violet fingerless gloves, both hands closed in fists" ;;
    esac
    for s in 1 5; do
        python3 ../tools/pxcli.py skel "h03/$1_a$s" --src "base/h03_${base}256.png" --keys "h03/skel/$1.json" --action "$(action "$1")" \
            --direction south-east --seed $s --desc "$LOOK, $hands" --no-wait
    done
}
while [ $# -gt 0 ]; do
    now=""; n=0
    while [ $# -gt 0 ] && [ $n -lt 4 ]; do now="$now $1"; send "$1"; shift; n=$((n + 1)); done
    for m in $now; do for s in 1 5; do python3 ../tools/pxcli.py wait "h03/${m}_a$s"; done; done
done
