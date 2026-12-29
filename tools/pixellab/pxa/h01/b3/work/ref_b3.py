from refsheet import *
K='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/keys/'
F=lambda m,i:Image.open(K+f'{m}_{i}.png')
G=dict(hip=(.0,.40),neck=(.02,.77),sh=(.03,.74),head=(.07,.87),kb=(-.16,.24),fb=(-.28,.02),kf=(.20,.25),ff=(.22,.02),cut=0)
draw=dict(G,ef=(.21,.76),hf=(.38,.77),eb=(-.12,.60),hb=(-.02,.48),sw=0,cut=0)
noto=dict(G,ef=(.17,.62),hf=(.34,.56),eb=(-.06,.58),hb=(.06,.47),sw=197)
def kneel(p,d=.12):
    q={k:(v[0],v[1]-d) if isinstance(v,tuple) else v for k,v in p.items()};return dict(q,kb=(-.12,.03),fb=(-.34,.03),kf=(.21,.28),ff=(.21,.02))
def air(p,d=.12):
    q={k:(v[0],v[1]+d) if isinstance(v,tuple) else v for k,v in p.items()};return dict(q,kb=(-.08,.32),fb=(-.18,.18),kf=(.17,.44),ff=(.10,.24))
low=dict(kneel(G),ef=(.17,.46),hf=(.32,.38),eb=(-.08,.46),hb=(-.02,.36),sw=-20,cut=1)
rise=dict(air(G),ef=(.15,.98),hf=(.20,1.12),eb=(-.10,.70),hb=(.0,.62),sw=60,cut=1)
def row(t,r,ps):return (t,r,[(F(m,i),p,l) for m,i,p,l in ps])
rows=[
 row('Coupe au dégainé (nukitsuke)','Écrit : bras presque tendu, coupe poussée vers l\'avant à hauteur des yeux, épaule avant poussée, fourreau tiré en arrière. Dans le jeu : main à hauteur d\'épaule, choix du brief (lame à l\'horizontale).',
  [('nspecial',1,draw,'Fente écarlate b'),('uspecial',2,air(draw),'Coupe en spirale c (en l\'air : mon estimation)'),('dspecial',2,dict(draw,hf=(.37,.83),ef=(.20,.79),sw=14,cut=1),'Prescience de la lame c (coupe qui monte)')]),
 row('Rengaine (noto)','Écrit : la base de la lame va à l\'entrée du fourreau, l\'autre main tient cette entrée, on descend sur un genou. Hauteur des mains : mon estimation.',
  [('nspecial',2,noto,'Fente écarlate c'),('sspecial',2,dict(noto,hf=(.33,.62),sw=205),'Ruée-iaï c'),('ultimate',2,kneel(noto),'Crépuscule écarlate c')]),
 row('Coupe montante (kiriage)','Écrit : diagonale montante, environ 45 degrés, tranchant vers le haut. Le saut et la fin à la verticale sont des poses de jeu, sans vrai guide.',
  [('uspecial',0,low,'Coupe en spirale a'),('uspecial',1,dict(rise,sw=108,cut=0),'Coupe en spirale b'),('uspecial',3,dict(rise,hf=(.12,1.18),ef=(.10,1.02),sw=92,cut=0),'Coupe en spirale d')])]
compare(rows,S+'vr/batch3/r1/vs_reference.png',cw=660,ch=660,U=140,foot='À gauche : dessiné par moi d\'après des guides écrits (budo-notes Mae, notice iaï de base, kiriage), pas décalqué de photos. Flèche bleue : sens du tranchant. À droite : pose du jeu, 2x. Les autres poses n\'ont pas de guide.')
i=Image.open(S+'vr/batch3/r1/vs_reference.png');i.resize((i.width//2,i.height//2),1).save(S+'w/vr.png')
