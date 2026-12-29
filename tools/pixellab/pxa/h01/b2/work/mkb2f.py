"""Batch 2, full clips: guard / fall -> in-betweens -> approved key poses -> recovery easing into the guard."""
import mkb2,sys
from mkb2 import *
P2=R+'tools/pixellab/pxa/h01/b2/'
OFF=30                                         # air moves are drawn 30 px lower than the fall pose: paste the fall pose lower, import with the anchor 30 px lower
def pix(k,f):return Image.open(P2+f'{k}/f_{f:02d}.png').convert('RGBA')
_p=np.array(pix('r1a',7))[174:191,111:129];_r,_g,_b=[_p[...,j].astype(int) for j in range(3)]
FK=(_p[...,3]>0)&(((_r+_g+_b<270)&(abs(_r-_g)<34))|((_r>150)&(_r-_b>25)&(_r-_b<115)&(_g>90)))
G0=np.array(canon(*load('w0_jab3'),W=256,H=256)[0])
def tidy(im):
    a=np.array(im);p=np.pad(a[...,3]>0,1).astype(int);n=sum(np.roll(p,(u,v),(0,1)) for u in(-1,0,1) for v in(-1,0,1) if u or v)[1:-1,1:-1]
    a[n==0]=0;return Image.fromarray(a)
