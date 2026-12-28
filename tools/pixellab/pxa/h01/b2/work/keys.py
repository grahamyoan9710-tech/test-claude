import math
from mkf import *
for m in('jab1','jab2'):
    o=[]
    for i in(0,1,2):
        g,a=T[m][i][:2];b=mkb2.gold(clean(raw(m,i)));dy=FL-np.where(np.array(b)[...,3].any(1))[0].max();t=math.radians(a)
        o.append(tuple((round(g[0]+DX+u*math.cos(t),1),round(g[1]+dy-u*math.sin(t),1)) for u in(15.5,98)))
    print(m,o)
    f=clip(m);c=Image.new('RGBA',(1200,360),'white')
    for n,(k,i) in enumerate(zip(o,(1,4,5))):
        q=f[i].copy();d=__import__('PIL.ImageDraw',fromlist=['x']).Draw(q)
        d.line(k,fill=(0,200,0,255));c.alpha_composite(q,(n*400,0))
    c.save(S+f'w/key_{m}.png')
