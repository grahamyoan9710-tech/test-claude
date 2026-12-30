# batch 4 key poses: 13 poses x 2 draws, 4 at a time. bash gen14.sh "a b" [key ...]; a job already launched is never sent again; stops under 26 % battery
export T=/home/yoyo/test-claude-hakuen/tools/pixellab S=/tmp/claude-1000/s/340901590521/scratchpad O=/home/yoyo/test-claude-hakuen4/tools/pixellab/pxa/h01/b4
export REF=$T/pxa/base/h01_guard_fists256.png
one(){ IFS='|' read -r k t s <<<"$1"; [ -e $O/${k}_$s ] && exit
 B=/sys/class/power_supply/BAT0; [ "$(cat $B/status)" = Discharging ] && [ "$(cat $B/capacity)" -lt 26 ] && { echo "low battery: $k $s not sent"; exit; }
 python3 $T/tools/pxcli.py image $O/${k}_$s --model pro --w 256 --h 256 --style $REF --ref "$REF|the character: keep her face, hair, outfit, colours, proportions and head size exactly" --ref "$S/pg4/$k.png|the pose: copy the position and angle of every limb, the torso and the head; the orange arm is her near arm, the one closest to the viewer, drawn in front of her body; the light blue arm is her far arm; it is only a stick figure, never copy its flat colours: both arms wear her white sleeves with gold edges" --desc "The same character at the same size as in the first picture, full body, small head, facing right. $t Both hands are closed fists. Exactly two arms and two legs, one ponytail. The hands hold nothing, no weapon anywhere. Crisp dark outline, detailed pixel art, empty background." >$S/log/b4_${k}_$s.log 2>&1; }
export -f one
F="Three-quarter view, face fully visible."
A="$F In the air, both feet off the ground with toes pointed."
L=$(cat <<E2
usmash0|$F Very low coil ready to spring up: weight on the strongly bent front knee, back leg stretched behind her, torso folded forward, near arm reaching down and back, the near fist low behind her back hip, far fist in front of her front thigh, looking up at the foe.
usmash1|$F Springing upward from a lunge: back leg stretched and pushing off the floor on the toes, front foot leaving the floor, near arm stretched forward and up at 45 degrees, the near fist at face height well in front of her chest, far arm down behind her, looking up, coat and hair pulled downward.
usmash2|$A Body stretched upward, near arm straight up above her head, front knee raised high, back leg straight down, far arm down behind her, looking up, coat and hair pulled downward.
uair0|$A Coiled into a tight ball, both knees tucked under her, torso leaning forward, near arm bent across her belly, the near fist at her far hip, far hand hidden behind it, eyes fixed ahead.
uair2|$A Body stretched forward, nearly lying on the air, near arm straight forward at shoulder height, far fist back at her hip, legs trailing far behind to the left, coat and ponytail streaming straight back to the left.
dair0|$A Knees tucked, near arm raised above and behind her head with the elbow bent, the near fist behind and above her ponytail, sleeve not covering her face, far arm bent in front of her chest, eyes looking down at the floor ahead of her.
dair1|$A Torso leaning forward, near arm swept down in front of her, the near fist in front of her front thigh below the hip, far fist back at her hip, knees bent, legs trailing behind, looking down ahead, coat and hair lifted behind her.
dair2|$A Falling straight down feet first: body vertical, legs together and slightly bent, near arm reaching down in front of her, the near fist in front of her front hip, far fist held close at her far hip, looking down. Air rushes up from below: ponytail and ribbons stream straight up, and the long white coat panels and red cloth are blown up too, their hems higher than her belt, spread out on both sides of her waist and shoulders, both legs in black trousers fully visible.
dsmash0|$F Landing in a very deep crouch: back knee almost touching the floor, front foot flat, torso folded forward, near arm reaching forward and down, the near fist just above the floor in front of her front foot, far arm back behind her, looking ahead, coat and hair still lifted.
dsmash1|$F Rising from a crouch, knees still half bent, both feet flat on the floor, torso nearly upright, near arm reaching forward and down, the near fist in front of her front thigh, far fist beside her far hip, looking at the foe, coat and hair falling back down.
fsmash0|$A Lunging to seize: far arm stretched forward at chest height, the far fist gripping tightly well in front of her, near arm pulled back, the near fist low behind her back hip, knees bent, legs trailing behind.
fsmash1|$A Pulling in: torso leaning back, far arm folded tightly, the far fist pressed flat against the middle of her chest, well below the chin, mouth and chin uncovered, front knee raised very high, back leg hanging down, near arm pulled back, the near fist beside her back hip.
fsmash2|$A Hurling down: body turned, torso leaning strongly forward and down, far arm swung hard down in front of her, the far fist below her pointing at the floor, near arm pulled back, the near fist behind her back hip, both legs stretched far behind her to the left, looking down.
E2
)
D=${1:-a b}; shift; W=" $* "
while read -r l;do k=${l%%|*}; [ "$W" = "  " ] || [[ $W == *" $k "* ]] || continue; for s in $D;do echo "$l|$s";done;done <<<"$L" | xargs -d '\n' -P 4 -I{} bash -c 'one "$1"' _ {}
