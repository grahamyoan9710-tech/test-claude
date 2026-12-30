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
low0=dict(hasso,hip=(-.02,.36),neck=(.0,.70),sh=(.01,.67),head=(.05,.80),ef=(.12,.52),hf=(.20,.42),eb=(.06,.50),hb=(.16,.43),sw=-37,cut=1,kf=(.17,.26))
hip0=dict(low0,ef=(.02,.50),hf=(.12,.41),eb=(-.04,.50),hb=(.08,.41),sw=-12,cut=-1)
low1=dict(mid,hip=(-.04,.30),neck=(.12,.62),sh=(.13,.59),head=(.20,.71),kf=(.20,.26),ff=(.20,.02),fb=(-.45,.02),kb=(-.22,.16),ef=(.28,.40),hf=(.42,.21),eb=(.24,.40),hb=(.37,.24),sw=-3)
rise=dict(up,sw=60,ef=(.17,.86),hf=(.20,1.0),eb=(.05,.84),hb=(.17,.96),cut=1);riseend=dict(up,sw=125,cut=0)
dive=dict(hip=(-.12,.62),neck=(.10,.80),sh=(.10,.77),head=(.18,.88),kb=(-.20,.44),fb=(-.36,.50),kf=(-.05,.42),ff=(-.18,.34),ef=(.16,.62),hf=(.17,.50),eb=(.08,.62),hb=(.15,.53),sw=-90,cut=-1)
wide=dict(kneel(mid,.2),hf=(.36,.34),ef=(.24,.42),hb=(.30,.35),eb=(.16,.42))
L=('wind-up','impact','follow-through')
def row(t,r,m,ps):return (t,r,[(F(m,i),p,L[i]) for i,p in enumerate(ps)])
rows=[
 row('Forward tilt  -  descending diagonal, kesagiri','Written: right foot forward, hips level, hands drop down the centre line, tip ends slightly below horizontal. Game: 30 degrees down, to match the hitbox.','ftilt',(hasso,kesa,end)),
 row('Up tilt  -  rising cut, kiriage','Written: rising diagonal, about 45 degrees; no guide gives hand positions (left figures are my estimate). Starts LOW, in front of the foot, edge up.','utilt',(low0,rise,riseend)),
 row('Down tilt  -  low cut from a lunge','Low sweep at shin height from a deep lunge: a game move, figures are my estimate.','dtilt',(hip0,low1,end)),
 row("Neutral air  -  blade level at arm's length",'Written: arms almost fully extended, blade level at the hit. The guides only show it on the ground; jump legs are mine.','nair',(dict(air(hip0),sw=30),air(mid),air(kesa))),
 row('Forward air  -  overhead cut driven downward','Written for the wind-up only (blade over the head, never below horizontal). The downward hit is a game move, no real guide.','fair',(air(up),dive,dict(dive,sw=-110,cut=0))),
 row('Ledge attack  -  cut from one knee','Written (Mae, kneeling kata): front foot steps in with the cut, arms extended at impact, tip ends just below horizontal.','ledgeattack',(dict(kneel(mid),sw=60),kneel(mid),kneel(end))),
 row('Get-up attack  -  low cut in front, then behind','Same kneeling cut (Mae), kept low. The second hit behind is a game move: same cut mirrored.','getupattack',(dict(kneel(mid),sw=25),dict(wide,sw=-5),dict(wide,sw=-5,flip=1)))]
compare(rows,S+'vr/batch2/r2/vs_reference.png',cw=600,ch=620,U=140,foot='Left: drawn by me from written guides (budo-notes Mae and Ukenagashi, akban.org Kirioroshi, samuraischwert Tameshigiri Tutorial 5, kendojidai Hasuji), not traced from photos. Blue arrow: the way the edge travels. Right: game pose, 2x.')
Image.open(S+'vr/batch2/r2/vs_reference.png').resize((1815,2271),1).save(S+'w/vr.png')
# 2x sheet, rows trimmed and labelled
N=dict(ftilt='Forward tilt',utilt='Up tilt',dtilt='Down tilt',nair='Neutral air',fair='Forward air',ledgeattack='Ledge attack',getupattack='Get-up attack')
for bg,col,bar,ink in(('white',(255,255,255),(236,236,240),'black'),('dark',(24,20,34),(52,46,68),'white')):
    o=[]
    for m in N:
        c=Image.new('RGBA',(1200,400))
        for i in range(3):c.alpha_composite(F(m,i),(i*400,0))
        k=np.where((np.array(c)[...,3]>0).any(1))[0];t=Image.new('RGBA',c.size,col+(255,));t.alpha_composite(c)
        o.append(t.crop((60,max(0,k[0]-8),1200,k[-1]+9)).resize((2280,(k[-1]+9-max(0,k[0]-8))*2),0))
    im=Image.new('RGB',(2280,sum(x.height+40 for x in o)),col);d=ImageDraw.Draw(im);y=0
    for m,x in zip(N,o):
        d.rectangle((0,y,2280,y+39),fill=bar);d.text((10,y+7),N[m]+'   -   wind-up  /  impact  /  follow-through',fill=ink,font=font(22));im.paste(x.convert('RGB'),(0,y+40));y+=x.height+40
    im.save(S+f'vr/batch2/r2/keyposes_2x_{bg}.png');print(im.size)
