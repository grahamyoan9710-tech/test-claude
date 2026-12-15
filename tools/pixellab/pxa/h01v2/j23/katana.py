# Paints Hakuen's katana at any angle as crisp pixels (same shape every frame, never morphs).
# Palette taken from the approved katana in col_1.png.
import math
from PIL import Image
OUT=(46,18,32,255); STEEL=(244,234,240,255); SHADE=(196,176,206,255); RED=(206,40,46,255)
GOLD=(232,172,72,255); GOLD2=(170,100,40,255); WRAP=(112,30,40,255); TASSEL=(214,44,44,255)
BLADE=88; HANDLE=24
def classify(u,v):
    if -HANDLE<=u<-2 and -1.6<=v<=1.6: return GOLD if (int(u)%5==0 and abs(v)<0.8) else WRAP
    if -2<=u<1.5 and -3.6<=v<=3.6: return GOLD if v<1 else GOLD2
    if 1.5<=u<=BLADE:
        t=u/BLADE; c=4.5*t*t                     # gentle katana curve toward the spine (v<0 = up side of the blade)
        w=2.3 if t<0.85 else 2.3*(1-t)/0.15+0.5  # tapers to the point
        vv=v+c
        if -w<=vv<=w*0.6:
            if vv< -w+1.0: return SHADE           # spine
            if 0.25<t<0.7 and abs(vv+0.3)<0.5 and int(u)%7<3: return RED
            return STEEL
    return None
def draw(img,grip,ang,under=None):
    """grip = near fist centre; the guard sits 5 px in front of it. under: image whose pixels near the fist go back on top."""
    d=(math.cos(math.radians(ang)),-math.sin(math.radians(ang))); n=(d[1],-d[0])   # n points to the blade's spine side
    g=(grip[0]+5*d[0],grip[1]+5*d[1])
    W,H=img.size; px=img.load(); lay={}
    for y in range(H):
        for x in range(W):
            rx,ry=x+0.5-g[0],y+0.5-g[1]; u=rx*d[0]+ry*d[1]; v=rx*n[0]+ry*n[1]
            if -HANDLE-2<=u<=BLADE+2 and abs(v)<9:
                c=classify(u,v)
                if c: lay[(x,y)]=c
    for (x,y) in [(int(g[0]),int(g[1])+k) for k in range(2,8)]: lay[(x,y)]=TASSEL      # tassel hangs straight down
    for (x,y),c in list(lay.items()):
        for ox,oy in ((1,0),(-1,0),(0,1),(0,-1)):
            q=(x+ox,y+oy)
            if q not in lay and 0<=q[0]<W and 0<=q[1]<H: lay[q]=OUT
    for (x,y),c in lay.items():
        if 0<=x<W and 0<=y<H and (c is not OUT or px[x,y][3]==0 or px[x,y] not in lay.values()): px[x,y]=c
    if under is not None:   # the near fist covers the handle
        up=under.load()
        for y in range(int(grip[1])-4,int(grip[1])+5):
            for x in range(int(grip[0])-4,int(grip[0])+5):
                if 0<=x<W and 0<=y<H and up[x,y][3]>0 and (x-grip[0])**2+(y-grip[1])**2<=16: px[x,y]=up[x,y]
    return img
if __name__=='__main__':
    im=Image.new('RGBA',(256,256),(0,0,0,0))
    for i,a in enumerate([-25,55,100,178,-5]): draw(im,(40+i*45,140),a)
    im.resize((1024,1024),Image.NEAREST).save('/tmp/claude-1000/s/417652950276/scratchpad/kt.png')
