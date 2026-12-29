import sys
from lib import *
import glob
m,bg,s=sys.argv[1],sys.argv[2],int(sys.argv[3]);idx=[int(x) for x in sys.argv[4].split(',')] if len(sys.argv)>4 else None
fr=[Image.open(f) for f in sorted(glob.glob(S+f'w/c3/{m}/f_*.png'))]
fr=[fr[i] for i in idx] if idx else fr
bb=[f.getbbox() for f in fr if f.getbbox()];L=[min(b[0] for b in bb)-3,min(b[1] for b in bb)-3,max(b[2] for b in bb)+3,max(b[3] for b in bb)+3]
sheet(fr,int(sys.argv[5]) if len(sys.argv)>5 else 5,bg,s,L).save(S+f'w/v3_{m}_{bg}.png')
