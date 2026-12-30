# batch 3 in-betweens: bash gen13.sh "1 2"; 8 at a time, a job already launched is never sent again
export T=/home/yoyo/test-claude-hakuen/tools/pixellab S=/tmp/claude-1000/s/340901590521/scratchpad O=/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3
export SUB="adult woman swordfighter, very long silver-white ponytail with red ribbons, long white coat with red-gold flames, black trousers, boots, near hand is a closed fist, empty hands"
one(){ IFS='|' read -r n a b k d s <<<"$1"; [ -e $O/ib_${n}_$s/f_00.png ] && exit; python3 $T/tools/pxcli.py anim $O/ib_${n}_$s --src $O/src/$a.png --last $O/src/$b.png --desc "$d" --frames $k --seed $s --subject "$SUB" --direction east >$S/log/ib3_${n}_$s.log 2>&1; }
export -f one
while IFS='|' read -r l;do for s in ${1:-1 2};do echo "$l|$s";done;done <<E2 | xargs -d '\n' -P 8 -I{} bash -c 'one "$1"' _ {}
nsin|guard|nspecial0|4|she sinks into a half crouch and brings her near fist across her belly to her front hip
nscut|nspecial0|nspecial1|4|continuous even motion: she lunges forward and her near arm sweeps forward to a straight arm at shoulder height
nssh|nspecial1|nspecial2|4|she eases back out of the lunge, near arm bends and comes down in front of her belt, coat settles
nscl|nspecial2|nspecial0|4|calm and slow: her near fist comes straight back to her front hip
nsup|nspecial0|guard|4|she rises smoothly and stands tall, near fist stays beside her front hip
ssin|guard|sspecial0|4|she drops into a very low sprinter stance, near fist across her belly at her front hip
ssgo|sspecial0|sspecial1|4|continuous even motion: she dashes forward very low, her near arm sweeps out and back behind her to the left
sssh|sspecial1|sspecial2|4|she rises from the low lunge to standing, near arm swings forward in front of her belly
sscl|sspecial2|guard|8|calm and slow: her near fist comes straight back to her front hip, then she turns her chest back to the viewer and stands tall
usin|guard|uspecial0|4|she drops into a deep crouched coil, near arm reaches down in front of her front knee
usrise|uspecial0|uspecial1|4|continuous even motion: she leaps up out of the crouch and her near arm swings up in front of her to above her head
usab|uspecial1|uspecial2|4|in the air, spinning: near arm swings down and forward to shoulder height, coat skirt spreads in a circle
usspin|uspecial2|uspecial2|8|in the air she spins one full turn around her vertical axis like a dancer: we see her back in the middle of the turn, then her front again; near arm stays stretched out at shoulder height, coat skirt spread in a circle
uscd|uspecial2|uspecial3|4|in the air, continuous even motion: body straightens up, near arm swings up to straight above her head, front knee rises
usrec|uspecial3|nair0|8|in the air, floating: near arm comes down in front of her from above her head to her hip, knees tuck, hair and coat rise as she starts to fall
dsin|guard|dspecial0|4|she closes her eyes, stands perfectly upright and brings her near fist across her belly to her front hip
dsfl|dspecial0|dspecial1|4|she flinches from a blocked blow, weight goes to the back leg, near fist rises a little
dscut|dspecial1|dspecial2|4|continuous even motion: she lunges forward and her near arm sweeps forward and up to a straight arm at face height
dsrec|dspecial2|guard|8|near arm comes down in front of her to her front hip while she rises smoothly and stands tall, front foot slides back, near hand stays a closed fist beside her front hip, hair and coat fall back down
ulin|guard|ultimate0|4|she kneels down on her back knee, near fist across her belly at her front hip
ulgo|ultimate0|ultimate1|4|continuous even motion: she springs forward from the kneel into a very low long lunge, near arm sweeps forward and down
ulsh|ultimate1|ultimate2|4|she settles from the low lunge down onto her back knee, torso straightens up, near arm rises to belly height in front of her
ulcl|ultimate2|ultimate3|8|calm and very slow: kneeling still, her near fist comes straight back to her front hip, then her head rises and her eyes open
E2
