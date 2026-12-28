"""Batch 2 key poses: body + scabbard (behind) + RotSprite base katana, near fist on top."""
from pick import *
from sword import sword,poly,s2x
from comp import SCAB,clean
W,H,DX,FL=400,360,72,300            # raw x + DX, feet on row FL; anchor x = 128+DX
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
 utilt=[((108,168),-150,(97,157,121,178),(139,178),0),((146,72),122,(129,62,161,84),(134,152),5),((100,70),138,(88,61,116,81),(139,154),5)],
 dtilt=[((166,145),110,(152,133,177,153),(133,180),0),((209,134),0,(185,126,221,142),(125,163),-5),((196,190),-12,(169,179,208,200),(138,178),-5)],
 nair=[((167,98),100,(150,87,177,115),(125,140),0),((194,107),10,(177,98,203,115),(125,137),0),((207,123),-22,(182,113,215,132),(132,142),-12)],
 fair=[((130,47),105,(114,37,146,56),(141,130),0),((149,187),-98,(134,180,161,196),(110,120),-40),((166,183),-112,(156,174,181,192),(121,113),-35)],
 ledgeattack=[((157,137),100,(139,129,164,151),(130,180),0),((198,149),-3,(176,142,207,161),(130,179),-5),((189,198),-16,(166,187,198,209),(120,178),-10)],
 getupattack=[((154,157),95,(140,150,164,170),(131,180),0),((213,206),-6,(194,193,224,219),(129,169),-15),((49,211),186,(38,197,70,226),(124,178),0)])
UP={'utilt'}
REACH={(m,i) for m in('ftilt','dtilt','nair','ledgeattack','getupattack') for i in(1,2)}
def gold(im):                       # one draw came back with lemon trim: back to the others' orange gold
    a=np.array(im).astype(int);r_,g_,b_=a[...,0],a[...,1],a[...,2];y=(a[...,3]>0)&(r_>150)&(g_>r_*.74)&(b_<g_*.55)
    a[...,1][y]=(g_[y]*.80).astype(int);return Image.fromarray(a.astype(np.uint8))
def pose(m,i,parts=False):
    g,ang,f,belt,tilt=T[m][i];b=gold(clean(raw(m,i)));low=np.where(np.array(b)[...,3].any(1))[0].max()
    dy=(FL-low) if m not in('nair','fair') else FL-242
    c=Image.new('RGBA',(W,H));c.paste(b,(DX,dy))
    sc=SCAB
    if (m,i)==('getupattack',2):sc=sc.transpose(0);k=(320-125,177)
    else:k=(125,177)
    sc=rot(sc,tilt,*k);s=Image.new('RGBA',(W,H));s.paste(sc,(belt[0]+DX-k[0],belt[1]+dy-k[1]))
    w=sword(ang,(130,130),W=260,H=260,flip=m in UP or (m,i)==('getupattack',2))  # small tile: the full canvas at 8x needs over 1 GB
    t=Image.new('RGBA',(W,H));t.paste(w,(g[0]+DX-130,g[1]+dy-130));w=t
    if (m,i) in REACH:  # arms stretched along the handle: the sleeves hide its back half and the pommel
        yy,xx=np.mgrid[0:H,0:W];t=np.radians(ang);u=(xx-g[0]-DX)*np.cos(t)-(yy-g[1]-dy)*np.sin(t);a=np.array(w);a[(u<-7)&(np.array(c)[...,3]>0)]=0;w=Image.fromarray(a)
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
