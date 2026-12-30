# batch 3 key poses: 17 poses x 2 draws, 5 at a time. bash gen11.sh "a b" [key ...]
export T=/home/yoyo/test-claude-hakuen/tools/pixellab S=/tmp/claude-1000/s/340901590521/scratchpad O=/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3
export REF=$T/pxa/base/h01_guard_fists256.png; mkdir -p $O
one(){ IFS='|' read -r k t s <<<"$1"; [ -e $O/${k}_$s/f_00.png ] && exit
 python3 $T/tools/pxcli.py image $O/${k}_$s --model pro --w 256 --h 256 --style $REF --ref "$REF|the character: keep her face, hair, outfit, colours, proportions and head size exactly" --ref "$S/pg3/$k.png|the pose: copy the position and angle of every limb, the torso and the head; the orange arm is her near arm, the one closest to the viewer, drawn in front of her body; the light blue arm is her far arm" --desc "The same character at the same size as in the first picture, full body, small head, facing right. $t Her near hand is a closed fist. Exactly two arms and two legs. The hands hold nothing, no weapon anywhere. Crisp dark outline, detailed pixel art, empty background." >$S/log/${k}_$s.log 2>&1; }
export -f one
F="Three-quarter view, face fully visible."
B="$F Her near arm reaches forward across her belly and the near fist rests just in front of her front hip; her far hand is hidden behind that fist."
L=$(cat <<E2
nspecial0|$B Silent half crouch before a sword draw, knees bent, torso leaning forward, chin down, eyes looking up at the foe, hair hanging still.
nspecial1|$F Forward lunge at the end of a lightning-fast one-handed sword draw: near arm stretched straight forward at shoulder height, her chest turned away from the viewer so we see her near shoulder and the side of the coat, far hand back at her hip, coat and ponytail flaring behind her.
nspecial2|$F Calm half crouch, near arm reaching forward with the elbow slightly bent, the near fist in front of her at belt height, far hand at her front hip, chin slightly down, coat settling.
sspecial0|$B Very low sprinter stance ready to dash, back leg stretched far behind her, torso leaning strongly forward over the bent front knee, eyes fixed ahead, hair trailing.
sspecial1|Face in profile, looking right, still visible. Long low lunge to the right just after dashing past someone: near arm stretched out behind her to the left, slightly below shoulder height, near fist far behind her back hip, far hand at her front hip, back leg stretched, coat and ponytail blown to the left.
sspecial2|Face in profile, looking right, still visible, eyes closed, calm. Standing nearly upright with the feet apart, her back turned three-quarter to the viewer's left side, near arm reaching forward at belly height, far hand at her front hip, coat falling back down.
uspecial0|$F Deep crouched coil, both knees strongly bent, torso folded forward, near arm reaching down in front of her, the near fist low beside her front knee, far hand near her hip, looking up.
uspecial1|$F In the air, body stretched upward, near arm raised forward and up, the near fist above and in front of her head, far arm trailing down behind her, legs hanging below, toes pointed, coat and hair pulled downward by the rise.
uspecial2|$F In the air, spinning sideways: near arm stretched straight forward at shoulder height, hips twisted, legs tucked and trailing to the left, coat skirt spread in a wide circle around her, ponytail whipping around.
uspecial3|$F In the air, body perfectly vertical, near arm stretched straight up above her head, front knee raised, back leg straight down, far arm down behind her, looking up, coat and hair pulled downward.
dspecial0|$B Standing upright and perfectly still, feet a little apart, head bowed, eyes closed, hair and coat hanging still.
dspecial1|$F Flinching from a blocked blow: weight pushed back on the rear leg, torso leaning slightly back, elbows tight, near fist raised in front of her stomach, far hand hidden right behind it, eyes sharp, hair shaken.
dspecial2|$F Forward lunge at the end of a rising one-handed sword draw: near arm stretched forward and up, the near fist at face height well in front of her, her chest turned away from the viewer, far hand back at her hip, coat and ponytail flaring behind her.
ultimate0|$B Kneeling low on the back knee, front foot flat on the floor, torso leaning forward, chin down, eyes looking up at the foe, hair hanging still.
ultimate1|Face in profile, looking right, still visible, chin down. Very low long lunge to the right at the end of a sword cut: torso leaning forward, near arm reaching forward and down, the near fist low in front of her front knee, far hand at her hip, coat and ponytail flying to the left.
ultimate2|Face in profile, looking right, still visible, eyes closed, chin down. Kneeling on the back knee, front foot flat on the floor, torso upright and calm, near arm reaching forward at belly height, the near fist well in front of her, far hand at her front hip.
ultimate3|$B Kneeling on the back knee, front foot flat on the floor, torso upright and proud, head raised, eyes open looking ahead.
E2
)
D=${1:-a b}; shift; W=" $* "
while read -r l;do k=${l%%|*}; [ "$W" = "  " ] || [[ $W == *" $k "* ]] || continue; for s in $D;do echo "$l|$s";done;done <<<"$L" | xargs -d '\n' -P 5 -I{} bash -c 'one "$1"' _ {}
