"""Blade (guard, tip) in 400x400 clip px for the drawings of each blow, straight from the compositing data."""
import math
from mkb2f import *
def blade(m,k):
    if isinstance(k,int):
        g,ang=T[m][k][:2]
        if (m,k) in SCALE:g=(round((g[0]-128)*SCALE[m,k]+128),round((g[1]-150)*SCALE[m,k]+150))
        b=gold(clean(raw(m,k)));b=shrink(b,SCALE[m,k]) if (m,k) in SCALE else b;air=m in('nair','fair')
    else:
        (f,fr),g,ang,h,belt,tilt,o=I[k][:7];b=clean(pix(f,fr));air='a' in o
        if len(I[k])>7:
            a=np.array(b)
            for x0,y0,x1,y1 in I[k][7]:a[y0:y1,x0:x1]=0
            b=Image.fromarray(a)
    dy=FL-242 if air else FL-np.where(np.array(b)[...,3].any(1))[0].max()
    x,y,t=g[0]+DX,g[1]+dy,math.radians(ang)
    return tuple((round(x+u*math.cos(t),1),round(y-u*math.sin(t),1)) for u in(15.5,98))
for m,ks in dict(ftilt=[0,'ftc',1],utilt=[0,'utc',1],dtilt=[0,'dtc',1],nair=['na1',1,2],fair=[0,'fac2',1],ledgeattack=[0,'lec',1],getupattack=[0,1,'get1','get2',2]).items():
    print(m,[(k,blade(m,k)) for k in ks])
