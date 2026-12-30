# batch 2 in-betweens: 22 moves x 2 seeds, 8 at a time (1 generation each)
T=/home/yoyo/test-claude-hakuen/tools/pixellab; O=$T/pxa/h01/b2; export T O
SUB="adult woman swordfighter, very long silver-white ponytail with red ribbons, long white coat with red-gold flames, black trousers, boots, both hands closed in one fist, empty hands"; export SUB
one(){ IFS='|' read -r n a b k d s <<<"$1"; [ -e $O/ib_${n}_$s/f_00.png ] && exit; python3 $T/tools/pxcli.py anim $O/ib_${n}_$s --src $O/src/$a.png --last $O/src/$b.png --desc "$d" --frames $k --seed $s --subject "$SUB" --direction east >log/ib_${n}_$s.log 2>&1; }
export -f one
UPR="rises smoothly until she stands tall and upright, front foot slides back so both feet come close together, near hand stays a closed fist beside her front hip, far hand moves to the far side of her belt, hair and coat fall back down"
while IFS='|' read -r l;do for s in 1 2;do echo "$l|$s";done;done <<E2 | xargs -d '\n' -P 8 -I{} bash -c 'one "$1"' _ {}
ftin|guard|ftilt0|4|she steps back into a wide low stance and lifts both joined hands up in front of her far shoulder, face stays visible
ftcut|ftilt0|ftilt1|4|continuous even motion: both joined hands swing down in front of her while she steps forward into the lunge
ftrec|ftilt2|guard|8|$UPR
utin|guard|utilt0|4|she sinks into a low crouched stance and brings both joined hands down in front of her front knee
utcut|utilt0|utilt1|4|continuous even motion: she drives up from the crouch and both joined hands swing up in front of her to above her head
utrec|utilt2|guard|8|both joined hands come down in front of her from above her head to her front hip while she settles and stands tall, near hand stays a closed fist beside her front hip, far hand moves to the far side of her belt, hair and coat fall
dtin|guard|dtilt0|4|she sinks into a low stance and brings both joined hands to her front hip
dtcut|dtilt0|dtilt1|4|continuous even motion: she lunges far forward and low, both joined hands sweep forward just above the floor
dtrec|dtilt2|guard|8|$UPR
nacut|nair0|nair1|4|in the air, continuous even motion: her body opens up and both joined hands swing forward to shoulder height, arms extended
narec|nair2|nair0|8|in the air, floating: she draws both joined hands back in to her hip and tucks her knees up, hair and coat swing
fain|nair0|fair0|4|in the air: her body stretches up and both joined hands rise in front of her face to above her head
facut|fair0|fair1|4|in the air, continuous even motion: both joined hands swing down in front of her from above her head to below her knees while her torso folds forward
farec|fair2|nair0|8|in the air, floating: her torso straightens back up, both joined hands come back in to her hip, knees tucked, hair and coat fall back down
lein|ledgeattack2|ledgeattack0|4|kneeling on one knee, she lifts both joined hands up in front of her to shoulder height
lecut|ledgeattack0|ledgeattack1|4|kneeling on one knee, continuous even motion: both joined hands sweep down and forward to a straight arm
lerec|ledgeattack2|guard|8|$UPR
gein|lie|getupattack0|8|lying on her back, she sits up on the floor, pulls her feet under her and brings both joined hands forward to shoulder height
gecut|getupattack0|getupattack1|4|continuous even motion: she rises off the floor onto one knee and lunges forward, both joined hands sweep down and forward low
geturn|getupattack1|getupattack2|4|staying low on one knee she turns around quickly to face the other way, both joined hands sweep across low in front of her to the left side
gerec|getupattack2|guard|8|staying low she turns back around to face right, then $UPR
E2
