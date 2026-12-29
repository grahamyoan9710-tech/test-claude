from lib import *
from mkb3 import P,AIR
import os
def label(k,diag):                  # list of connected pieces, each a list of (y,x)
    k=k.copy();out=[];nb=[(y,x) for y in(-1,0,1) for x in(-1,0,1) if (y or x) and (diag or not(y and x))]
    for y,x in zip(*np.where(k)):
        if not k[y,x]:continue
        k[y,x]=0;q=[(y,x)]
        for v,u in q:
            for b,c in nb:
                if 0<=v+b<k.shape[0] and 0<=u+c<k.shape[1] and k[v+b,u+c]:k[v+b,u+c]=0;q.append((v+b,u+c))
        out.append(q)
    return out
D='/home/yoyo/test-claude-hakuen3/tools/pixellab/pxa/h01/b3/keys/';os.makedirs(D,exist_ok=True)
for m in P:
    for i in range(len(P[m])):
        z=Image.open(S+f'w/k3_{m}_{i}.png');a=np.array(z);al=a[...,3]
        ps=label(al>0,1);n=len(ps)
        for q in ps:
            if len(q)<12:
                for y,x in q:a[y,x]=0
        al=a[...,3];n2=len(label(al>0,1));hs=[len(q) for q in label(al==0,0) if len(q)<6]
        for q in label(al==0,0):        # 1-3 px pinholes: take the darkest pixel around
            if len(q)<4:
                for y,x in q:
                    c=[a[v,u].copy() for v,u in((y-1,x),(y+1,x),(y,x-1),(y,x+1)) if a[v,u,3]];a[y,x]=min(c,key=lambda t:int(t[:3].sum())) if c else a[y,x]
        al=a[...,3]
        semi=int(((al>0)&(al<255)).sum());bot=int(np.where(al.any(1))[0].max())
        print(m,i,'pieces',n,'->',n2,'small holes',hs,'semi',semi,'lowest',bot)
        assert semi==0 and bot<=360 and n2==1
        assert al[0].max()==0 and al[:,0].max()==0 and al[:,-1].max()==0
        Image.fromarray(a).save(D+f'{m}_{i}.png')
