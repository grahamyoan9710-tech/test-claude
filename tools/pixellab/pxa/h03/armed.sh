#!/bin/sh
# Shiden with each weapon worn, from his chosen guard (f_01): 3 pro jobs, 4 pictures each. pxcli never submits twice.
cd "$(dirname "$0")/.." || exit 1
G=base_src/h03_guard/f_01.png
LOOK="An adult man with short messy spiky lavender-white hair, two curved violet horns, violet eyes, a cocky grin, a short white hooded jacket with violet lining and gold studs, a violet crop top, a bare stomach, a violet belt with a gold buckle, baggy dark violet-grey cargo trousers, big black, violet and white boots."
END="Full body, seen three-quarter from the side, facing right, his whole face visible and never covered. Same character, same proportions, hair, face, outfit and colours as the first reference, and exactly the weapon of the second reference: its shape, its violet plates, its black metal and its gold rings. Only this character and what he wears are drawn."
job() {  # folder, weapon picture, pose
    python3 ../tools/pxcli.py image "base_src/h03_$1" --model pro --w 170 --h 170 --style $G --no-wait \
        --ref "$G|the character: keep the same hair, face, outfit, colours and proportions" \
        --ref "h03/weapons/ref_$2.png|the weapon he wears: keep exactly its shape and colours" --desc "$LOOK $3 $END"
}
job w0two gauntlet "He wears two identical big mechanical power gauntlets, one on each hand, each covering the hand and the whole forearm up to the elbow. He stands in the boxing guard of the first reference, both armoured fists raised, the front fist forward, the back fist beside his chest."
job w0one gauntlet "He wears one big mechanical power gauntlet, on the arm nearest to the viewer, covering that hand and the whole forearm up to the elbow; his other hand keeps its black fingerless glove. He stands in a boxing guard, the bare front fist raised ahead of him, the big armoured fist held back beside his chest, ready to punch."
job w1 cannon "His forearm nearest to the viewer is inside a big arm cannon that covers the hand and the whole forearm up to the elbow; there is no hand at its end, only the round gold muzzle. He stands with his knees bent and aims the cannon straight to the right in front of his chest, the arm bent at the elbow, and his other hand, in its black fingerless glove, steadies the cannon from below."
for j in w0two w0one w1; do python3 ../tools/pxcli.py wait "base_src/h03_$j"; done
