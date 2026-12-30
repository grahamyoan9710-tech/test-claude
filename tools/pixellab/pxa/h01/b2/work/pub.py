"""2x contact sheets of every frame (white, dark) and GIFs at real (15 fps) and half speed."""
import sys,os
from lib import *
from mkb2f import CL
O=S+'vr/batch2/r3/';os.makedirs(O,exist_ok=True)
for m in CL:
    fr=[Image.open(S+f'w/{m}f/f_{i:02d}.png') for i in range(len(CL[m]))]
    L=[min(f.getbbox()[j] for f in fr)-3 for j in(0,1)]+[max(f.getbbox()[j] for f in fr)+3 for j in(2,3)]
    for bg in('white','dark'):sheet(fr,6,bg,2,L).save(O+f'{m}_{bg}.png')
    G=[]
    for f in fr:
        c=Image.new('RGBA',(400,400),BG['dark']);c.alpha_composite(f);c=c.crop(L).convert('RGB');G.append(c.resize((c.width*3,c.height*3),0))
    w=Image.new('RGB',(G[0].width,G[0].height*len(G)))
    for i,c in enumerate(G):w.paste(c,(0,i*c.height))
    pal=w.quantize(255,dither=0);Q=[c.quantize(palette=pal,dither=0) for c in G]
    for n,d in(('real',70),('half',130)):Q[0].save(O+f'{m}_{n}.gif',save_all=True,append_images=Q[1:],duration=[d]*(len(Q)-1)+[d+400],loop=0,disposal=1)
