T=/home/yoyo/test-claude-hakuen/tools/pixellab; B=$T/pxa/h01/weaponB; REF=$T/pxa/base/h01_guard_fists256.png; mkdir -p $B
obj(){ python3 $T/tools/pxcli.py image $B/obj_$1 --model pro --w 128 --h 128 --style $REF --desc "$2. A single game weapon item alone on an empty background, no person, no hand. Dark crimson, black iron and gold palette, crisp dark outline, detailed pixel art."; }
hold(){ python3 $T/tools/pxcli.py image $B/hold_$1 --model pro --w 256 --h 256 --style $REF --ref "$REF|the character: keep her face, hair, outfit, proportions, size, pose and place exactly" --desc "The same character in the same fighting guard, full body, feet at the same place, facing right three-quarter, now holding $2. Crisp dark outline, detailed pixel art, empty background."; }
obj tessen "An open Japanese iron war fan (tessen) seen flat from the front, handle at the bottom, crimson leaf with a gold flame pattern, black iron ribs that end in sharp blade points along the top edge, red tassel at the rivet" &
obj kusarigama "A Japanese kusarigama: a short black wooden handle with gold rings, a curved sickle blade of crimson-tinted steel at the top, and a black iron chain from the bottom of the handle to a round spiked gold weight" &
obj ring "A crescent ring blade (wind and fire wheel): an open circular steel blade, sharp on the outside with three flame-shaped points, crimson temper, a straight grip wrapped in black and gold leather across the inside" &
obj bow "A tall Japanese war bow standing upright, string on the left, its two limbs are curved sharpened steel blades with crimson temper and gold fittings, black leather grip in the middle" &
sleep 20
hold tessen "one open crimson iron war fan with sharp black ribs in each hand" &
hold kusarigama "a kusarigama: a short sickle with a curved blade in her front hand, its black iron chain hanging in a loop to her rear hand, with a round gold weight at the end" &
hold ring "one crescent ring blade in each hand, circular steel blades with flame-shaped points held by an inner grip" &
hold bow "a tall war bow whose two limbs are sharpened steel blades, upright in her front hand, with the string toward her" &
wait
