"""Batch 3 key poses: 2x sheets, one row per move, one scale and one floor line."""
from lib import *
from refsheet import font
from PIL import ImageDraw
import os
D='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/keys/';O=S+'vr/batch3/r2/';os.makedirs(O,exist_ok=True)
N=[('nspecial','Fente écarlate (neutre)',['a. immobile, main sur la poignée','b. fin de la coupe','c. rengaine']),
   ('sspecial','Ruée-iaï (côté)',['a. prêt à partir','b. réapparaît derrière l\'ennemi, dos à lui','c. rengaine sans se retourner']),
   ('uspecial','Coupe en spirale (haut)',['a. ramassé, lame basse','b. coupe montante','c. coupe en tournant','d. dernière coupe, droit vers le haut']),
   ('dspecial','Prescience de la lame (bas, contre)',['a. attente, yeux fermés','b. parade, la garde se soulève','c. riposte']),
   ('ultimate','Crépuscule écarlate (ultime)',['a. avant de disparaître','b. réapparaît derrière l\'ennemi','c. rengaine lentement','d. le clic : lame rentrée'])]
X0,X1,G=55,385,8;CW=(X1-X0)*2
for bg,bc,fc in(('white',(255,255,255),(20,20,30)),('dark',(24,22,32),(235,235,240))):
    rows=[]
    for m,t,L in N:
        im=[Image.open(D+f'{m}_{i}.png') for i in range(len(L))];y0=min(f.getbbox()[1] for f in im)-6;h=(364-y0)*2
        r=Image.new('RGBA',(4*CW,h+84),bc+(255,));d=ImageDraw.Draw(r);d.text((14,6),t,fill=fc,font=font(30))
        for i,f in enumerate(im):
            c=f.crop((X0,y0,X1,364));r.alpha_composite(c.resize((c.width*2,c.height*2),0),(i*CW,44));d.text((i*CW+14,h+48),L[i],fill=fc,font=font(22,False))
        rows.append(r)
    o=Image.new('RGB',(4*CW,sum(r.height+G for r in rows)),(120,120,130));y=0
    for r in rows:o.paste(r.convert('RGB'),(0,y));y+=r.height+G
    o.save(O+f'keyposes_2x_{bg}.png');print(o.size)
    o.resize((o.width//2,o.height//2),1).save(S+f'w/pub3_{bg}.png')
