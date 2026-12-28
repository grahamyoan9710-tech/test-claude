"""Jab 1 (kesagiri) and jab 2 (kiriage) key poses, composited with mkb2's method."""
import mkb2,pick
from mkb2 import *
PICK.update(jab1='bru',jab2='bbb')
UP.add('jab2');REACH.update({('jab1',1),('jab1',2),('jab2',1),('jab2',0)})
T.clear();T.update(
 jab1=[((158,126),104,(147,117,169,139),(118,176),0),((202,158),-10,(186,148,213,170),(133,186),-12),((182,191),-28,(163,181,193,204),(131,180),-12)],
 jab2=[((100,177),-152,(89,166,114,190),(130,178),0),((190,133),24,(176,122,199,146),(131,176),-4),((184,110),58,(173,99,196,122),(128,173),3)])
_raw=pick.raw
def raw(m,i):
    im=_raw(m,i)
    if (m,i)==('jab2',2):                # far hand hides behind the near fist: drop its separate fist
        a=np.array(im)
        for x in range(154,176):
            y=round(125-(x-147.5)*.55);a[95:y,x]=0
            if a[y,x,3]:a[y,x,:3]=(18,10,22)     # sleeve outline where the fist was
        return Image.fromarray(a)
    return im
mkb2.raw=raw
_sword=mkb2.sword
def short(ang,g,**k):                    # stretched arms: no pommel may show past the sleeves
    w=_sword(ang,g,**k)
    if ang==-10:
        a=np.array(w);yy,xx=np.mgrid[0:a.shape[0],0:a.shape[1]];t=np.radians(ang)
        a[(xx-g[0])*np.cos(t)-(yy-g[1])*np.sin(t)<-14]=0;w=Image.fromarray(a)
    return w
mkb2.sword=short
if __name__=='__main__':
    P={(m,i):pose(m,i) for m in T for i in range(3)}
    for (m,i),p in P.items():p.save(S+f'w/p_{m}_{i}.png')
    for bg in BG:
        o=Image.new('RGBA',(W*3,520),BG[bg])
        for r,m in enumerate(T):
            for i in range(3):o.alpha_composite(P[m,i].crop((0,50,W,310)),(i*W,r*260))
        o.resize((2400,1040),0).save(S+f'w/j_{bg}.png')
    o=Image.new('RGBA',(1800,1680),BG['white'])
    for n,p in enumerate(P.values()):
        q=Image.new('RGBA',(150,140),BG['white' if n%2 else 'magenta']);q.alpha_composite(p.crop((150,150,300,290)) if n!=5 else p.crop((190,120,340,260)))
        o.alpha_composite(q.resize((600,560),0),(n%3*600,n//3*560))
    o.crop((0,0,1800,1120)).save(S+'w/jq.png')
