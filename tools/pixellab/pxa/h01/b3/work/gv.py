"""Raw in-betweens at 4x with a 10 px coordinate grid, 4 per page."""
import sys;from lib import *
from PIL import ImageDraw
D='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/';X0,X1,Y0,Y1=50,226,50,246;z=4
o=sys.argv[1];L=[(n.split(':')[0],int(f)) for n in sys.argv[2:] for f in n.split(':')[1].split(',')]
for p in range(0,len(L),4):
    im=Image.new('RGBA',(4*(X1-X0)*z,(Y1-Y0)*z),'white');d=ImageDraw.Draw(im)
    for j,(n,f) in enumerate(L[p:p+4]):
        x=j*(X1-X0)*z;c=Image.open(D+f'ib_{n}/f_{f:02d}.png').convert('RGBA').crop((X0,Y0,X1,Y1)).resize(((X1-X0)*z,(Y1-Y0)*z),0);im.alpha_composite(c,(x,0))
        for v in range(X0,X1,10):d.line((x+(v-X0)*z,0,x+(v-X0)*z,im.height),fill=(120,170,255) if v%50 else (0,60,255));(v%20==0) and d.text((x+(v-X0)*z+1,16),str(v),fill='blue')
        for v in range(Y0,Y1,10):d.line((x,(v-Y0)*z,x+(X1-X0)*z,(v-Y0)*z),fill=(120,170,255) if v%50 else (0,60,255));(v%20==0) and d.text((x+1,(v-Y0)*z),str(v),fill='blue')
        d.text((x+60,2),f'{n} {f}',fill='red',font_size=14)
    im.convert('RGB').save(S+f'w/gv_{o}{p//4}.png')
