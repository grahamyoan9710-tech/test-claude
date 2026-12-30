# round 2 of the batch 3 bodies: approved legs + approved fist position. 3 poses x 3 draws
export T=/home/yoyo/test-claude-hakuen/tools/pixellab S=/tmp/claude-1000/s/340901590521/scratchpad O=/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3
export REF=$T/pxa/base/h01_guard_fists256.png
one(){ IFS='|' read -r k s body arm t <<<"$1"; [ -e $O/${k}_$s/f_00.png ] && exit
 python3 $T/tools/pxcli.py image $O/${k}_$s --model pro --w 256 --h 256 --style $REF --ref "$O/$body/f_00.png|the character and the stance: keep her face, hair, outfit, colours, size, legs and feet exactly, but not the arms" --ref "$O/$arm/f_00.png|the arms: copy how the near arm bends and the single fist in front of the belt" --desc "The same character at the same size as in the first picture, full body, facing right, three-quarter view, face fully visible. $t Only ONE closed fist is visible: the near fist completely covers the far fist. Exactly two arms and two legs, one ponytail. The hand holds nothing, no weapon anywhere. Crisp dark outline, detailed pixel art, empty background." >$S/log/${k}_$s.log 2>&1; }
export -f one
for s in c d e;do cat <<E2
nspecial0|$s|nspecial2_a|dspecial0_b|Silent half crouch before a sword draw: knees bent, torso leaning forward, chin down, eyes on the foe, near arm bent across her belly, the fist just in front of her front hip at belt height, hair hanging still.
dspecial1|$s|dspecial1_b|dspecial0_b|Flinching from a blocked blow: weight on the back leg, torso leaning slightly back, near arm bent, the fist held in front of her stomach a hand's width above the belt, eyes sharp, hair shaken.
uspecial0|$s|uspecial0_a|ultimate0_a|Deep crouched coil before a jump: torso folded forward, near arm reaching forward and down, the fist in front of her front knee at knee height, well above the floor, looking up at the foe.
E2
done | xargs -d '\n' -P 5 -I{} bash -c 'one "$1"' _ {}
