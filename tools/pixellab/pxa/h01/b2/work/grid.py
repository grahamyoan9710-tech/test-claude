import sys
from PIL import Image,ImageDraw
R='/home/yoyo/test-claude-hakuen/tools/pixellab/pxa/h01/b2/'
out,*ps=sys.argv[1:];Z=4;n=4;rows=-(-len(ps)//n)
o=Image.new('RGB',(n*200*Z,rows*200*Z),'white')
for j,p in enumerate(ps):
    im=Image.open(f'{R}{p}/f_00.png').convert('RGBA');bb=im.getbbox();x0=max(0,min(56,(bb[0]+bb[2])//2-100));y0=max(0,min(56,(bb[1]+bb[3])//2-100))
    w=Image.new('RGBA',(256,256),'white');w.alpha_composite(im);t=w.crop((x0,y0,x0+200,y0+200)).resize((200*Z,200*Z),0).convert('RGB');d=ImageDraw.Draw(t)
    for v in range(0,256,20):
        if x0<v<x0+200:d.line(((v-x0)*Z,0,(v-x0)*Z,800),fill=(150,190,255));d.text(((v-x0)*Z+2,20),str(v),fill='blue')
        if y0<v<y0+200:d.line((0,(v-y0)*Z,800,(v-y0)*Z),fill=(150,190,255));d.text((2,(v-y0)*Z),str(v),fill='blue')
    d.text((40,2),p+' '+str(bb),fill='red');o.paste(t,(j%n*800,j//n*800))
o.save(out)
