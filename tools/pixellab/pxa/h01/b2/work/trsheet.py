"""Every trail frame over the drawing the game shows at that moment (60 fps ticks), 2x, dark."""
import sys
from PIL import Image,ImageDraw
R='/home/yoyo/test-claude-hakuen/';S='/tmp/claude-1000/s/340901590521/scratchpad/'
D=dict(ftilt=5,utilt=5,dtilt=9,nair=5,fair=5,ledgeattack=12,getupattack=12)   # first hit frame
SH={l.split()[2][3:]:l.split() for l in open(R+'assets/sprites/sheets.txt') if l.startswith('sheet h01 w0_')}
import re
TR={n:list(map(float,x.split())) for n,x in re.findall(r'SHEETLINE fx pfx_h01_a_(\w+) (.*)',open(S+'tr/log.txt').read())}
def cells(m):
    air=m in('nair','fair');A=(200,331 if air else 301);k=list(map(int,SH[m][-1].split(',')))
    show=[d for d,n in enumerate(k) for _ in range(n)]
    n,w,h,ax,ay=TR[m][:5];n,w,h=int(n),int(w),int(h);im=Image.open(S+f'tr/{m}.png').convert('RGBA');c=im.width//w;q=156/170;o=[]
    for t in range(-1,n):
        g=D[m]+t;f=Image.open(R+f'tools/pixellab/pxa/h01/b2/frames/{m}/f_{show[min(g,len(show)-1)]:02d}.png').convert('RGBA')
        z=Image.new('RGBA',(520,440),(24,20,34,255));z.alpha_composite(f,(60,20))
        if t>=0:
            e=im.crop((t%c*w,t//c*h,t%c*w+w,t//c*h+h)).resize((round(w*q),round(h*q)),Image.BILINEAR)
            p=Image.new('RGBA',z.size);p.paste(e,(round(60+A[0]-ax*q),round(20+A[1]-ay*q)));z.alpha_composite(p)
        o.append((g,z))
    return o
if __name__=='__main__':
    for m in D:
        o=cells(m);x0,y0,x1,y1=520,440,0,0
        for _,z in o:
            a=Image.new('RGBA',z.size,(24,20,34,255));from PIL import ImageChops
            b=ImageChops.difference(a.convert('RGB'),z.convert('RGB')).point(lambda v:255*(v>12)).getbbox();x0,y0,x1,y1=min(x0,b[0]),min(y0,b[1]),max(x1,b[2]),max(y1,b[3])
        w,h=x1-x0+6,y1-y0+6;C=6;W=Image.new('RGB',(C*w*2,-(-len(o)//C)*h*2),(24,20,34));d=ImageDraw.Draw(W)
        for i,(g,z) in enumerate(o):
            c=z.convert('RGB').crop((x0-3,y0-3,x1+3,y1+3)).resize((2*w,2*h),0);p=(i%C*2*w,i//C*2*h);W.paste(c,p);d.text((p[0]+8,p[1]+6),f'{m} frame {g}'+(' HIT' if i==1 else ''),fill=(255,220,120) if i==1 else (170,170,190),font_size=22)
        W.save(S+f'tr/{m}_trail.png')
        W.resize((W.width*1500//W.width,W.height*1500//W.width)).save(S+f'tr/v_{m}.png')
