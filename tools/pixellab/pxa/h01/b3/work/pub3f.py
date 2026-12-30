"""Batch 3 clips: 2x contact sheets (white, dark), GIFs at the game's own ticks and at half speed, ticks.json."""
import json,os
from lib import *
from mkb3f import C,LEN
O=S+'vr/batch3/r4/';os.makedirs(O,exist_ok=True)
json.dump({m:[n for _,n in C[m]] for m in C},open(S+'w/c3/ticks.json','w'),indent=1)
def times(t,k):                     # GIF delays are multiples of 10 ms: round the running total, not each frame, so the length stays right
    o=[];a=s=0
    for n in t:a+=n*1000*k/60;d=max(20,round((a-s)/10)*10);o.append(d);s+=d
    return o
for m in C:
    t=[n for _,n in C[m]];fr=[Image.open(S+f'w/c3/{m}/f_{i:02d}.png') for i in range(len(t))]
    bb=[b for b in(f.getbbox() for f in fr) if b]      # the hidden frame is empty
    L=[min(b[j] for b in bb)-3 for j in(0,1)]+[max(b[j] for b in bb)+3 for j in(2,3)]
    for bg in('white','dark'):sheet(fr,6,bg,2,L).save(O+f'{m}_{bg}.png')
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
