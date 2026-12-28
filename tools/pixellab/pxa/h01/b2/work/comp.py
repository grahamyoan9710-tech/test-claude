from lib import *
from sword import sword,poly,OUT
import glob
B=R+'tools/pixellab/pxa/h01/b1/'
G=np.array(canon(*load('w0_jab3'))[0])
def scab():
    o=np.zeros_like(G)
    L=poly((320,256),[(54,186),(66,185),(85,182),(92,180),(94,180),(94,191),(86,192),(72,195),(56,197)])
    T=poly((320,256),[(154,167),(164,163),(173,163),(173,174),(168,175),(168,201),(158,201),(158,176),(154,177)])
    m=(L|T)&(G[...,3]>0)
    # keep tassel/scabbard only (coat hem touches the tassel column at the bottom-left)
    o[m]=G[m]
    for x in range(91,157):
        dy=round((x-90)*-16/67)
        for y in range(182,194):
            if G[y,90,3] and o[y+dy,x,3]==0:o[y+dy,x]=G[y,90]
    return Image.fromarray(o)
SCAB=scab()
def clean(im):
    a=np.array(im.convert('RGBA')).astype(int);r,g,b,al=a[...,0],a[...,1],a[...,2],a[...,3]
    # PixelLab debris: grey-green pixels, never in Hakuen's palette
    bad=(al<128)|((g>=r-4)&(g>b+3)&(r+g+b>60)&(r+g+b<560))
    bad|=(abs(r-g)<14)&(g>=b-4)&(r+g+b>110)&(r+g+b<560)
    keep=~bad
    out=np.zeros(a.shape,np.uint8);out[keep]=a[keep];out[keep,3]=255
    # drop islands < 12 px
    from collections import deque
    H,W=keep.shape;seen=np.zeros_like(keep)
    for i,j in zip(*np.where(keep)):
        if seen[i,j]:continue
        q=deque([(i,j)]);seen[i,j]=1;c=[]
        while q:
            y,x=q.popleft();c.append((y,x))
            for dy in(-1,0,1):
                for dx in(-1,0,1):
                    u,v=y+dy,x+dx
                    if 0<=u<H and 0<=v<W and keep[u,v] and not seen[u,v]:seen[u,v]=1;q.append((u,v))
        if len(c)<12:
            for p in c:out[p]=0
    # 1-px holes inside the body: fill with a neighbour
    k=out[...,3]>0;p=np.pad(k,1);n=p[:-2,1:-1].astype(int)+p[2:,1:-1]+p[1:-1,:-2]+p[1:-1,2:]
    for i,j in zip(*np.where(~k&(n>=3))):
        if 0<i<H-1 and 0<j<W-1:
            for u,v in((i-1,j),(i+1,j),(i,j-1),(i,j+1)):
                if k[u,v]:out[i,j]=out[u,v];break
    return Image.fromarray(out)
def frame(src,i,grip,ang,fist,sc=(0,0),flip=False,floor=242,dx=0,behind=False,erase=()):
    b=clean(Image.open(sorted(glob.glob(B+src+'/f_*.png'))[i]))
    low=np.where(np.array(b)[...,3].any(1))[0].max()
    c=Image.new('RGBA',(320,256));dy=floor-low;c.paste(b,(10+dx,dy))
    e=np.array(c)
    for p in erase:e[poly((320,256),[(x+dx,y) for x,y in p])]=0
    c=Image.fromarray(e)
    o=Image.new('RGBA',(320,256))
    s=Image.new('RGBA',(320,256));s.paste(SCAB,(sc[0]+dx,sc[1]));o.alpha_composite(s)
    w=sword(ang,(grip[0]+10+dx,grip[1]+dy),flip=flip)
    for q in((w,c) if behind else (c,w)):o.alpha_composite(q)
    f=np.array(c);f[~poly((320,256),[(x+10+dx,y+dy) for x,y in fist])]=0
    o.alpha_composite(Image.fromarray(f));return o
def disc(x,y,r):
    import math;return [(x+r*math.cos(t*.5236),y+r*math.sin(t*.5236)) for t in range(12)]
