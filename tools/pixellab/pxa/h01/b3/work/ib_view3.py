"""Contact sheet of raw in-between draws with a coordinate grid: ib_view.py out scale name..."""
import sys;from lib import *
from PIL import ImageDraw
D='/home/yoyo/test-claude-hakuen3/'+'tools/pixellab/pxa/h01/b3/';out,z,*ns=sys.argv[1:];z=float(z);rows=[]
for n in ns:
    n,_,sel=n.partition(':');fs=[int(x) for x in sel.split(',')] if sel else range(len([f for f in os.listdir(D+n) if f.startswith('f_')]))
    ims=[Image.open(D+f'{n}/f_{i:02d}.png').convert('RGBA') for i in fs];w=int(256*z);r=Image.new('RGBA',(w*len(ims),w),'white')
    for j,im in enumerate(ims):
        r.alpha_composite(im.resize((w,w),0 if z==int(z) else 1),(j*w,0));d=ImageDraw.Draw(r)
        if z>=2:
            for v in range(0,256,20):
                d.line((j*w+v*z,0,j*w+v*z,w),fill=(150,190,255,255));d.line((j*w,v*z,j*w+w,v*z),fill=(150,190,255,255));d.text((j*w+v*z+1,30*z),str(v),fill='blue');d.text((j*w+1+25*z,v*z),str(v),fill='blue')
        d.text((j*w+4,4),f'{n} {fs[j]}',fill='red')
    rows.append(r)
o=Image.new('RGBA',(max(r.width for r in rows),sum(r.height for r in rows)),'white');y=0
for r in rows:o.paste(r,(0,y));y+=r.height
o.convert('RGB').save(S+f'w/{out}.png')
