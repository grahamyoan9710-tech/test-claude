import os,re
import numpy as np
from PIL import Image
R='/home/yoyo/test-claude-hakuen/'; S='/tmp/claude-1000/s/340901590521/scratchpad/'
def line(anim):
    for l in open(R+'assets/sprites/sheets.txt'):
        p=l.split()
        if p[:3]==['sheet','h01',anim]: return p
def load(anim):
    p=line(anim);n,w,h=map(int,p[3:6]);im=Image.open(R+f'assets/sprites/h01_{anim}.png').convert('RGBA')
    return [im.crop((i*w,0,i*w+w,h)) for i in range(n)],float(p[6]),float(p[7])
def canon(fr,ax,ay,W=320,H=256,AX=128,AY=243):
    o=[]
    for f in fr:
        c=Image.new('RGBA',(W,H));c.paste(f,(int(round(AX-ax)),int(round(AY-ay))));o.append(c)
    return o
BG={'white':(255,255,255,255),'dark':(24,24,32,255),'magenta':(255,0,255,255)}
def sheet(fr,cols,bg,scale,box=None):
    if box: fr=[f.crop(box) for f in fr]
    w,h=fr[0].size;rows=-(-len(fr)//cols);s=Image.new('RGBA',(w*cols,h*rows),BG[bg])
    for i,f in enumerate(fr): s.alpha_composite(f,(i%cols*w,i//cols*h))
    return s.resize((s.width*scale,s.height*scale),0)
