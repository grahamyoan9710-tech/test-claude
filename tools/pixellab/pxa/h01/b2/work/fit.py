import mkb2,numpy as np
from mkb2 import *
from math import *
w=np.array(sword(0,(130,130),W=260,H=260))[...,3];ys,xs=np.where(w>0);L=xs.max()-130;print('blade tip u',L,'v',130-ys[xs==xs.max()].mean())
V=130-ys[xs==xs.max()].mean()
for m in T:
    air=m in('nair','fair')
    for i in range(3):
        g,ang,f,belt,tilt=T[m][i]
        z=lambda v,c:(v-c)*SCALE.get((m,i),1)+c
        g=(z(g[0],128),z(g[1],150))
        b=clean(raw(m,i));b=shrink(b,SCALE[m,i]) if (m,i) in SCALE else b
        low=np.where(np.array(b)[...,3].any(1))[0].max();fl=272 if air else low
        sx,sy=128+.03*156,fl-78-.17*156
        a=radians(ang);k=-1 if (m in UP or (m,i)==('getupattack',2)) else 1
        t=(g[0]+L*cos(a)-k*V*sin(a),g[1]-L*sin(a)-k*V*cos(a))
        o=lambda p:(round(degrees(atan2(sy-p[1],p[0]-sx))),round(hypot(p[0]-sx,p[1]-sy)/156,2))
        c=(128,fl-78);print(m,i,'floor',fl,'blade',ang,'tip',o(t),'grip',o(g),'tip-from-centre heights',round((t[0]-c[0])/156,2),round((t[1]-c[1])/156,2),'grip',round((g[0]-c[0])/156,2),round((g[1]-c[1])/156,2))
