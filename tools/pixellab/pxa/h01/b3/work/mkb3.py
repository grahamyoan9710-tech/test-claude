"""Batch 3 key poses (katana skills + ultimate): body + scabbard + base katana, sheathed, half in, or drawn."""
import sys
from lib import *
from sword import sword,poly
from comp import SCAB,clean
import mkb2
from mkb2 import rot,shrink,gold
W,H,DX,FL=400,460,72,360
O='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/'
P=dict(nspecial='eba',sspecial='aaa',uspecial='cbbb',dspecial='bda',ultimate='baaa')
AIR={('uspecial',1),('uspecial',2),('uspecial',3)}
SCALE={('nspecial',0):.88,('nspecial',1):.93,('sspecial',0):.92,('sspecial',1):.90,('sspecial',2):.86,('uspecial',0):.88,('uspecial',1):.90,('uspecial',2):.88,
       ('dspecial',0):.83,('dspecial',1):.83,('ultimate',0):.88}   # head as wide as the approved guard's (35 px)
# raw drawing px. hilt: hand on the sheathed hilt (fist, tilt, arm outline kept on top); thumb: hand at the mouth, guard pushed out by `out` px;
# half: fist on the handle, blade running back into the mouth at the hip; cut: drawn (grip, blade angle, fist box, belt, scabbard tilt, edge flipped)
T={
 ('nspecial',0):('hilt',(131,153),18,[(98,130),(120,142),(141,146),(141,166),(118,170),(98,160)]),
 ('nspecial',1):('cut',(201,137),0,(188,124,212,146),(122,163),8,0),
 ('nspecial',2):('half',(182,155),(174,144,190,166),(128,170),(108,158,130,180)),
 ('sspecial',0):('hilt',(145,170),14,[(112,150),(130,150),(150,160),(156,172),(150,180),(125,172),(112,165)]),
 ('sspecial',1):('cut',(79,161),186,(68,150,96,170),(140,175),4,1),
 ('sspecial',2):('half',(200,113),(188,102,208,124),(154,136),None),
 ('uspecial',0):('cut',(201,186),-18,(188,174,210,198),(133,172),-8,1),
 ('uspecial',1):('cut',(180,46),108,(170,34,192,60),(142,118),6,1),
 ('uspecial',2):('cut',(214,97),2,(200,84,222,108),(148,126),4,0),
 ('uspecial',3):('cut',(145,36),92,(134,26,156,48),(136,128),8,1),
 ('dspecial',0):('hilt',(141,136),12,[(100,118),(122,128),(148,128),(148,146),(122,148),(104,148)]),
 ('dspecial',1):('thumb',(135,136),20,11,[(100,118),(122,128),(142,128),(142,146),(122,148),(104,148)]),
 ('dspecial',2):('cut',(182,123),14,(170,112,192,132),(132,164),8,1),
 ('ultimate',0):('hilt',(130,180),20,[(100,160),(118,168),(138,172),(140,186),(126,190),(105,186)]),
 ('ultimate',1):('cut',(214,196),-14,(202,182,222,206),(146,172),-20,0),
 ('ultimate',2):('half',(186,152),(176,142,192,164),(127,169),(108,158,130,182)),
 ('ultimate',3):('thumb',(143,174),10,0,[(110,160),(130,166),(152,164),(154,180),(130,182),(112,180)]),
}
MOUTH=(171,168);NATIVE=13.5
def layer():return Image.new('RGBA',(W,H))
def scab(mouth,tilt,tassel=True):               # (part behind the body, mouth cap and tassel in front)
    r=rot(SCAB,tilt-NATIVE,*MOUTH);o=layer();o.paste(r,(round(mouth[0])-MOUTH[0],round(mouth[1])-MOUTH[1]))
    a=np.array(o);b=a.copy();yy,xx=np.mgrid[0:H,0:W];t=np.radians(tilt);u=(xx-mouth[0])*np.cos(t)-(yy-mouth[1])*np.sin(t)
    v=(xx-mouth[0])*np.sin(t)+(yy-mouth[1])*np.cos(t);a[u>-9]=0;b[(u<=-9)|((not tassel)&(v>8))]=0;return Image.fromarray(a),Image.fromarray(b)
def blade(ang,g,lo=-99,hi=999,flip=False):   # the katana, kept between lo and hi px along the blade
    t=layer();t.paste(sword(ang,(130,130),W=260,H=260,flip=flip),(round(g[0])-130,round(g[1])-130))
    a=np.array(t);yy,xx=np.mgrid[0:H,0:W];r=np.radians(ang);u=(xx-g[0])*np.cos(r)-(yy-g[1])*np.sin(r);a[(u<lo)|(u>hi)]=0;return Image.fromarray(a)
