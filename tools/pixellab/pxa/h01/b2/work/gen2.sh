. ./gen.sh
re(){ python3 $T/tools/pxcli.py image $OUT/$1_r --model pro --w 256 --h 256 --style $REF --ref "$S/pg/r_$1.png|the picture to redraw: same pose, same size in the picture, same position, same empty margins" --ref "$REF|the character sheet: her head must have exactly this size in pixels" --desc "Redraw the first picture in crisp clean pixels, without changing the pose, the size or the position. Her head is as small as in the second picture, with a lot of empty space around her. Full body, exactly two arms and two legs, both fists closed and pressed together, the hands hold nothing. Crisp dark outline, detailed pixel art, empty background." >gen_$1_r.log 2>&1; }
for m in dtilt0 dtilt2 fair1 fair2 ftilt0 ftilt1 getupattack0 getupattack1 ledgeattack1;do re $m & done
go getupattack2 _a "Very low crouch with her back knee on the ground, torso bent far forward, both arms stretched forward and down past her front knee, fists together low, near the ground." &
wait
for m in ledgeattack2 nair2 utilt0;do re $m & done
wait
