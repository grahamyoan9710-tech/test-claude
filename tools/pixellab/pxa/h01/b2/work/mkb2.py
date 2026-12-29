"""Batch 2 key poses: body + scabbard (behind) + RotSprite base katana, near fist on top."""
from pick import *
from sword import sword,poly,s2x
from comp import SCAB,clean
W,H,DX,FL=400,400,72,300            # raw x + DX, feet on row FL; anchor x = 128+DX
def rot(im,deg,cx,cy):              # RotSprite about (cx,cy): Scale2x x3, rotate at 8x, mode downscale
    if not deg:return im
    a=np.array(im);pal,ix=np.unique(a.reshape(-1,4),axis=0,return_inverse=True);b=ix.reshape(a.shape[:2])
    for _ in range(3):b=s2x(b)
    r=np.array(Image.fromarray(b.astype(np.uint8)).rotate(deg,Image.NEAREST,center=(cx*8,cy*8),fillcolor=int(np.where(pal[:,3]==0)[0][0])))
    h,w=a.shape[:2];q=np.sort(r.reshape(h,8,w,8).transpose(0,2,1,3).reshape(h,w,64),2)
    n=np.array([(q==k).sum(2) for k in range(len(pal))]);return Image.fromarray(pal[n.argmax(0)])
# grip, blade angle, fist box, belt, scabbard tilt
T=dict(
 ftilt=[((159,140),100,(145,129,167,151),(122,176),0),((207,175),-30,(187,166,217,190),(128,176),-12),((172,173),-30,(150,164,181,184),(120,176),-5)],
 utilt=[((157,179),-37,(145,166,165,188),(97,172),0),((146,72),122,(129,62,161,84),(134,152),5),((100,70),138,(88,61,116,81),(139,154),5)],
 dtilt=[((147,179),-12,(130,166,151,190),(99,169),-5),((222,214),-3,(200,201,233,225),(125,172),0),((196,190),-12,(169,179,208,200),(138,178),-5)],
 nair=[((135,155),30,(120,146,143,170),(116,160),-15),((194,107),10,(177,98,203,115),(125,137),0),((207,123),-22,(182,113,215,132),(132,142),-12)],
 fair=[((130,47),105,(114,37,146,56),(141,130),0),((167,186),-97,(154,176,185,195),(97,124),-24),((162,215),-108,(148,196,182,227),(108,136),-35)],
 ledgeattack=[((204,152),62,(191,140,214,164),(110,170),0),((198,149),-3,(176,142,207,161),(130,179),-5),((189,198),-16,(166,187,198,209),(120,178),-10)],
 getupattack=[((174,148),25,(156,138,190,160),(112,166),-12),((213,206),-6,(194,193,224,219),(129,169),-15),((49,211),186,(38,197,70,226),(124,178),0)])
UP={'utilt'}
REACH={(m,i) for m in('ftilt','dtilt','nair','ledgeattack','getupattack') for i in(1,2)}|{('utilt',0),('dtilt',0),('fair',1),('fair',2),('ledgeattack',0),('getupattack',0)}
TROUSERS=[(18,14,24),(33,27,36),(50,43,51),(72,60,70)]
def gold(im):                       # one draw came back with lemon trim: back to the others' orange gold
    a=np.array(im).astype(int);r_,g_,b_=a[...,0],a[...,1],a[...,2];y=(a[...,3]>0)&(r_>150)&(g_>r_*.74)&(b_<g_*.55)
    a[...,1][y]=(g_[y]*.80).astype(int);return Image.fromarray(a.astype(np.uint8))
def navy(im):                       # one draw came back with navy trousers: back to the base black ones
    a=np.array(im).astype(int);r_,g_,b_=a[...,0],a[...,1],a[...,2];y=(a[...,3]>0)&(b_>r_*1.3)&(b_>g_*1.15)&(b_-r_>10)&(r_<90)
    y[:140]=0;l=a[...,:3].sum(2)[y];a[...,:3][y]=np.array(TROUSERS)[np.digitize(l,(75,115,165))];return Image.fromarray(a.astype(np.uint8))
