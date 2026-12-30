from lib import *
from comp import clean
from PIL import ImageDraw
P=dict(nspecial='eba',sspecial='aaa',uspecial='cbbb',dspecial='bda',ultimate='baaa')
O='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/';F=R+'tools/pixellab/pxa/h01/b2/frames/'
L=[('guard f0',Image.open(F+'ftilt/f_00.png').convert('RGBA'))]+[(m,Image.open(F+p).convert('RGBA')) for m,p in(('ftilt hit','ftilt/f_04.png'),('nair hit','nair/f_04.png'))]
L+=[(f'{m}{i}',clean(Image.open(O+f'{m}{i}_{c}/f_00.png'))) for m in P for i,c in enumerate(P[m])]
o=Image.new('RGB',(5*300,4*300),(120,125,135))
for j,(n,b) in enumerate(L):
    a=np.array(b);r,g,bb=[a[...,k].astype(int) for k in range(3)]
    al=a[...,3]>0;ys,xs=np.where(al);
    # face skin blob: skin pixels, topmost dense region
    sk=al&(r>200)&(g>140)&(g<215)&(r-bb>40)&(bb>110);
    # head: find skin row-block with the bow (red) up-left; use largest skin blob in the top 45 %
    top=ys.min();H=ys.max()-top;sk[top+int(H*.5):]=0
    from collections import deque
    best=[];seen=np.zeros_like(sk)
    for i,k in zip(*np.where(sk)):
        if seen[i,k]:continue
        q=deque([(i,k)]);seen[i,k]=1;c=[]
        while q:
            y,x=q.popleft();c.append((y,x))
            for u in range(y-2,y+3):
                for v in range(x-2,x+3):
                    if 0<=u<a.shape[0] and 0<=v<a.shape[1] and sk[u,v] and not seen[u,v]:seen[u,v]=1;q.append((u,v))
        c=c if c[0][0]<top+H*.42 else []
        if len(c)>len(best):best=c
    cy=int(np.mean([p[0] for p in best]));cx=int(np.mean([p[1] for p in best]))
    t=Image.new('RGBA',(75,75),(120,125,135,255));t.alpha_composite(b.crop((cx-42,cy-42,cx+33,cy+33)))
    t=t.resize((300,300),0);d=ImageDraw.Draw(t)
    for v in range(0,75,5):d.line([(v*4,290 if v%10 else 280),(v*4,300)],fill='yellow');d.line([(0,v*4),(10 if v%10 else 20,v*4)],fill='yellow')
    d.text((60,4),f'{n} h{H}',fill='white',font_size=22);o.paste(t.convert('RGB'),(j%5*300,j//5*300))
o.save('w/heads.png')
