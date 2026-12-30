"""Batch 4: checked key poses -> keys/, swordless bodies at final scale -> src/, 2x sheet (one row per move) -> vfx-review batch4/r2/."""
from mkb4 import *
from refsheet import font
from PIL import ImageDraw
import os,shutil
for d in('keys','src'):os.makedirs(O+d,exist_ok=True)
F={}
for m,i in KEYS:
    F[m,i]=fix(key(m,i),f'{m} {i}');F[m,i].save(O+f'keys/{m}_{i}.png')
    k=SCALE.get((m,i),1);b=gold(clean(Image.open(O+f'{m}{i}_{P[m][i]}/f_00.png')));b=shrink(b,k) if k!=1 else b
    low=np.where(np.array(b)[...,3].any(1))[0].max();c=Image.new('RGBA',(256,256));c.paste(b,(0,0 if (m,i) in AIR else 242-low))
    assert c.getbbox()[0]>0 and c.getbbox()[2]<256;c.save(O+f'src/{m}{i}.png')
for f in('guard','nair0'):shutil.copy(O+f'../b2/src/{f}.png',O+'src/')
def old(p):z=layer();z.paste(Image.open(O+'../b2/frames/'+p).convert('RGBA'),(0,60));return z   # batch 2 canvas: floor 60 px higher
g,a=old('ftilt/f_00.png'),old('nair/f_00.png')
G,A,V=('garde (départ)',g),('pose en l\'air (départ)',a),('k1. disparue (image vide)',None);ge,ae=('garde (fin)',g),('pose en l\'air (fin)',a)
N=[('Lune montante (w0_usmash)',[G,('k0. ramassée, lame basse',F['usmash',0]),('k1. coupe montante',F['usmash',1]),('k2. en l\'air, lame droite',F['usmash',2]),ae]),
   ('Pas-éclair (w0_uair)',[A,('k0. ramassée en l\'air',F['uair',0]),V,('k2. réapparaît, coupe finie',F['uair',2]),ae]),
   ('Chute écarlate, en l\'air (w0_dair)',[A,('k0. lame levée derrière',F['dair',0]),('k1. coupe vers le bas',F['dair',1]),('k2. chute (boucle)',F['dair',2])]),
   ('Chute écarlate, au sol (w0_dsmash)',[('chute (départ)',F['dair',2]),('k0. impact au sol',F['dsmash',0]),('k1. se relève',F['dsmash',1]),ge]),
   ('Serre (w0_fsmash)',[A,('k0. attrape',F['fsmash',0]),('k1. tire vers elle',F['fsmash',1]),('k2. jette au sol',F['fsmash',2]),ae])]
D=S+'vr/batch4/r2/';os.makedirs(D,exist_ok=True);X0,X1=72,396;CW=(X1-X0)*2;rows=[]
for t,L in N:
    y0=min(f.getbbox()[1] for _,f in L if f)-6;h=(366-y0)*2;r=Image.new('RGBA',(5*CW,h+84),(242,242,246,255));d=ImageDraw.Draw(r)
    d.text((14,6),t,fill=(20,20,30),font=font(30));d.line((0,44+(361-y0)*2,len(L)*CW,44+(361-y0)*2),fill=(190,190,205),width=2)
    for i,(n,f) in enumerate(L):
        if f:
            b=f.getbbox();assert b[0]>=X0 and b[2]<=X1,(t,n,b)
            c=f.crop((X0,y0,X1,366));r.alpha_composite(c.resize((c.width*2,c.height*2),0),(i*CW,44))
        d.text((i*CW+14,h+48),n,fill=(20,20,30),font=font(22,False))
    rows.append(r)
o=Image.new('RGB',(5*CW,sum(r.height+8 for r in rows)),(150,150,165));y=0
for r in rows:o.paste(r.convert('RGB'),(0,y));y+=r.height+8
o.save(D+'keyposes_2x.png');print(o.size);o.resize((o.width//2,o.height//2),1).save(S+'w/pub4.png')
