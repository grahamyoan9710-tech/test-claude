"""Jab 1 / jab 2, all 12 frames: guard, wind-up x2, smear, impact, follow-through x3, recovery x3, guard."""
import mkjab,mkb2,sys,os
from mkjab import *
SRC={('jab1',3):('c1b',3),('jab1',4):('g1_2',3),('jab1',5):('g1_2',4),('jab1',6):('g1_2',6),
     ('jab2',3):('c2b',3),('jab2',4):('g2_1',2),('jab2',5):('g2_1',3),('jab2',6):('g2_1',4)}
T['jab1']+=[((186,143),14,(177,134,197,154),(124,180),-6),((142,172),-36,(133,163,151,181),(117,182),-4),((135,173),-29,(126,165,144,182),(122,180),-2),((117,179),-24,(108,171,126,188),(126,178),0)]
T['jab2']+=[((166,157),2,(157,147,177,166),(118,178),-2),((162,137),24.5,(154,129,169,147),(127,175),2),((134,165),-8,(125,157,143,174),(126,177),1),((114,178),-23,(105,170,123,187),(125,177),0)]
ROLL={-8,-23}                                  # jab 2: the wrist turns the edge back down on the way to guard
FIST={('jab1',5),('jab1',6),('jab2',5),('jab2',6)}   # the draw left the near hand open: closed fist from r1a
G0=np.array(canon(*load('w0_jab3'),W=256,H=256)[0])      # the guard: its far hand on the scabbard mouth
_r=mkb2.raw;_s=mkb2.sword
def pix(k,f):return Image.open(R+f'tools/pixellab/pxa/h01/b2/{k}/f_{f:02d}.png').convert('RGBA')
def raw(m,i):
    if (m,i) not in SRC:return _r(m,i)
    im=pix(*SRC[m,i]);a=np.array(im)
    if (m,i)==('jab2',4):a[129:145,169:]=0          # far fist hides behind the near one
    if (m,i) in FIST:
        x,y=T[m][i][2][:2];p=np.array(pix('r1a',7))[174:191,111:129];r,g,b=[p[...,j].astype(int) for j in range(3)]
        k=(p[...,3]>0)&(((r+g+b<270)&(abs(r-g)<34))|((r>150)&(r-b>25)&(r-b<115)&(g>90)));a[y:y+17,x:x+18][k]=p[k]
    return Image.fromarray(a)
def sw(ang,g,**k):
    if ang in ROLL:k['flip']=False
    return _s(ang,g,**k)
mkb2.raw=raw;mkb2.sword=sw
def tidy(im):                                 # lone pixels left by the rotated scabbard
    a=np.array(im);p=np.pad(a[...,3]>0,1).astype(int);n=sum(np.roll(p,(u,v),(0,1)) for u in(-1,0,1) for v in(-1,0,1) if u or v)[1:-1,1:-1]
    a[n==0]=0;return Image.fromarray(a)
def full(m,i):
    p=tidy(pose(m,i))
    if i!=6:return p
    bx,by=T[m][6][3];dy=FL-np.where(np.array(raw(m,6))[...,3].any(1))[0].max();ox,oy=bx-125+DX,by-177+dy   # guard px -> canvas
    a=np.array(p);h=G0[164:184,146:159];r,g,b=[h[...,j].astype(int) for j in range(3)]
    a[164+oy:184+oy,146+ox:159+ox][h[...,3]>0]=h[h[...,3]>0];return Image.fromarray(a)
def clip(m):
    g=Image.new('RGBA',(W,H));g.paste(canon(*load('w0_jab3'))[0],(DX,FL-242))
    k=[full(m,i) for i in range(7)];return [g,k[0],k[0],k[3],k[1],k[2],k[2],k[2],k[4],k[5],k[6],g]
if __name__=='__main__':
    for m in('jab1','jab2'):
        fr=clip(m);d=S+f'w/{m}f/';os.makedirs(d,exist_ok=True)
        for i,f in enumerate(fr):
            f.save(d+f'f_{i:02d}.png');a=np.array(f)[...,3];print(m,i,'low',np.where(a.any(1))[0].max(),'semi',((a>0)&(a<255)).sum(),'box',f.getbbox())
        for bg in BG:sheet(fr,4,bg,4,(110,78,370,304)).save(S+f'w/{m}_{bg}.png')
        sheet(fr,12,'white',1,(110,78,370,304)).save(S+f'w/{m}_strip.png')
