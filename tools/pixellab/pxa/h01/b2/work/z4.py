import sys
from mkb2 import *
out,*q=sys.argv[1:]
q=[(x[:-1],int(x[-1])) for x in q];Z=4
def bx(p):
    a=np.array(p)[...,3];y=np.where(a.any(1))[0];x=np.where(a.any(0))[0];return x[0]-4,y[0]-4,x[-1]+5,y[-1]+5
P=[pose(*k) for k in q];B=[bx(p) for p in P];h=max(b[3]-b[1] for b in B);w=sum(b[2]-b[0] for b in B)
for k,p,b in zip(q,P,B):print(k,'box',b,'floor ok',k[0] in('nair','fair') or b[3]-5<=FL)
for n,c in(('white',(255,255,255,255)),('dark',(24,20,34,255)),('mag',(255,0,255,255))):
    o=Image.new('RGBA',(w,h),c);x=0
    for p,b in zip(P,B):t=p.crop(b);o.alpha_composite(t,(x,0));x+=t.width
    o.resize((w*Z,h*Z),0).convert('RGB').save(f'{S}w/{out}_{n}.png')
