# Finds the blade PixelLab drew, removes it, and paints the approved katana (katana.py) in its place.
import math,sys,numpy as np
from PIL import Image
import katana
def isblade(a):  # PixelLab's lavender steel + its dark outline
    r,g,b,al=[a[...,i].astype(int) for i in range(4)]
    return (al>0)&(((b>g+12)&(r>g+12)&(r<250)&(g<225))|((r+g+b<160)&(b>=r-8)))
def local(ang,shape):
    d=(math.cos(math.radians(ang)),-math.sin(math.radians(ang))); n=(d[1],-d[0])
    return d,n
def fit(img,grip0,ang0,rg=10,ra=14):
    a=np.array(img);bl=isblade(a);op=a[...,3]>0;H,W=bl.shape
    best=(-1e9,None)
    us=np.arange(8,katana.BLADE,1.0)
    for ang in np.arange(ang0-ra,ang0+ra+0.1,1.5):
        d,n=local(ang,None)
        for vo in (-1,0,1):
            px=(us[:,None]*d[0]+vo*n[0]); py=(us[:,None]*d[1]+vo*n[1])
            for gx in range(int(grip0[0])-rg,int(grip0[0])+rg+1,2):
                for gy in range(int(grip0[1])-rg,int(grip0[1])+rg+1,2):
                    X=(gx+5*d[0]+px).astype(int).ravel();Y=(gy+5*d[1]+py).astype(int).ravel()
                    ok=(X>=0)&(X<W)&(Y>=0)&(Y<H)
                    s=bl[Y[ok],X[ok]].sum()-0.7*(~op[Y[ok],X[ok]]).sum()-0.3*(~ok).sum()
                    if s>best[0]: best=(s,(gx,gy,ang))
    return best
def erase(img,grip,ang,w=4.5):
    a=np.array(img).copy();bl=isblade(a);H,W=bl.shape;d,n=local(ang,None)
    g=(grip[0]+5*d[0],grip[1]+5*d[1])
    ys,xs=np.mgrid[0:H,0:W];rx,ry=xs+0.5-g[0],ys+0.5-g[1];u=rx*d[0]+ry*d[1];v=rx*n[0]+ry*n[1]
    zone=(u>1)&(u<katana.BLADE+6)&(np.abs(v)<w)
    kill=zone&bl
    out=a.copy()
    for y,x in zip(*np.nonzero(kill)):
        fill=(0,0,0,0)
        for s in (6,-6,7,-7,8,-8):   # sample the coat/body beside the blade, across it
            qx,qy=int(x+s*n[0]),int(y+s*n[1])
            if 0<=qx<W and 0<=qy<H and a[qy,qx,3]>0 and not bl[qy,qx]: fill=tuple(a[qy,qx]);break
        out[y,x]=fill
    return Image.fromarray(out).copy()
def swap(src,grip,ang,dst,search=True):
    im=Image.open(src).convert('RGBA')
    if search:
        s,(gx,gy,ga)=fit(im,grip,ang); print(src,'fit',round(s),gx,gy,ga)
        if s>25: grip,ang=(gx,gy),ga; im=erase(im,grip,ang)
        else: print('  no blade found, painting at plan')
    under=im.copy()
    katana.draw(im,grip,ang,under=under)
    im.save(dst);return grip,ang