# name: (folder, frame), grip, angle, fist box half-size, belt, tilt, options
#  f edge flipped, r handle's back half under the sleeves, p closed fist pasted, a air, m mirrored scabbard, h guard's far hand, s no scabbard mouth, n no scabbard; optional last item = boxes (x0,y0,x1,y1) erased from the body
I=dict(
 ft1=(('ib_ftin_1',2),(127,162),35,10,(125,175),0,'p'),ft2=(('ib_ftin_1',3),(157,138),88,11,(122,176),0,''),
 ftc=(('ib_ftcut_2',3),(207,180),22,11,(136,174),-8,'r'),
 ftr1=(('ib_ftrec_1',2),(145,175),-29,10,(122,176),-3,'p'),ftr2=(('ib_ftrec_1',3),(130,176),-27,10,(123,177),-2,'p'),ftr3=(('ib_ftrec_1',4),(120,177),-25,10,(124,177),-1,'p'),ftr4=(('ib_ftrec_1',5),(112,179),-23,10,(125,177),0,'ph'),
 ut1=(('ib_utin_2',2),(146,180),-29,10,(112,175),0,'r'),ut2=(('ib_utin_1',3),(153,178),-35,10,(100,173),0,'rf'),
 utc=(('ib_utcut_2',2),(183,127),25,11,(128,157),3,'rf'),
 utr1=(('ib_utrec_1',1),(162,112),75,10,(136,158),4,'f'),utr2=(('ib_utrec_1',2),(145,151),28,10,(130,168),2,'pf'),utr3=(('ib_utrec_1',3),(124,171),-8,10,(126,175),0,'p'),utr4=(('ib_utrec_1',4),(117,175),-19,10,(125,177),0,'ph'),
 dt1=(('ib_dtin_1',2),(133,179),-19,10,(118,174),0,'p'),dt2=(('ib_dtin_1',3),(145,179),-14,11,(106,171),-3,'r'),
 dtc=(('ib_dtcut_1',3),(219,213),-6,11,(125,173),0,'r'),
 dtr1=(('ib_dtrec_2',2),(168,187),-15,10,(133,181),-4,'p'),dtr2=(('ib_dtrec_2',3),(154,184),-18,10,(129,180),-2,'p'),dtr3=(('ib_dtrec_2',4),(128,181),-20,10,(126,179),-1,'p'),dtr4=(('ib_dtrec_2',5),(116,180),-21,10,(125,178),0,'ph',[(81,161,90,170)]),
 na1=(('ib_nacut_2',1),(146,135),42,10,(120,155),-10,'a'),na2=(('ib_nacut_2',2),(154,115),30,10,(122,147),-5,'a'),na3=(('ib_nacut_2',3),(152,111),20,10,(125,140),0,'a'),
 nr1=(('ib_narec_1',6),(172,133),-18,10,(128,150),-10,'ar'),nr2=(('ib_narec_1',7),(152,147),-12,10,(124,155),-8,'a'),nr3=(('ib_narec_2',6),(147,149),-6,10,(122,158),-5,'a'),nr4=(('ib_narec_2',7),(128,157),2,10,(118,165),0,'a'),
 fa1=(('ib_fain_1',1),(150,142),35,10,(122,158),0,'a'),fa2=(('ib_fain_2',1),(163,110),72,10,(130,146),0,'a'),
 fac2=(('ib_facut_2',3),(180,146),-40,10,(122,134),-10,'ar'),
 far1=(('ib_farec_2',4),(150,182),-88,10,(116,150),-22,'a'),far2=(('ib_farec_2',5),(133,166),-55,10,(116,158),-12,'a'),far3=(('ib_farec_2',6),(125,161),-25,10,(117,162),-6,'a'),far4=(('ib_farec_2',7),(127,158),-5,10,(118,164),-2,'a'),
 le1=(('ib_lein_1',1),(182,198),-12,10,(118,180),-8,'r'),le2=(('ib_lein_2',2),(200,161),35,11,(112,173),-3,'r'),
 lec=(('ib_lecut_1',1),(163,153),28,10,(120,175),-3,'r'),
 ler1=(('ib_lerec_2',2),(165,192),-18,10,(122,179),-6,'p'),ler2=(('ib_lerec_2',3),(145,187),-19,10,(124,179),-4,'p'),ler3=(('ib_lerec_2',4),(125,182),-20,10,(125,178),-2,'p'),ler4=(('ib_lerec_2',5),(112,180),-21,10,(125,178),0,'ph'),
 ge1=(('ib_gein_1',1),(135,209),8,10,(120,222),0,'rn',[(126,185,141,201),(141,196,149,206)]),ge2=(('ib_gein_1',2),(134,209),10,10,(115,215),0,'r',[(136,181,160,203)]),ge3=(('ib_gein_1',3),(135,191),14,10,(112,195),-8,'p'),ge4=(('ib_gein_1',4),(133,166),20,10,(112,175),-10,'p'),
 get1=(('ib_geturn_1',1),(196,208),-4,10,(128,170),-10,'r'),get2=(('ib_geturn_1',2),(62,212),190,11,(125,180),0,'rfm'),
 ger1=(('ib_gerec_2',3),(97,190),-12,10,(128,178),0,'p'),ger2=(('ib_gerec_2',4),(105,182),-18,10,(127,178),0,'p'),ger3=(('ib_gerec_2',5),(104,180),-20,10,(126,177),0,'ph'),
)
def ib(n):
    (k,fr),g,ang,h,belt,tilt,o=I[n][:7];b=gold(clean(pix(k,fr)));a=np.array(b)
    if len(I[n])>7:
        for x0,y0,x1,y1 in I[n][7]:a[y0:y1,x0:x1]=0
    x,y=g[0]-9,g[1]-8
    if 'p' in o:a[y:y+17,x:x+18][FK]=_p[FK]
    b=Image.fromarray(a);low=np.where(a[...,3].any(1))[0].max();dy=FL-242 if 'a' in o else FL-low
    c=Image.new('RGBA',(W,H));c.paste(b,(DX,dy))
    kx=(195,177) if 'm' in o else (125,177);sc=rot(SCAB.transpose(0) if 'm' in o else SCAB,tilt,*kx)
    s=Image.new('RGBA',(W,H));s.paste(sc,(belt[0]+DX-kx[0],belt[1]+dy-kx[1]))
    if 'n' in o:s=Image.new('RGBA',(W,H))
    if 's' in o:s.paste((0,0,0,0),(belt[0]+DX+8,0,W,H))
    w=Image.new('RGBA',(W,H));w.paste(sword(ang,(130,130),W=260,H=260,flip='f' in o),(g[0]+DX-130,g[1]+dy-130))
    if 'r' in o:
        yy,xx=np.mgrid[0:H,0:W];t=np.radians(ang);u=(xx-g[0]-DX)*np.cos(t)-(yy-g[1]-dy)*np.sin(t);q=np.array(w);q[(u<-7)&(np.array(c)[...,3]>0)]=0;w=Image.fromarray(q)
    z=Image.new('RGBA',(W,H))
    for q in(s,c,w):z.alpha_composite(q)
    q=np.array(c);m=np.zeros_like(q)
    if 'p' in o:
        v=m[y+dy:y+dy+17,x+DX:x+DX+18];v[FK]=_p[FK]
    else:
        sl=(slice(g[1]-h+dy,g[1]+h+dy),slice(g[0]-h+DX,g[0]+h+DX));m[sl]=q[sl];r,gg,bb=[m[...,j].astype(int) for j in range(3)]
        m[~(((r+gg+bb<270)&(abs(r-gg)<34))|((r>150)&(r-bb>25)&(r-bb<115)&(gg>90)))]=0
    z.alpha_composite(Image.fromarray(m));z=tidy(z)
    if 'h' in o:
        q=np.array(z);e=G0[164:184,146:159];ox,oy=belt[0]-125+DX,belt[1]-177+dy;q[164+oy:184+oy,146+ox:159+ox][e[...,3]>0]=e[e[...,3]>0];z=Image.fromarray(q)
    return z
