# batch 4 in-betweens: bash gen16.sh "1 2" [name-regex]; 4 at a time, a draw that has a folder is never sent again
export T=/home/yoyo/test-claude-hakuen/tools/pixellab S=/tmp/claude-1000/s/340901590521/scratchpad O=/home/yoyo/test-claude-hakuen4/tools/pixellab/pxa/h01/b4
export SUB="adult woman swordfighter, very long silver-white ponytail with red ribbons, long white coat with red-gold flames, black trousers, boots, hands are closed fists, empty hands"
one(){ IFS='|' read -r n a b k d s <<<"$1"; mkdir $O/ib_${n}_$s 2>/dev/null || exit 0; python3 $T/tools/pxcli.py anim $O/ib_${n}_$s --src $O/src/$a.png --last $O/src/$b.png --desc "$d" --frames $k --seed $s --subject "$SUB" --direction east >$S/log/ib4_${n}_$s.log 2>&1; }
export -f one
while IFS='|' read -r l;do [[ $l =~ ${2:-.} ]] && for s in ${1:-1 2};do echo "$l|$s";done;done <<E2 | xargs -d '\n' -P 4 -I{} bash -c 'one "$1"' _ {}
usin|guard|usmash0|4|she drops into a deep crouch, her chest turns to the side and her near fist draws back behind her hip
uscut|usmash0|usmash1|4|continuous even motion: she springs up and forward out of the crouch, her near arm swings from behind her hip forward and up to a straight arm at face height
usrise|usmash1|usmash2|4|continuous even motion: she leaps straight up, body straightens, near arm swings up to straight above her head, front knee rises
usrec|usmash2|nair0|8|in the air, floating: near arm comes down in front of her from above her head to her hip, knees tuck, hair and coat rise as she starts to fall
uarec|uair2|nair0|8|in the air, floating: her stretched near arm bends and comes back down in front of her to her hip, body straightens up, back leg folds under her, knees tuck, hair and coat rise
dain|nair0|dair0|4|in the air: her near arm swings up from her hip to above and behind her head, back leg stretches down, far fist rises in front of her
dacut|dair0|dair1|4|in the air, continuous even motion: her near arm swings down from above her head forward to a straight arm pointing down, body leans forward, back leg stretches behind her
dafall|dair1|dair2|4|in the air, continuous even motion: body straightens upright, both legs come together pointing down, hair rises above her head
daloop|dair2|dair2|4|she falls fast, body and arms stay perfectly still, only her ponytail, ribbons and coat tails flutter upward in the wind
darec|dair2|nair0|8|in the air, floating: her stretched near arm bends and comes back to her hip, knees tuck up in front of her, ponytail comes down behind her
dsup|dsmash0|dsmash1|4|she rises from her back knee to a low lunge, near arm stays stretched forward and comes up a little
dsrec|dsmash1|guard|8|near arm comes down beside her front hip while she rises smoothly and stands tall, front foot slides back, chest turns to the viewer, near hand stays a closed fist, hair and coat fall back down
fsin|nair0|fsmash0|4|in the air: she reaches forward with her far arm to a straight arm at shoulder height, near fist stays drawn back at her hip, back leg stretches behind her
fspull|fsmash0|fsmash1|4|in the air, continuous even motion: her far arm bends and pulls back to her chest, front knee drives up, body straightens, near fist stays low behind her hip
fsthrow|fsmash1|fsmash2|4|in the air, continuous even motion: she tips her whole body forward and head down, far arm swings from her chest down to a straight arm toward the ground, back leg kicks up behind her
fsrec|fsmash2|nair0|8|in the air, floating: her body swings back up from head down to upright, far arm folds back, knees tuck in front of her, hair and coat settle behind her
E2
