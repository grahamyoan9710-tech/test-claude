"""Jab 1 / jab 2, all 12 frames: guard, wind-up x2, smear, impact, follow-through x3, recovery x3, guard."""
import mkjab,mkb2,sys,os
from mkjab import *
SRC={('jab1',3):('c1b',3),('jab1',4):('r1a',3),('jab1',5):('r1a',5),('jab1',6):('r1a',7),
     ('jab2',3):('c2b',3),('jab2',4):('r2a',3),('jab2',5):('r2a',4),('jab2',6):('r2a',6)}
T['jab1']+=[((186,143),14,(177,134,197,154),(124,180),-6),((143,174),-36,(136,165,152,184),(113,180),-4),((132,176),-29,(124,167,140,185),(112,180),-2),((119,182),-24.5,(111,174,129,191),(112,180),0)]
T['jab2']+=[((166,157),2,(157,147,177,166),(118,178),-2),((158,149),27,(150,139,167,161),(128,174),3),((139,170),-20,(130,161,148,180),(118,176),1),((120,180),-23.5,(112,172,130,190),(113,178),0)]
ROLL={-20,-23.5}                               # jab 2: the wrist turns the edge back down on the way to guard
_r=mkb2.raw;_s=mkb2.sword
def raw(m,i):
    if (m,i) not in SRC:return _r(m,i)
    k,f=SRC[m,i];im=Image.open(R+f'tools/pixellab/pxa/h01/b2/{k}/f_{f:02d}.png').convert('RGBA')
    if (m,i)==('jab2',4):                  # far fist hides behind the near one
        a=np.array(im);a[130:151,166:]=0;a[130:144,158:]=0;im=Image.fromarray(a)
    return im
def sw(ang,g,**k):
    if ang in ROLL:k['flip']=False
    return _s(ang,g,**k)
mkb2.raw=raw;mkb2.sword=sw
def smear(m,start):
    """Crescent swept by the katana's tip: full behind the blade, thin and broken at its old end. Hard pixels, three tones."""
    lead=T[m][3][1];yy,xx=np.mgrid[0:260,0:260]-129.5;r=np.hypot(xx,yy);d=1 if start>lead else -1
    q=((np.degrees(np.arctan2(-yy,xx))-lead)*d+180)%360-180;q=q/abs(start-lead)
    th=np.where((q>-.02)&(q<1),60*np.clip(1-q,0,1)**1.2+1.5,0);e=(98.5-r)/np.maximum(th,1)
    on=(th>0)&(e>=0)&(e<1);lane=(r//4).astype(int);cut=np.array([1,.62,.9,.5,.8,.42,.7,.55])[lane%8]   # each lane ends at its own age
    on&=(q<cut)|(e<.3)
    o=np.zeros((260,260,4),np.uint8);o[on]=(122,16,40,255);o[on&(e<.68)]=(226,48,60,255);o[on&(e<.24+.25*np.clip(.35-q,0,1))]=(255,246,250,255);return Image.fromarray(o)
def full(m,i):
    p=pose(m,i)
    if i!=3:return p
    g=T[m][3][0];b=mkb2.gold(clean(raw(m,3)));dy=FL-np.where(np.array(b)[...,3].any(1))[0].max()
    t=Image.new('RGBA',(W,H));t.paste(smear(m,{'jab1':84,'jab2':-40}[m]),(g[0]+DX-130,g[1]+dy-130))
    a=np.array(t);a[np.array(p)[...,3]>0]=0;t=Image.fromarray(a);t.alpha_composite(p);return t   # never over the body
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
