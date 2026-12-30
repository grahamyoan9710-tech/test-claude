"""Batch 4 r4 guides: the dair wind-up again, fists above the forehead. a: both hands up, b: right hand up, left fist at the belt. Run with PYTHONPATH=<scratchpad>."""
from poses5 import *
K6=dict(
 dair0a=p((.03,.72),(-.03,.98),(.05,1.10),(.12,.60),(-.06,.52),(.21,.80),(.12,.60),(-.07,.96),(-.10,1.20),(.07,1.36),(.05,.96),(.22,1.12),(.12,1.33),82),
 dair0b=p((.03,.72),(-.03,.98),(.05,1.10),(.12,.60),(-.06,.52),(.21,.80),(.12,.60),(-.07,.96),(-.10,1.20),(.07,1.36),(.05,.94),(.16,.84),(.08,.76),82))
if __name__=='__main__':
    o=Image.new('RGBA',(512,256),'white')
    for n,(k,q) in enumerate(K6.items()):g=guide5(q);g.save(S+f'pg4/{k}.png');o.alpha_composite(g,(n*256,0))
    o.save(S+'w/pg6.png')
