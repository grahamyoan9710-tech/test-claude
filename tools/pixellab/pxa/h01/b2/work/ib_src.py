"""Batch 2 in-betweens: the swordless bodies the draws start from and end on."""
from mkb2 import *
D=R+'tools/pixellab/pxa/h01/b2/src/';os.makedirs(D,exist_ok=True)
for m in T:
    for i in range(3):
        b=gold(clean(raw(m,i)))
        if (m,i)==('nair',0):b=navy(b)
        if (m,i) in SCALE:b=shrink(b,SCALE[m,i])
        b.save(D+f'{m}{i}.png')
def fit(im,low=242,cx=128):
    bb=im.getbbox();c=Image.new('RGBA',(256,256));c.paste(im.crop(bb),(cx-(bb[2]-bb[0])//2,low+1-(bb[3]-bb[1])));return c
fit(Image.open(R+'tools/pixellab/pxa/h01/getup/f_01.png').convert('RGBA')).save(D+'lie.png')
Image.open(R+'tools/pixellab/pxa/base/h01_guard256.png').convert('RGBA').save(D+'guard.png')
fs=sorted(os.listdir(D));o=Image.new('RGBA',(256*6,256*-(-len(fs)//6)),'white')
for j,f in enumerate(fs):im=Image.open(D+f);print(f,im.size,im.getbbox());o.alpha_composite(im,(j%6*256,j//6*256))
o.save(S+'w/src.png')
