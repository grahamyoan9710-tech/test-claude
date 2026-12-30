"""Batch 4 full clips: approved poses + PixelLab in-betweens, each drawing with its length in game ticks (60/s)."""
import sys,os
from mkb4 import *
IB=O+'ib_{}/f_{:02d}.png'
bx=lambda x,y,w=10,h=10:(x-w,y-h,x+w,y+h)
def cut(x,y,ang,belt,tilt,fl,w=10,h=10):return ('cut',(x,y),ang,bx(x,y,w,h),belt,tilt,fl)
F={ # (in-between, frame): grip, blade angle, belt anchor, scabbard tilt, edge flip, in the drawing's own px
 ('usin_2',2):cut(106,176,212,(137,171),5,0),
 ('uscut_1',2):cut(100,156,225,(132,165),4,0),
 ('uscut_2',3):cut(154,139,-45,(138,162),8,1),
 ('usrise_2',1):cut(179,75,70,(145,146),10,1),
 ('usrec_2',1):cut(170,71,72,(144,127),12,1),
 ('usrec_2',2):cut(159,118,38,(134,138),10,0),
 ('usrec_2',5):cut(129,143,18,(134,143),14,0),
 ('uarec_2',2):cut(211,136,-6,(144,155),4,0),
 ('uarec_2',4):cut(205,137,-14,(143,154),5,0),
 ('uarec_2',5):cut(188,144,-8,(137,159),8,0),
 ('uarec_2',6):cut(158,152,4,(136,158),11,0),
 ('uarec_2',7):cut(129,157,14,(133,156),14,0),
 ('dain_2',2):cut(112,81,115,(138,138),8,0),
 ('uarec_2',1):cut(214,136,35,(143,156),4,0),
 ('dafall_1',2):cut(195,150,-44,(141,150),-4,0),
 ('darec_1',3):cut(187,132,-45,(140,145),-12,0),
 ('darec_1',5):cut(187,132,-45,(140,145),-12,0),
 ('darec_2',5):cut(176,129,-52,(140,146),-9,0),
 ('darec_2',6):cut(142,152,-15,(136,152),2,0),
 ('darec_2',7):cut(127,157,10,(132,156),12,0),
 ('dsup_2',2):cut(186,193,-14,(134,172),10,0),
 ('dsrec_2',2):cut(157,179,-20,(133,163),11,0),
 ('dsrec_2',4):cut(122,179,-22,(128,163),14,0),
 ('fsin_2',1):cut(124,127,200,(140,135),4,1),
 ('fspull_1',2):cut(116,127,205,(141,133),6,1),
 ('fsthrow_2',2):cut(107,130,192,(136,128),2,1),
 ('fsrec_2',3):cut(128,130,178,(126,146),-20,1),
 ('fsrec_2',4):cut(126,133,212,(125,149),0,1),
 ('fsrec_2',5):cut(127,150,-38,(128,155),10,0),
}
HID='hidden'
C=dict(
 usmash=[('guard',2),(('usin_2',2),1),(0,3),(('uscut_1',2),1),(('uscut_2',3),1),(1,5),(('usrise_2',1),2),(2,6),(('usrec_2',1),3),(('usrec_2',2),3),(('usrec_2',5),3),('fall',4)],
 uair=[('fall',1),(0,2),(HID,3),(2,5),(('uarec_2',2),3),(('uarec_2',4),3),(('uarec_2',5),3),(('uarec_2',6),3),(('uarec_2',7),3),('fall',4)],
 dair=[('fall',1),(('dain_2',2),2),(0,4),(('uarec_2',1),1),(1,5),(('dafall_1',2),3),(2,3),(('darec_1',3),3),(('darec_1',5),3),(('darec_1',3),3),(2,3),(('darec_1',3),3),(('darec_1',5),3),(('darec_2',5),2),(('darec_2',6),3),(('darec_2',7),3),('fall',3)],
 dsmash=[('guard',1),(0,4),(('dsup_2',2),3),(1,4),(('dsrec_2',2),3),(('dsrec_2',4),3),('guard',6)],
 fsmash=[('fall',2),(('fsin_2',1),3),(0,5),(('fspull_1',2),2),(1,5),(('fsthrow_2',2),3),(2,5),(('fsrec_2',3),2),(('fsrec_2',4),2),(('fsrec_2',5),2),('fall',3)])
LEN=dict(usmash=34,uair=30,dair=48,dsmash=24,fsmash=34)
HIT=dict(usmash=[(1,8,12)],uair=[(2,6,10)],dair=[(1,8,12)],dsmash=[(0,1,4)],fsmash=[(0,5,9),(1,12,15),(2,20,23)])   # drawing, first and last hit tick
def spans(m):                       # (drawing, first tick, last tick)
    t=0;o=[]
    for d,n in C[m]:o.append((d,t,t+n-1));t+=n
    return o
for m in C:
    s=spans(m);assert s[-1][2]==LEN[m]-1,(m,s[-1])
    assert C[m][-1][0]==('guard' if m=='dsmash' else 'fall') and C[m][0][0]==('guard' if m in('usmash','dsmash') else 'fall')
    for d,a,b in HIT[m]:assert any(x==d and p<=a and q>=b and p==a for x,p,q in s),(m,d)
WARM={(33,27,36):(35,24,43),(72,60,70):(70,53,67),(50,43,51):(51,35,56)}   # two in-betweens came back with neutral grey trousers
def draw(m,d):
    if d==HID:return layer()
    if d=='guard':c=layer();c.paste(canon(*load('w0_jab3'))[0],(DX,FL-242));return c
    if d=='fall':c=layer();c.paste(canon(*load('w0_fall'))[0],(DX,FL-242+30));return c   # height of the batch 2 air clips
    if isinstance(d,int):return Image.open(O+f'keys/{m}_{d}.png')
    b=gold(clean(Image.open(IB.format(*d))))
    if d[0] in('dain_2','fsin_2'):b.putdata([WARM.get(p[:3],p[:3])+p[3:] for p in b.getdata()])
    return build(b,F[d],d[0][:4] not in('usin','uscu','dsup','dsre'))
if __name__=='__main__':
    for m in(sys.argv[1:] or C):
        os.makedirs(S+f'w/c4/{m}',exist_ok=True)
        for i,(d,n) in enumerate(C[m]):
            z=draw(m,d)
            if isinstance(d,tuple):z=fix(z,f'{m} {i} {d}')
            z.save(S+f'w/c4/{m}/f_{i:02d}.png')
