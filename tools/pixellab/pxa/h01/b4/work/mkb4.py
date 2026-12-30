"""Batch 4 key poses (katana air combos): batch 3 builder with this batch's picks. python3 mkb4.py [move ...]"""
import sys;from lib import *
import mkb3;from mkb3 import *
from chk3 import fix
O=R+'tools/pixellab/pxa/h01/b4/' if 'hakuen4' in R else '/home/yoyo/test-claude-hakuen4/tools/pixellab/pxa/h01/b4/'
P=dict(usmash='bhk',uair='a-h',dair='aik',dsmash='kk',fsmash='bca')      # '-' = blank drawing (vanished)
KEYS=[(m,i) for m in P for i,c in enumerate(P[m]) if c!='-']
AIR={k for k in KEYS if k[0] in('uair','dair','fsmash')}|{('usmash',2)}
SCALE={('usmash',0):.80,('usmash',1):.92,('uair',0):.80,('uair',2):.94,('dair',0):.90,('dair',1):.94,('dsmash',0):1,('dsmash',1):.92,('fsmash',0):.88,('fsmash',2):.89}
LIFT={}
T={
 ('usmash',0):('cut',(96,171),203,(88,161,105,180),(144,177),2,0),
 ('usmash',1):('cut',(204,103),50,(193,94,214,113),(146,156),8,1),
 ('usmash',2):('cut',(150,39),90,(141,30,160,49),(146,125),14,1),
 ('uair',0):('cut',(126,130),196,(110,121,133,138),(141,135),-4,0),
 ('uair',2):('cut',(219,134),0,(209,125,228,143),(143,156),4,0),
 ('dair',0):('cut',(117,49),165,(106,40,126,58),(137,129),6,0),
 ('dair',1):('cut',(200,174),-42,(189,164,209,183),(143,156),4,0),
 ('dair',2):('cut',(188,133),-45,(175,125,198,143),(140,145),-12,0),
 ('dsmash',0):('cut',(191,215),-11,(181,204,201,225),(133,178),10,0),
 ('dsmash',1):('cut',(182,174),-18,(173,164,193,184),(135,163),10,0),
 ('fsmash',0):('cut',(123,124),205,(112,115,132,133),(142,133),4,1),
 ('fsmash',1):('cut',(97,143),205,(88,134,108,152),(137,126),12,1),
 ('fsmash',2):('cut',(126,122),152,(118,110,139,131),(125,146),-35,1),
}
mkb3.O,mkb3.P,mkb3.T,mkb3.SCALE,mkb3.AIR=O,P,T,SCALE,AIR
def key(m,i):
    z=mkb3.pose(m,i);u=LIFT.get((m,i),0)
    if u:c=layer();c.paste(z,(0,-u));z=c
    return z
if __name__=='__main__':
    L=[k for k in KEYS if k[0] in(sys.argv[1:] or P)];g=Image.open(O+'../b2/src/guard.png').convert('RGBA');gz=layer();gz.paste(g,(DX,FL-243))
    for n in range(0,len(L),6):
        o=Image.new('RGBA',(4*400,2*370),'white');o.alpha_composite(gz.crop((0,20,400,390)),(0,0))
        for j,k in enumerate(L[n:n+6]):
            z=key(*k);z.save(S+f'w/k4_{k[0]}_{k[1]}.png');j+=1;o.alpha_composite(z.crop((0,20,400,390)),(j%4*400,j//4*370))
            b=z.getbbox();print(k,b,'' if b[3]<=361 else '!! below the floor')
        d=__import__('PIL.ImageDraw',fromlist=['x']).Draw(o)
        for v in(0,1):d.line((0,v*370+341,1600,v*370+341),fill=(255,120,120))
        o.save(S+f'w/k4v{n//6}.png')
