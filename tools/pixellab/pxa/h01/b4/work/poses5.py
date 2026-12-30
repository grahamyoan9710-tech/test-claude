"""Batch 4 r2 guides: the 7 cut poses with the sword in her RIGHT hand. Right shoulder toward the foe, right arm across the chest (as jab frame 3), left fist at the waist. Run with PYTHONPATH=<scratchpad>."""
from guide import *
#          hip        neck       head        kb         fb         kf         ff         right: shoulder elbow fist      left: shoulder elbow fist     blade
def p(hip,neck,head,kb,fb,kf,ff,sr,er,hr,sl,el,hl,sw):return dict(hip=hip,neck=neck,head=head,kb=kb,fb=fb,kf=kf,ff=ff,sr=sr,er=er,hr=hr,sl=sl,el=el,hl=hl,sw=sw)
K5=dict(
 usmash1=p((.02,.46),(.09,.74),(.10,.87),(-.14,.27),(-.28,.05),(.19,.36),(.17,.08),(.03,.70),(.22,.76),(.38,.90),(.14,.70),(.18,.56),(.11,.50),50),
 usmash2=p((.00,.74),(.03,1.03),(.00,1.16),(-.05,.51),(-.10,.29),(.14,.80),(.08,.59),(-.01,.98),(.16,1.10),(.19,1.29),(.10,.98),(.14,.86),(.08,.79),90),
 uair2=p((-.08,.76),(.08,.96),(.14,1.07),(-.26,.68),(-.44,.64),(.02,.62),(-.14,.52),(.02,.91),(.21,.91),(.40,.94),(.13,.91),(.14,.79),(.06,.76),0),
 dair1=p((-.04,.74),(.08,.97),(.16,1.07),(-.16,.62),(-.30,.54),(.13,.68),(.04,.50),(.02,.91),(.17,.79),(.27,.64),(.13,.92),(.16,.80),(.08,.78),-42),
 dair2=p((.00,.74),(.03,1.02),(.07,1.15),(-.05,.53),(-.12,.33),(.05,.53),(-.02,.31),(-.03,.97),(.13,.90),(.31,.86),(.09,.97),(.13,.86),(.06,.80),-45),
 dsmash0=p((-.06,.21),(.11,.43),(.20,.53),(-.13,.05),(-.35,.03),(.16,.27),(.14,.02),(.06,.38),(.24,.27),(.37,.12),(.16,.38),(.14,.30),(.06,.30),0),
 dsmash1=p((-.02,.34),(.03,.61),(.09,.73),(-.17,.20),(-.26,.02),(.14,.26),(.16,.02),(-.03,.56),(.13,.47),(.29,.38),(.09,.56),(.13,.45),(.06,.41),-18))
def guide5(q):
    Z=4;im=Image.new('RGBA',(256*Z,256*Z));d=ImageDraw.Draw(im);U=156*Z;P=lambda k:(128*Z+q[k][0]*U,243*Z-q[k][1]*U)
    def limb(ks,c,w):
        v=[P(k) for k in ks];d.line(v,fill=c,width=w*Z,joint='curve')
        for x,y in v:d.ellipse((x-w*Z/2,y-w*Z/2,x+w*Z/2,y+w*Z/2),fill=c)
    L,D,O=(110,130,170,255),(60,70,110,255),(200,120,60,255)
    limb(('hip','kb','fb'),L,13);limb(('sl','el','hl'),L,11);limb(('hip','kf','ff'),D,13);limb(('neck','hip'),D,20)
    x,y=P('head');r=17*Z;d.ellipse((x-r,y-r,x+r,y+r),fill=D);limb(('sr','er','hr'),O,11);return im.resize((256,256),1)
if __name__=='__main__':
    o=Image.new('RGBA',(300*4,260*2),'white')
    for n,(k,q) in enumerate(K5.items()):
        g=guide5(q);g.save(S+f'pg4/{k}_r2.png');x,y=n%4*300,n//4*260;o.alpha_composite(g,(x,y));t=math.radians(q['sw']);h=(x+128+q['hr'][0]*156,y+243-q['hr'][1]*156)
        d=ImageDraw.Draw(o);d.line([h,(h[0]+math.cos(t)*115,h[1]-math.sin(t)*115)],fill='red',width=2);d.line((x,y+243,x+256,y+243),fill='pink');d.text((x+4,y+4),k,fill='black')
    # swordless jab hit frame, without its loose red dots: shows how the right arm crosses the chest
    j=Image.open('/home/yoyo/test-claude-hakuen4/tools/pixellab/pxa/h01/b2/i1cut/f_08.png').convert('RGBA');x,y=j.getbbox()[:2];j.paste((0,0,0,0),(x+126,y+76,256,256))
    j.save(S+'pg4/jab_arm.png');o.alpha_composite(j,(900,260));o.save(S+'w/pg5.png')
