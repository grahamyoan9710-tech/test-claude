"""python3 pub4f.py <r3|r4> [move ...]. Batch 4 clips: 2x contact sheets (white, dark), GIFs at the game's own ticks and at half speed, ticks.json."""
import json,os,sys
from lib import *
from mkb4f import C,LEN,HIT,spans
O=S+f'vr/batch4/{sys.argv[1]}/';os.makedirs(O,exist_ok=True)
json.dump({m:[n for _,n in C[m]] for m in C},open(S+'w/c4/ticks.json','w'),indent=1)
def times(t,k):                     # GIF delays are multiples of 10 ms: round the running total, not each frame, so the length stays right
    o=[];a=s=0
    for n in t:a+=n*1000*k/60;d=max(20,round((a-s)/10)*10);o.append(d);s+=d
    return o
from PIL import ImageDraw
rows=[]
for m in(sys.argv[2:] or C):
    t=[n for _,n in C[m]];fr=[Image.open(S+f'w/c4/{m}/f_{i:02d}.png') for i in range(len(t))]
    bb=[b for b in(f.getbbox() for f in fr) if b]      # the hidden frame is empty
    L=[min(b[j] for b in bb)-3 for j in(0,1)]+[max(b[j] for b in bb)+3 for j in(2,3)]
    for bg in('white','dark'):sheet(fr,6,bg,2,L).save(O+f'{m}_{bg}.png')
    assert all(b[3]<=361 for b in bb),m
    hit={d for d,_,_ in HIT[m]};w,h=L[2]-L[0],L[3]-L[1]
    r=Image.new('RGBA',(w*len(fr),h+16),BG['dark']);g=ImageDraw.Draw(r)
    for i,(f,(d,a,b)) in enumerate(zip(fr,spans(m))):
        r.alpha_composite(f.crop(L),(w*i,16));g.text((w*i+4,2),f'{m if i==0 else ""} {i}: t{a}-{b}'+(' HIT' if d in hit else ''),fill=(255,90,90) if d in hit else (200,200,200))
    rows.append(r)
    G=[]
    for f in fr:
        c=Image.new('RGBA',f.size,BG['dark']);c.alpha_composite(f);c=c.crop(L).convert('RGB');G.append(c.resize((c.width*3,c.height*3),0))
    w=Image.new('RGB',(G[0].width,G[0].height*len(G)))
    for i,c in enumerate(G):w.paste(c,(0,i*c.height))
    pal=w.quantize(255,dither=0);Q=[c.quantize(palette=pal,dither=0) for c in G]
    for n,k in(('real',1),('half',2)):
        d=times(t,k);assert abs(sum(d)-LEN[m]*1000*k/60)<=20,(m,sum(d));d[-1]+=400
        Q[0].save(O+f'{m}_{n}.gif',save_all=True,append_images=Q[1:],duration=d,loop=0,disposal=1)
        g=Image.open(O+f'{m}_{n}.gif');got=[]
        for i in range(g.n_frames):g.seek(i);got.append(g.info['duration'])
        print(m,n,g.size,g.n_frames,got);assert sum(got)==sum(d) and min(got)>=20
if sys.argv[2:]:sys.exit()
W=max(r.width for r in rows);A=Image.new('RGBA',(W,sum(r.height for r in rows)),BG['dark']);y=0
for r in rows:A.alpha_composite(r,(0,y));y+=r.height
A.convert('RGB').save(O+'all_clips.png');print(A.size)