g=Image.new('RGBA',(W,H));g.paste(canon(*load('w0_jab3'))[0],(DX,FL-242))
F=Image.new('RGBA',(W,H));F.paste(canon(*load('w0_fall'))[0],(DX,FL-242+OFF))
CL=dict(
 ftilt=['g','ft1','ft2',0,0,0,0,'ftc',1,1,2,2,'ftr1','ftr2','ftr3','ftr4','g'],
 utilt=['g','ut1','ut2',0,0,0,0,'utc',1,1,2,2,'utr1','utr2','utr3','utr4','g'],
 dtilt=['g','dt1','dt2',0,0,0,0,'dtc',1,1,2,2,'dtr1','dtr2','dtr3','dtr4','g'],
 nair=['F',0,0,0,0,'na1','na2','na3',1,1,2,2,'nr1','nr2','nr4','F'],
 fair=['F','fa1','fa2',0,0,0,0,'fac2',1,1,2,2,'far1','far2','far3','far4','F'],
 ledgeattack=['le1','le1','le2',0,0,0,0,'lec',1,1,2,2,'ler1','ler2','ler3','ler4','g'],
 getupattack=['ge1','ge2','ge3','ge4',0,0,0,0,1,'get1','get2',2,2,'ger1','ger2','ger3','g'])
def clip(m):
    C={};o=[]
    for k in CL[m]:
        if k not in C:C[k]=g if k=='g' else F if k=='F' else tidy(pose(m,k)) if isinstance(k,int) else ib(k)
        o.append(C[k])
    return o
if __name__=='__main__':
    for m in sys.argv[1:] or CL:
        fr=clip(m);d=S+f'w/{m}f/';os.makedirs(d,exist_ok=True);u=[]
        for i,f in enumerate(fr):
            f.save(d+f'f_{i:02d}.png');a=np.array(f)[...,3];bb=f.getbbox()
            print(m,i,CL[m][i],'low',np.where(a.any(1))[0].max(),'semi',((a>0)&(a<255)).sum(),'box',bb)
            if i==0 or CL[m][i]!=CL[m][i-1]:u.append(f)
        L=[min(f.getbbox()[j] for f in fr) for j in(0,1)]+[max(f.getbbox()[j] for f in fr) for j in(2,3)]
        for bg in BG:sheet(u,4,bg,4,L).save(S+f'w/{m}_{bg}.png')
        sheet(u,5,'white',2,L).save(S+f'w/{m}_v.png')