def hand(c,box):                    # glove and skin only: sleeves stay under the handle
    x0,y0,x1,y1=[round(v) for v in box];a=np.array(c);k=np.zeros_like(a);k[y0:y1,x0:x1]=a[y0:y1,x0:x1]
    r,g,b=[k[...,j].astype(int) for j in range(3)];l=r+g+b;k[~(((l<270)&(abs(r-g)<34))|((r>150)&(r-b>25)&(r-b<115)&(g>90)))]=0;return Image.fromarray(k)
def pose(m,i):
    k=SCALE.get((m,i),1);b=gold(clean(Image.open(O+f'{m}{i}_{P[m][i]}/f_00.png')))
    return build(shrink(b,k) if k!=1 else b,T[m,i],(m,i) in AIR,k)
def build(b,spec,air=False,k=1):                 # body at its final scale + spec in raw px (k = scale the raw was shrunk by)
    low=np.where(np.array(b)[...,3].any(1))[0].max();dy=FL-242 if air else FL-low
    q=lambda p:((p[0]-128)*k+128+DX,(p[1]-150)*k+150+dy);bx=lambda f:(*q(f[:2]),*q(f[2:]))
    c=layer();c.paste(b,(DX,dy));kind,*v=spec;top=[]
    if kind=='cut':
        g,ang,f,belt,tilt,fl=v;g=q(g);be=q(belt);t=np.radians(tilt)
        s0,s1=scab((be[0]+46*np.cos(t),be[1]-46*np.sin(t)),tilt);s0.alpha_composite(s1)   # batch 2 layout: all of it behind the body
        w=np.array(blade(ang,g,flip=bool(fl)));yy,xx=np.mgrid[0:H,0:W];r=np.radians(ang);u=(xx-g[0])*np.cos(r)-(yy-g[1])*np.sin(r)
        w[(u<-7)&(np.array(c)[...,3]>0)]=0;top=[Image.fromarray(w),hand(c,bx(f))]
    elif kind in('hilt','thumb'):
        if kind=='hilt':f,tilt,arm,out=(*v,0)[:4];back=11+out   # fist centre to mouth, `out` px of blade still showing
        else:f,tilt,out,arm=v;back=-8                    # the hand holds the mouth: guard just past the thumb
        f=q(f);d=np.array([np.cos(np.radians(tilt)),-np.sin(np.radians(tilt))]);mouth=np.array(f)-d*back
        s0,s1=scab(mouth,tilt,False);g=mouth+d*(14+out+2)          # guard is 15 px past the grip, toward the blade
        a=np.array(c);a[~poly((W,H),[q(p) for p in arm])]=0
        if kind=='hilt' and out:s0.alpha_composite(s1);s1=layer()   # half out: the mouth is behind the coat, not on it
        bl=blade(180+tilt,g,hi=15+out+3)
        if out:   # the drawn part of the blade, below the guard, is behind the coat too
            m=np.array(bl);yy,xx=np.mgrid[0:H,0:W];far=(xx-mouth[0])*d[0]+(yy-mouth[1])*d[1]<out-1;low=m.copy();low[~far]=0;m[far]=0
            s0.alpha_composite(Image.fromarray(low));bl=Image.fromarray(m)
        top=[s1,bl,Image.fromarray(a)]
    else:
        f,fb,mouth,nb=v;f=q(f);mo=q(mouth);tilt=np.degrees(np.arctan2(mo[1]-f[1],f[0]-mo[0]));s0,s1=scab(mo,tilt,False)
        top=[blade(180+tilt,f,hi=np.hypot(f[0]-mo[0],f[1]-mo[1])+5),s1,hand(c,bx(fb))]+([hand(c,bx(nb))] if nb else [])
    o=layer()
    for z in(s0,c,*top):o.alpha_composite(z)
    return o
if __name__=='__main__':
    for m in(sys.argv[1:] or P):
        for i in range(len(P[m])):pose(m,i).save(S+f'w/k3_{m}_{i}.png')
    A=[(m,i) for m in P for i in range(len(P[m]))]
    for n in range(0,17,6):
        o=Image.new('RGBA',(3*330,2*330),(255,255,255,255))
        for j,(m,i) in enumerate(A[n:n+6]):
            z=Image.open(S+f'w/k3_{m}_{i}.png');o.alpha_composite(z.crop((40,40 if (m,i) in AIR else 100,370,370 if (m,i) in AIR else 370)),(j%3*330,j//3*330+(0 if (m,i) in AIR else 60)))
        o.resize((1980,1320),0).save(S+f'w/k3v{n//6}.png')
