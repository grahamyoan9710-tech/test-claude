from PIL import Image,ImageDraw
from math import *
P='/home/yoyo/test-claude-hakuen/tools/pixellab/pxa/h01/b2/frames/'
rows=[('nair',7,39,1.13,330),('nair',8,26,1.13,330),('nair',10,3,1.06,330),('ftilt',7,-2,1.16,300),('ftilt',8,-28,1.16,300),('utilt',7,21,.99,300),('utilt',8,104,.99,300),('dtilt',8,-23,1.31,300),('fair',7,-19,.72,330),('fair',8,-81,.72,330)]
W=Image.new('RGB',(5*400,800),(60,60,70));d=ImageDraw.Draw(W)
for i,(m,k,a,t,fl) in enumerate(rows):
    x,y=i%5*400,i//5*400;f=Image.open(P+f'{m}/f_{k:02d}.png').convert('RGBA');W.paste(f,(x,y),f)
    c=lambda r:(x+200+.03*156+r*156*cos(radians(a)),y+fl-(.5+.17)*156-r*156*sin(radians(a)))
    d.line([c(.28),c(t)],fill=(0,255,90),width=2);d.line([(x,y+fl),(x+400,y+fl)],fill=(150,150,0));d.text((x+8,y+8),f'{m} {k}',fill='white')
W.save('/tmp/claude-1000/s/340901590521/scratchpad/w/ovl.png')
