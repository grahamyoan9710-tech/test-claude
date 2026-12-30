import sys
from lib import *
a=sys.argv; bg=a[1]; fr=[]
for x in a[2:]:
    m,i=x.split(':'); fr.append(Image.open(S+f'w/c3/{m}/f_{int(i):02d}.png'))
bb=[f.getbbox() for f in fr]; L=[min(b[0] for b in bb)-3,min(b[1] for b in bb)-3,max(b[2] for b in bb)+3,max(b[3] for b in bb)+3]
sheet(fr,4,bg,4,L).save(S+'w/z3.png')
