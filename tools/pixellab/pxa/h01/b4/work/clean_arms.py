"""Batch 4 r2: erase the leftover second right arm behind her back -> <pose>_k/f_00.png (the PixelLab seed stays untouched)."""
from PIL import Image,ImageDraw
import numpy as np,os
B=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))+'/'
C={'usmash2_j':[(110,99),(123,99),(123,117),(120,131),(118,134),(110,134)],
   'dsmash1_i':[(107,131),(110,130),(114,134),(116,142),(111,146),(104,152),(98,153),(98,141),(104,139)],
   'dsmash0_j':[(122,146),(129,146),(129,152),(127,157),(122,157)],
   'dair2_h':[(118,137),(121,136),(124,134),(124,145),(118,145)]}
for f,p in C.items():
    a=np.array(Image.open(B+f+'/f_00.png').convert('RGBA'));m=Image.new('L',(256,256));ImageDraw.Draw(m).polygon(p,fill=1,outline=1)
    m=(np.array(m)>0)&(a[...,3]>0);assert m.sum()>20,f
    a[m]=0;n=np.zeros_like(m);n[1:]|=m[:-1];n[:-1]|=m[1:];n[:,1:]|=m[:,:-1];n[:,:-1]|=m[:,1:]
    a[n&(a[...,3]>0)]=(10,5,12,255)          # close the outline along the cut
    d=B+f[:-1]+'k';os.makedirs(d,exist_ok=True);Image.fromarray(a).save(d+'/f_00.png');print(f,m.sum())
