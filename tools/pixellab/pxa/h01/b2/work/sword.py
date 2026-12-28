from lib import *
import math
from PIL import ImageDraw
BLADE=[(42,26),(50,29.5),(60,35),(70,39.5),(80,44),(90,49),(100,53),(110,57),(117,58),(119,59.5),(118,61),(113,63),(106,63),(100,60.5),(90,56.5),(80,52.5),(70,47.5),(60,42.8),(50,37),(43,33),(40,31)]
TSUBA=[(36,18),(39.5,18.5),(40,22),(42,25),(41.5,28),(39,30),(35,33),(30,32.5),(29,30),(31,25),(33,21)]
OUT=(3,0,14,255)
def poly(size,pts):
    m=Image.new('L',(size[0]*8,size[1]*8));ImageDraw.Draw(m).polygon([(x*8,y*8) for x,y in pts],fill=255)
    return np.array(m.resize(size,Image.BOX))>=128
def cut():
    g=np.array(Image.open(R+'tools/pixellab/pxa/base/h01_w0guard256.png').convert('RGBA').crop((72,160,196,228)));sz=(124,68)
    def lum(a):return a[...,:3].astype(int).sum(-1)
    o=np.zeros_like(g)
    m=poly(sz,BLADE)|poly(sz,TSUBA);o[m]=g[m]
    # close the outline where the base sword lies over the coat
    p=np.pad(m,1);inner=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:]
    edge=m&~inner;o[edge]=OUT
    # handle: shaft copied forward through the (hidden) fist
    H=[(2.5,6),(8.5,5.5),(10,8),(23,16.8),(23,21.8),(16,17.5),(9,13.5),(4,13.5),(2,11)]
    h=np.zeros_like(g);hm=poly(sz,H);h[hm]=g[hm]
    p=np.pad(hm,1);inn=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:];h[hm&~inn]=OUT
    seg=h.copy();seg[:,:12]=0;seg[:,22:]=0
    for k in(1,):
        s=np.zeros_like(seg);s[7*k:,10*k:]=seg[:-7*k,:-10*k];q=(o[...,3]==0)&(s[...,3]>0);o[q]=s[q]
    h[:,22:]=0;q=(h[...,3]>0)&(o[...,3]==0);o[q]=h[q]
    return o
BASE=cut();GRIP=(27.5,22.0);TIP=(118.0,60.0);AX=math.degrees(math.atan2(TIP[1]-GRIP[1],TIP[0]-GRIP[0]))
def s2x(a):
    p=np.pad(a,((1,1),(1,1)),mode='edge');B=p[:-2,1:-1];H=p[2:,1:-1];D=p[1:-1,:-2];F=p[1:-1,2:]
    c=(B!=H)&(D!=F);o=np.repeat(np.repeat(a,2,0),2,1)
    o[::2,::2]=np.where(c&(D==B),D,a);o[::2,1::2]=np.where(c&(B==F),F,a);o[1::2,::2]=np.where(c&(D==H),D,a);o[1::2,1::2]=np.where(c&(H==F),F,a)
    return o
def sword(angle,at,W=320,H=256,flip=False):
    """angle: blade direction, degrees, 0 = toward the foe, 90 = up. at = grip point (px). flip mirrors the cutting edge."""
    a=BASE;pal,idx=np.unique(a.reshape(-1,4),axis=0,return_inverse=True);idx=idx.reshape(a.shape[:2])
    z=int(np.where(pal[:,3]==0)[0][0]);b=idx
    for _ in range(3): b=s2x(b)
    yy,xx=np.mgrid[0:H*8,0:W*8];x=(xx+.5)/8-at[0];y=(yy+.5)/8-at[1]
    t=math.radians(angle);u=x*math.cos(t)-y*math.sin(t);v=x*math.sin(t)+y*math.cos(t)   # u along blade, v = right-hand side of it (edge)
    if flip:v=-v
    s=math.radians(AX);X=GRIP[0]+u*math.cos(s)-v*math.sin(s);Y=GRIP[1]+u*math.sin(s)+v*math.cos(s)
    X=np.floor(X*8).astype(int);Y=np.floor(Y*8).astype(int);ok=(X>=0)&(Y>=0)&(X<b.shape[1])&(Y<b.shape[0])
    r=np.full(X.shape,z);r[ok]=b[Y[ok],X[ok]]
    r=r.reshape(H,8,W,8).transpose(0,2,1,3).reshape(H,W,64)
    out=np.zeros((H,W,4),np.uint8);busy=(r!=z).sum(-1)>=30
    for i,j in zip(*np.where(busy)):
        q=r[i,j];q=q[q!=z];c=np.bincount(q);out[i,j]=pal[c.argmax()]
    return Image.fromarray(out)
