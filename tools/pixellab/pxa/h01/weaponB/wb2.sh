T=/home/yoyo/test-claude-hakuen/tools/pixellab; B=$T/pxa/h01/weaponB; REF=$T/pxa/base/h01_guard_fists256.png
go(){ # name pose weapon-file text
 python3 $T/tools/pxcli.py image $B/$1 --model pro --w 256 --h 256 --style $REF --ref "$REF|the character: keep her face, hair, outfit, colours, proportions and size exactly" --ref "$B/$2|the weapon: keep its design and colours exactly" --desc "$3 Exactly two arms and two hands. Whole weapon inside the picture. Crisp dark outline, detailed pixel art, empty background."; }
G="The same character in the same fighting guard and at the same place, full body, facing right three-quarter,"
A="The same character at the same size, full body, facing right three-quarter,"
go g_tessen obj_tessen/f_00.png "$G holding one open war fan in each fist, front fan raised in front of her, rear fan at her chest, each about as wide as her torso." &
go g_kusarigama obj_kusarigama/f_01.png "$G front fist holding the sickle upright by its handle with the blade pointing right, the black chain hanging in a loop from the handle to her rear fist, the gold weight hanging below the rear fist." &
go g_ring obj_ring/f_03.png "$G holding one crescent ring blade in each fist by its inner grip, front ring raised in front of her, rear ring beside her hip, each about as wide as her head and shoulders." &
go g_bow obj_bow/f_02.png "$G front fist holding the bladed bow upright by its middle grip, bow as tall as from her head to her knees, string on her side." &
go a_tessen obj_tessen/f_00.png "$A lunging forward on her front leg, slashing to the right with one open war fan at arm's length, the other open fan held back behind her." &
go a_kusarigama obj_kusarigama/f_01.png "$A lunging, rear hand holding the sickle back and up, front arm throwing the chain which is stretched straight to the right with the gold weight at its end." &
go a_ring obj_ring/f_03.png "$A lunging forward, front arm stretched right, slashing with a crescent ring blade held by its inner grip, the second ring blade held back in her rear hand." &
go a_bow obj_bow/f_02.png "$A low wide stance, front arm stretched right holding the bladed bow upright, rear hand pulling the string back to her cheek with a gold-tipped arrow pointing right." &
wait
