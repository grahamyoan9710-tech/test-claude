import sys
from lib import *
ts=sys.argv[2:];x0,y0,w,h=map(int,sys.argv[1].split(','))
o=Image.new('RGBA',(len(ts)*(w*8+10),h*8),(255,0,255,255))
for j,t in enumerate(ts):
    m,i=t.split(':');z=Image.open(S+f'w/c3/{m}/f_{int(i):02d}.png').crop((x0,y0,x0+w,y0+h)).resize((w*8,h*8),0);o.alpha_composite(z,(j*(w*8+10),0))
o.save(S+'w/z8.png')
