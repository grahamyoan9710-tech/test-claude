from refsheet import *
F=lambda m,i:Image.open(S+f'w/p_{m}_{i}.png')
up=dict(hip=(0,.44),neck=(-.02,.80),sh=(-.01,.77),head=(.02,.90),kb=(-.14,.25),fb=(-.24,.02),kf=(.15,.26),ff=(.17,.02),ef=(.11,.95),hf=(.01,1.08),eb=(-.13,.93),hb=(-.02,1.05),sw=112,cut=-1)
hasso=dict(up,ef=(.16,.68),hf=(.15,.82),eb=(.04,.64),hb=(.13,.76),sw=100)            # blade upright beside the head
mid=dict(up,hip=(.02,.42),neck=(.03,.79),sh=(.04,.76),head=(.08,.89),kf=(.22,.25),ff=(.25,.02),fb=(-.28,.02),ef=(.20,.72),hf=(.34,.71),eb=(.16,.66),hb=(.28,.69),sw=0)
end=dict(mid,neck=(.04,.77),sh=(.05,.74),head=(.10,.87),ef=(.14,.58),hf=(.24,.47),eb=(.08,.54),hb=(.19,.46),sw=-12,cut=0)
kesa=dict(mid,ef=(.19,.66),hf=(.33,.58),eb=(.13,.60),hb=(.27,.58),sw=-20)
def kneel(p,d=.12): # one knee on the floor
    q={k:(v[0],v[1]-d) if isinstance(v,tuple) else v for k,v in p.items()};return dict(q,kb=(-.12,.03),fb=(-.34,.03),kf=(.21,.28),ff=(.21,.02))
def air(p,d=.10):
    q={k:(v[0],v[1]+d) if isinstance(v,tuple) else v for k,v in p.items()};return dict(q,kb=(-.10,.32),fb=(-.26,.20),kf=(.17,.44),ff=(.12,.22))
low0=dict(hasso,hip=(-.02,.36),neck=(.0,.70),sh=(.01,.67),head=(.05,.80),ef=(-.08,.50),hf=(-.12,.38),eb=(-.10,.52),hb=(-.08,.41),sw=-145,cut=1,kf=(.17,.26))
rise=dict(up,sw=60,ef=(.17,.86),hf=(.20,1.0),eb=(.05,.84),hb=(.17,.96),cut=1);riseend=dict(up,sw=125,cut=0)
dive=dict(hip=(-.12,.62),neck=(.10,.80),sh=(.10,.77),head=(.18,.88),kb=(-.20,.44),fb=(-.36,.50),kf=(-.05,.42),ff=(-.18,.34),ef=(.16,.62),hf=(.17,.50),eb=(.08,.62),hb=(.15,.53),sw=-90,cut=-1)
wide=dict(kneel(mid,.2),hf=(.36,.34),ef=(.24,.42),hb=(.30,.35),eb=(.16,.42))
L=('wind-up','impact','follow-through')
def row(t,r,m,ps):return (t,r,[(F(m,i),p,L[i]) for i,p in enumerate(ps)])

rows=[
 row('Jab 1  -  diagonal cut downward, kesagiri','Written: from hasso (hands by the ear, blade up, edge forward), step in, arms extended at the hit, tip ends low in front.','jab1',(dict(hasso,sw=104),dict(kesa,sw=-10,ef=(.20,.70),hf=(.34,.64),eb=(.15,.64),hb=(.28,.65)),dict(end,sw=-28))),
 row('Jab 2  -  rising cut, kiriage','Written: rising diagonal with the edge turned up. No guide gives hand or foot positions: these figures are my estimate. Starts LOW on purpose.','jab2',(dict(low0,sw=-152),dict(mid,sw=24,cut=1),dict(rise,sw=58,cut=1)))]
import os;os.makedirs(S+'vr/batch1',exist_ok=True)
compare(rows,S+'vr/batch1/jab12_vs_reference.png',cw=600,ch=660,U=140,foot='Left: drawn by me from written guides (toyamaryu.org, budo-notes, samuraischwert Tameshigiri, kendojidai Hasuji), not traced from photos. Blue arrow: the way the edge travels. Right: game pose, 2x.')
x=Image.open(S+'vr/batch1/jab12_vs_reference.png');print(x.size);x.resize((x.width//2,x.height//2),1).save(S+'w/vr.png')
o=[];N=dict(jab1='Jab 1  -  Coupe diagonale',jab2='Jab 2  -  Coupe montante')
for m in N:
    for bg in((255,255,255,255),(24,24,32,255)):
        c=Image.new('RGBA',(1200,360),bg)
        for i in range(3):c.alpha_composite(F(m,i),(i*400,0))
        o.append((N[m],c.crop((60,75,1200,310)).resize((2280,470),0)))
im=Image.new('RGB',(2280,sum(x.height+40 for _,x in o)),'white');d=ImageDraw.Draw(im);y=0
for t,x in o:
    d.rectangle((0,y,2280,y+39),fill=(236,236,240));d.text((10,y+7),t+'   -   wind-up  /  impact  /  follow-through',fill='black',font=font(22));im.paste(x.convert('RGB'),(0,y+40));y+=x.height+40
im.save(S+'vr/batch1/jab12_keys_2x.png');im.resize((im.width//2,im.height//2),1).save(S+'w/kp.png')
