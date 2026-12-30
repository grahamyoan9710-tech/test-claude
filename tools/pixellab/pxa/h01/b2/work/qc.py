"""4x look at the new frames only, 6 per page, a different background per call. qc.py bg name:idx,idx…"""
import sys
from lib import *
bg=sys.argv[1];fr=[]
for s in sys.argv[2:]:
    m,l=s.split(':')
    for i in l.split(','):
        f=Image.open(S+f'w/{m}f/f_{int(i):02d}.png');fr.append(f.crop(f.getbbox()))
for p in range(0,len(fr),6):
    q=fr[p:p+6];rows=[q[:3],q[3:]];w=max(sum(f.width+6 for f in r) for r in rows);h=sum(max([f.height for f in r]+[0])+6 for r in rows)
    o=Image.new('RGBA',(w,h),BG[bg]);y=0
    for r in rows:
        x=0;mh=max([f.height for f in r]+[0])
        for f in r:o.alpha_composite(f,(x,y+mh-f.height));x+=f.width+6
        y+=mh+6
    o.resize((w*4,h*4),0).save(S+f'w/qc{p//6}.png');print(p//6,w*4,h*4)
