from mkb2 import *
from math import *
C=dict(ftc=((207,180),22,1),utc=((183,127),25,-1),dtc=((219,213),-6,1),na3=((152,111),20,1),fac2=((180,146),-40,1))
for n,(g,ang,k) in C.items():
    fl=272 if n in('na3','fac2') else 243;sx,sy=132.7,fl-78-26.5;a=radians(ang);t=(g[0]+98*cos(a),g[1]-98*sin(a))
    print('CUT',n,round(degrees(atan2(sy-t[1],t[0]-sx))),round(hypot(t[0]-sx,t[1]-sy)/156,2))
