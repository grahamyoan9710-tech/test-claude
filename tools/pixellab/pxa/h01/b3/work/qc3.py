import sys
from lib import *
from mkb3 import P
from PIL import ImageDraw
A=[(m,i) for m in P for i in range(len(P[m]))]
BG=dict(w=(255,255,255),d=(24,22,32),m=(255,0,255))
bg=sys.argv[1] if len(sys.argv)>1 else 'w'
for n in range(0,17,3):
    o=Image.new('RGBA',(3*640,760),BG[bg]+(255,));d=ImageDraw.Draw(o)
    for j,(m,i) in enumerate(A[n:n+3]):
        z=Image.open(S+f'w/k3_{m}_{i}.png');bb=z.getbbox();a=np.array(z);
        # body window: 160 x 190 px centred on the belt area
        cx=205 if (m,i) not in(('nspecial',2),('sspecial',2),('ultimate',2),('nspecial',1),('ultimate',1),('uspecial',0),('uspecial',2),('dspecial',2)) else 230
        if (m,i)==('sspecial',1):cx=175
        y1=362 if bb[3]>355 else bb[3]+2
        c=z.crop((cx-80,y1-190,cx+80,y1)).resize((640,760),0);o.alpha_composite(c,(j*640,0));d.text((j*640+8,4),f'{m}{i} bbox{bb}',fill=(0,120,255),font_size=20)
    o.save(S+f'w/q3{bg}_{n//3}.png')
