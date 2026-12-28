. ./gen.sh
H="Her two hands are held as one: the near fist completely covers the far fist, so only ONE closed fist is visible, and both sleeves lead to that single fist. Exactly two arms and two legs. The hand holds nothing. Crisp dark outline, detailed pixel art, empty background."
g(){ # key suffix body-picture text
 python3 $T/tools/pxcli.py image $OUT/$1_$2 --model pro --w 256 --h 256 --style $REF --ref "$REF|the character: keep her face, hair, outfit, colours, proportions and head size exactly" ${3:+--ref "$OUT/$3/f_00.png|the legs, torso, hair, size and position: copy them, but not the arms"} --ref "$S/pg/$1.png|the arms: copy the position and angle of both arms and where the fist is; the orange arm is her front arm" --desc "The same character, full body, facing right in three-quarter view, face fully visible, small head, lots of empty space around her. $4 $H" >gen_$1_$2.log 2>&1; }
for s in m n;do
g jab11 $s jab11_r "Long forward lunge at the moment of a diagonal downward strike, both arms stretched forward and sloping down, the fist at lower chest height well in front of her, hair and coat blown back." &
g jab12 $s jab12_u "Deep forward lunge at the end of a downward strike, torso bent forward, both arms straight and reaching down and forward, the fist at hip height in front of her front knee." &
g jab20 $s "" "Low coiled stance, both knees bent, back leg loaded, torso leaning slightly forward, both arms reaching down in front of her, the fist at hip height just in front of her front hip, ready to strike upward." &
g jab21 $s jab21_b "Rising out of a forward lunge at the moment of an upward strike, both arms stretched forward at chest height, hair and coat blown back." &
done;wait
