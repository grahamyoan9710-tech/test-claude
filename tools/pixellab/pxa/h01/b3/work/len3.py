"""Lengths in every key pose, 1x px, along the sword: scabbard, visible blade, whole sword (sheathed: end cap to pommel, drawn: pommel to tip)."""
import mkb3
from mkb3 import *
rec={}
s_,b_=mkb3.scab,mkb3.blade
def ext(im,t):
    y,x=np.where(np.array(im)[...,3]>0);r=np.radians(t);u=x*np.cos(r)-y*np.sin(r);return u.min(),u.max()
def scab2(m,t,tassel=True):
    r=s_(m,t,tassel);f=r[0].copy();f.alpha_composite(r[1]);rec['s']=(f,t,m);return r
def blade2(ang,g,lo=-99,hi=999,flip=False):
    rec['b']=(b_(ang,g,flip=flip),ang,g);return b_(ang,g,lo,hi,flip)
mkb3.scab,mkb3.blade=scab2,blade2
for m in P:
    for i in range(len(P[m])):
        rec.clear();pose(m,i);f,t,mo=rec['s'];w,a,g=rec['b'];r=np.radians(a)
        u0,u1=ext(f,t);b0,b1=ext(w,a);gu=g[0]*np.cos(r)-g[1]*np.sin(r)
        k=T[m,i][0];bl=b1-(gu+15);kat=b1-b0+1
        if k in('hilt','thumb'):p0,p1=ext(w,t);tot=p1-u0+1
        else:tot=kat
        print(f'{m} {i} {k:5} scabbard {u1-u0+1:5.0f} blade {bl:5.0f} katana {kat:5.0f} shown {tot:5.0f} end cap x {np.where(np.array(f)[...,3]>0)[1].min()} mouth ({mo[0]:.0f},{mo[1]:.0f})')
