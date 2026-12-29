# ticks sum to the move's length; the drawn blow sits on its hitbox window
D=dict(ftilt=(24,'0,1,1,1,1,0,0,1,3,2,2,2,2,2,3,2,1',[(8,5,8)]),
 utilt=(26,'0,1,1,1,1,0,0,1,3,2,2,2,3,3,3,2,1',[(8,5,8)]),
 dtilt=(36,'1,1,1,2,1,1,1,1,3,2,3,3,3,4,4,3,2',[(8,9,14)]),
 nair=(38,'1,1,1,0,0,1,0,1,3,5,3,4,5,5,5,3',[(8,5,8),(10,13,18)]),
 fair=(38,'0,1,1,1,1,0,0,1,3,5,3,4,4,4,4,4,2',[(8,5,8),(10,13,18)]),
 ledgeattack=(32,'1,1,2,2,2,2,1,1,2,2,2,2,2,3,3,2,2',[(8,12,16)]),
 getupattack=(32,'2,1,1,1,2,2,2,1,3,1,1,3,3,2,2,3,2',[(8,12,15),(11,17,20)]))
f='assets/sprites/sheets.txt';L=open(f).read().split('\n')
for m,(dur,t,hits) in D.items():
    k=list(map(int,t.split(',')));i=[j for j,l in enumerate(L) if l.startswith(f'sheet h01 w0_{m} ')];assert len(i)==1
    p=L[i[0]].split();assert int(p[3])==len(k) and sum(k)==dur and len(p)==12,(m,len(k),sum(k),p)
    show=[d for d,n in enumerate(k) for _ in range(n)]
    for d,a,b in hits:assert show[a]==d and show[a-1]!=d and set(show[a:b])<={d,d+1},(m,show[a:b])  # d+1 = same drawing held
    L[i[0]]+=' 0 '+t;print(m,show)
open(f,'w').write('\n'.join(L))