# --- blade pass: same base pixels, but the outline is rebuilt closed and the temper is resampled without speckle
def _blade_src():
    a=BASE.astype(float);m=poly((124,68),BLADE)&(BASE[...,3]>0);dark=BASE[...,:3].astype(int).sum(-1)<110
    good=m&~dark&~((a[...,0]>215)&(a[...,1]-a[...,2]>15));c=a[...,:3].copy();ys,xs=np.where(good)
    for y in range(68):                           # bleed the inner colours over the outline
        for x in range(124):
            if not good[y,x]:
                k=((ys-y)**2+(xs-x)**2).argmin();c[y,x]=a[ys[k],xs[k],:3]
    q=np.unique(BASE[good][:,:3],axis=0,return_counts=True);return vmed(c),q[0]
def vmed(c):                                      # 3x3 vector median: removes single-pixel speckle, keeps edges
    o=c.copy()
    for y in range(1,c.shape[0]-1):
        for x in range(1,c.shape[1]-1):
            n=c[y-1:y+2,x-1:x+2].reshape(-1,3);o[y,x]=n[np.abs(n[:,None]-n[None]).sum((1,2)).argmin()]
    return o
BSRC,BPAL=_blade_src()
def blade(angle,at,W,H,flip):
    yy,xx=np.mgrid[0:H*4,0:W*4];x=(xx+.5)/4-at[0];y=(yy+.5)/4-at[1]
    t=math.radians(angle);u=x*math.cos(t)-y*math.sin(t);v=x*math.sin(t)+y*math.cos(t)
    if flip:v=-v
    s=math.radians(AX);X=GRIP[0]+u*math.cos(s)-v*math.sin(s);Y=GRIP[1]+u*math.sin(s)+v*math.cos(s)
    ok=(X>=0)&(Y>=0)&(X<124)&(Y<68)
    P=Image.new('L',(124*8,68*8));ImageDraw.Draw(P).polygon([(a*8,b*8) for a,b in BLADE],fill=1);P=np.array(P)
    Xi=np.clip((X*8).astype(int),0,991);Yi=np.clip((Y*8).astype(int),0,543)
    cov=(P[Yi,Xi]*ok).reshape(H,4,W,4).sum((1,3));m=cov>=8
    c=BSRC[np.clip(Y.astype(int),0,67),np.clip(X.astype(int),0,123)].reshape(H,4,W,4,3).transpose(0,2,1,3,4).reshape(H,W,16,3)
    o=np.zeros((H,W,4),np.uint8)
    for i,j in zip(*np.where(m)):n=c[i,j];o[i,j,:3]=n[np.abs(n[:,None]-n[None]).sum((1,2)).argmin()];o[i,j,3]=255
    p=np.pad(m,1);inn=p[:-2,1:-1]&p[2:,1:-1]&p[1:-1,:-2]&p[1:-1,2:];o[m&~inn]=OUT
    return o
_rot=sword
def sword(angle,at,W=320,H=256,flip=False):
    r=np.array(_rot(angle,at,W,H,flip));b=blade(angle,at,W,H,flip)
    # drop the RotSprite blade (everything past the guard), keep guard and handle on top
    yy,xx=np.mgrid[0:H,0:W];t=math.radians(angle);u=(xx+.5-at[0])*math.cos(t)-(yy+.5-at[1])*math.sin(t)
    r[u>15.5]=0;o=Image.fromarray(b);o.alpha_composite(Image.fromarray(r));return o
if __name__=='__main__':
    fr=[Image.fromarray(BASE)];c=Image.new('RGBA',(320,256));c.paste(fr[0],(100,90));L=[c]
    for a,f in((90,0),(115,0),(-5,0),(-AX,0),(60,1)):L.append(sword(a,(150,150),flip=f))
    sheet(L,3,'white',5,(110,40,250,210)).save(S+'w/swt.png');print(AX)
