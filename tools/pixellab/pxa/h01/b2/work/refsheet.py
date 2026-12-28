from lib import *
from PIL import ImageDraw,ImageFont
import subprocess,math
def font(s,b=True): return ImageFont.truetype(subprocess.check_output(['fc-match','-f','%{file}','sans:bold' if b else 'sans'],text=True),s)
def stick(p,W,H,U,sword_len=.66,air=0):
    """Own figure facing right. p: joints in body heights from the floor point under the hips; sw = blade angle, 0 forward, 90 up; cut = side the edge moves to."""
    im=Image.new('RGB',(W*3,H*3),'white');d=ImageDraw.Draw(im);u=U*3;ox=W*3*p.get('ox',.36);oy=(H-14)*3
    P=lambda k:(ox+p[k][0]*u,oy-p[k][1]*u)
    d.line([(0,oy),(W*3,oy)],fill=(170,170,170),width=6)
    for ks,c in((('hip','kb','fb'),(120,120,135)),(('sh','eb','hb'),(120,120,135)),(('hip','kf','ff'),(40,40,55)),(('neck','hip'),(40,40,55)),(('sh','ef','hf'),(40,40,55))):
        q=[P(k) for k in ks];d.line(q,fill=c,width=27,joint='curve')
        for x,y in q:d.ellipse((x-13,y-13,x+13,y+13),fill=c)
    x,y=P('head');r=.075*u;d.ellipse((x-r,y-r,x+r,y+r),fill=(40,40,55));d.polygon([(x+r*.7,y-r*.5),(x+r*1.5,y+r*.1),(x+r*.7,y+r*.6)],fill=(40,40,55))
    a=math.radians(p['sw']);h=P('hf');t=(h[0]+math.cos(a)*sword_len*u,h[1]-math.sin(a)*sword_len*u);b=(h[0]-math.cos(a)*.14*u,h[1]+math.sin(a)*.14*u)
    d.line([b,h],fill=(150,100,30),width=18);d.line([h,t],fill=(200,30,45),width=12)
    s=p.get('cut',0)  # edge side: -1 clockwise (down when the blade points forward), +1 the other way
    if s:
        n=(-math.sin(a)*s,-math.cos(a)*s);m=((h[0]*.35+t[0]*.65),(h[1]*.35+t[1]*.65));e=(m[0]+n[0]*.2*u,m[1]+n[1]*.2*u)
        d.line([m,e],fill=(30,110,220),width=12);k=.045*u;g=(-n[1],n[0])
        d.polygon([(e[0]+n[0]*k*1.6,e[1]+n[1]*k*1.6),(e[0]+g[0]*k,e[1]+g[1]*k),(e[0]-g[0]*k,e[1]-g[1]*k)],fill=(30,110,220))
    im=im.resize((W,H),1);return im.transpose(0) if p.get('flip') else im
def compare(rows,out,cw=300,ch=420,box=None,U=150,foot=''):
    """rows: (title, reference line, [(frame image on the canonical canvas, stick joints, label)])"""
    f1,f2=font(20),font(15,False);n=max(len(r[2]) for r in rows);gw=cw*2+10;Wt=gw*n;rh=ch+84
    im=Image.new('RGB',(Wt,rh*len(rows)+34),'white');d=ImageDraw.Draw(im)
    for r,(t,ref,cells) in enumerate(rows):
        y=r*rh;d.rectangle((0,y,Wt,y+56),fill=(236,236,240));d.text((10,y+5),t,fill='black',font=f1);d.text((10,y+32),ref,fill=(60,60,70),font=f2)
        for c,(fr,p,lab) in enumerate(cells):
            x=c*gw;im.paste(stick(p,cw,ch,U*2),(x,y+58))
            b=box or fr.getbbox();s=fr.crop(b);s=s.resize((s.width*2,s.height*2),0)
            im.paste(s.convert('RGB') if 0 else Image.alpha_composite(Image.new('RGBA',s.size,'white'),s).convert('RGB'),(x+cw+(cw-s.width)//2,y+58+ch-14-s.height));d.text((x+8,y+58+ch+2),lab,fill='black',font=f2)
            d.line([(x+gw-5,y+60),(x+gw-5,y+58+ch)],fill=(210,210,215),width=2)
    d.text((10,rh*len(rows)+8),foot,fill=(90,90,100),font=f2);im.save(out);print(im.size)