SCALE={('fair',1):.87,('fair',2):.87}  # these two were drawn bigger than the rest (head 36 px wide, others 31)
def shrink(im,k,c=(128,150)):       # same idea as rot: Scale2x x3, then the most common colour of each source block
    a=np.array(im);a[a[...,3]==0]=0;pal,ix=np.unique(a.reshape(-1,4),axis=0,return_inverse=True);b=ix.reshape(a.shape[:2])
    for _ in range(3):b=s2x(b)
    n=8;t=lambda c0:np.clip((((np.arange(256*n)+.5)/n-c0)/k+c0)*8,0,2047).astype(int)
    q=b[np.ix_(t(c[1]),t(c[0]))].reshape(256,n,256,n).transpose(0,2,1,3).reshape(256,256,n*n)
    dark=pal[:,:3].astype(int).sum(1)<60;best=np.zeros((256,256),int);top=np.full((256,256),-1.)
    for j in range(len(pal)):       # outlines count 1.5x so that thin ones survive
        v=(q==j).sum(2)*(1.5 if dark[j] and pal[j,3] else 1);u=v>top;best[u]=j;top[u]=v[u]
    return Image.fromarray(pal[best])
def pose(m,i,parts=False):
    g,ang,f,belt,tilt=T[m][i]
    if (m,i) in SCALE:              # T is in the drawing's own coordinates
        z=lambda v,c:round((v-c)*SCALE[m,i]+c);g,belt=[(z(p[0],128),z(p[1],150)) for p in(g,belt)];f=(z(f[0],128),z(f[1],150),z(f[2],128),z(f[3],150))
    b=gold(clean(raw(m,i)));b=navy(b) if (m,i)==('nair',0) else b;b=shrink(b,SCALE[m,i]) if (m,i) in SCALE else b;low=np.where(np.array(b)[...,3].any(1))[0].max()
    dy=(FL-low) if m not in('nair','fair') else FL-242
    c=Image.new('RGBA',(W,H));c.paste(b,(DX,dy))
    sc=SCAB
    if (m,i)==('getupattack',2):sc=sc.transpose(0);k=(320-125,177)
    else:k=(125,177)
    sc=rot(sc,tilt,*k);s=Image.new('RGBA',(W,H));s.paste(sc,(belt[0]+DX-k[0],belt[1]+dy-k[1]))
    if (m,i)==('fair',1):s.paste((0,0,0,0),(belt[0]+DX+8,0,W,H))  # its mouth and tassel poked out around the sleeves
    w=sword(ang,(130,130),W=260,H=260,flip=m in UP or (m,i)==('getupattack',2))  # small tile: the full canvas at 8x needs over 1 GB
    t=Image.new('RGBA',(W,H));t.paste(w,(g[0]+DX-130,g[1]+dy-130));w=t
    if (m,i) in REACH:  # arms stretched along the handle: the sleeves hide its back half and the pommel
        yy,xx=np.mgrid[0:H,0:W];t=np.radians(ang);u=(xx-g[0]-DX)*np.cos(t)-(yy-g[1]-dy)*np.sin(t);a=np.array(w);a[(u<-7)&((np.array(c)[...,3]>0)|(i==1 and m=='dtilt'))]=0;w=Image.fromarray(a)
    o=Image.new('RGBA',(W,H))
    for q in(s,c,w):o.alpha_composite(q)
    a=np.array(c);x0,y0,x1,y1=f;k=np.zeros_like(a);sl=(slice(y0+dy,y1+dy),slice(x0+DX,x1+DX));k[sl]=a[sl]
    # keep only glove/skin in the box: sleeves (white, gold, lilac) stay under the handle
    r,gg,bb=[k[...,j].astype(int) for j in range(3)];l=r+gg+bb
    glove=(l<270)&(abs(r-gg)<34);skin=(r>150)&(r-bb>25)&(r-bb<115)&(gg>90)
    k[~(glove|skin)]=0;o.alpha_composite(Image.fromarray(k));return o
if __name__=='__main__':
    ms=list(T);P={(m,i):pose(m,i) for m in ms for i in range(3)}
    for (m,i),p in P.items():p.save(S+f'w/p_{m}_{i}.png')
    for bg,c in(('white',(255,255,255,255)),('dark',(24,20,34,255)),('magenta',(255,0,255,255))):
        o=Image.new('RGBA',(W*3,H*7),c)
        for r,m in enumerate(ms):
            for i in range(3):o.alpha_composite(P[m,i],(i*W,r*H))
        o.save(S+f'w/b2_{bg}.png')
    o=Image.open(S+'w/b2_white.png');o.crop((0,0,1200,H*4)).resize((1800,H*6),0).save(S+'w/v1.png');o.crop((0,H*4,1200,H*7)).resize((1800,H*9//2),0).save(S+'w/v2.png')
