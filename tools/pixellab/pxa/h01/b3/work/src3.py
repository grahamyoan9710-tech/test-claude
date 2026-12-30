"""Batch 3 in-betweens: the swordless bodies the draws start from and end on, at the key poses' final scale, feet on row 242."""
from mkb3 import *
import shutil
D=O+'src/';os.makedirs(D,exist_ok=True);L=[]
for m in P:
    for i in range(len(P[m])):
        k=SCALE.get((m,i),1);b=gold(clean(Image.open(O+f'{m}{i}_{P[m][i]}/f_00.png')))
        if k!=1:b=shrink(b,k)
        low=np.where(np.array(b)[...,3].any(1))[0].max();c=Image.new('RGBA',(256,256));c.paste(b,(0,0 if (m,i) in AIR else 242-low))
        assert c.getbbox()[0]>0 and c.getbbox()[2]<256;c.save(D+f'{m}{i}.png');L.append(c)
for f in('guard','nair0'):shutil.copy(R+f'tools/pixellab/pxa/h01/b2/src/{f}.png',D);L.append(Image.open(D+f+'.png').convert('RGBA'))
sheet(L,7,'white',1).save(S+'w/src3.png')
