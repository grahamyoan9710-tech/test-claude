from lib import *
import numpy as np
from PIL import ImageDraw,ImageFont
B=R+'tools/pixellab/pxa/h01/weaponB/'
def fill(im,n=6):
    a=np.array(im);m=a[...,3]==0;seen=np.zeros_like(m)
    for y,x in zip(*np.nonzero(m)):
        if seen[y,x]:continue
        st=[(y,x)];seen[y,x]=1;c=[]
        while st:
            p,q=st.pop();c.append((p,q))
            for d,e in((p+1,q),(p-1,q),(p,q+1),(p,q-1)):
                if 0<=d<256 and 0<=e<256 and m[d,e] and not seen[d,e]:seen[d,e]=1;st.append((d,e))
        if len(c)<=n:
            nb=[a[d,e] for p,q in c for d in(p-1,p,p+1) for e in(q-1,q,q+1) if 0<=d<256 and 0<=e<256 and a[d,e,3]]
            med=min(nb,key=lambda v:sum(abs(v.astype(int)-w).sum() for w in nb))
            for p,q in c:a[p,q]=med
    return Image.fromarray(a)
def b(n):return fill(Image.open(B+n+'/f_00.png').convert('RGBA'))
import sys
K2=sys.argv[1] if len(sys.argv)>1 else 'a_kusarigama3'
kat=Image.open(R+'tools/pixellab/pxa/base/h01_w0guard256.png').convert('RGBA')
atk=Image.open('j3f/f_03.png').convert('RGBA');bb=atk.getbbox()
c=Image.new('RGBA',(256,256));cr=atk.crop(bb);print('katana attack',cr.size);c.paste(cr,((256-cr.width)//2,244-cr.height),cr)
rows=[[kat]+[b('g_'+k) for k in('tessen','kusarigama','ring','bow')],[c,b('a_tessen'),b(K2),b('a_ring'),b('a_bow')]]
T=['A (katana)','O1  éventails de guerre','O2  kusarigama','O3  anneaux tranchants','O4  arc à lames']
def board(bg,fg,s):
    o=Image.new('RGBA',(256*5,280*2),bg)
    for r,row in enumerate(rows):
        for i,im in enumerate(row):
            x=im.getbbox();o.alpha_composite(im,(256*i,280*r+20+ (244-x[3])))
    o=o.resize((o.width*s,o.height*s),0);d=ImageDraw.Draw(o);f=ImageFont.truetype(F,12*s)
    for i,t in enumerate(T):d.text((256*i*s+8*s,6*s),t,fill=fg,font=f)
    return o.convert('RGB')
import subprocess
F=subprocess.check_output(['fc-match','-f','%{file}','sans:bold']).decode()
if __name__=='__main__':
    import os;os.makedirs('vr/weaponB',exist_ok=True)
    board((60,60,70),'white',2).save('vr/weaponB/options_v2.png');board((60,60,70),'white',4).save('vr/weaponB/options_v2_2x.png')
    board((255,255,255),'black',2).save('w/opt_white.png')
