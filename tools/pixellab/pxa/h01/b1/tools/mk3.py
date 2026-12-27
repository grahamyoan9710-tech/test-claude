from comp import *
F1=frame('j3b_s26',0,(136,105),97,disc(136,105,9),(0,8),behind=True,dx=-14)
F2=frame('j3b_s23',2,(125,95),110,disc(125,95,10),(-4,12),behind=True,dx=-14,erase=[[(173,214),(179,214),(179,232),(173,232)]])
F3=frame('j3_s13',3,(170,143),2,disc(170,143,8),(0,10),behind=True,dx=-8,erase=[[(90,207),(95,205.5),(100,205.5),(101,211),(100,217),(89,216)]])
F4=frame('j3b_s23',4,(155,180),-22.8,disc(155,180,8),(4,11),dx=-8,erase=[[(177,185),(192,185),(192,204),(183,204),(178,196)]])
F9=frame('j3b_s23',6,(145,181),-22.8,disc(143,181,8),(2,7),dx=-8,erase=[[(176,190),(182,190),(182,199),(177,199)]])
F10=frame('j3b_s23',7,(117,182),-22.8,disc(117,182,8),(0,2),dx=-6)
g=canon(*load('w0_jab3'));fr=[g[0],F1,F2,F3,F4,F4,F4,F4,F4,F9,F10,g[11]]
if __name__=='__main__':
    import os;os.makedirs(S+'j3f',exist_ok=True)
    for i,f in enumerate(fr):f.save(S+f'j3f/f_{i:02d}.png')
    for bg in BG:sheet([fr[i] for i in(0,1,2,3,4,9,10,11)],4,bg,2,(45,0,295,250)).save(S+f'w/n3_{bg}.png');sheet([fr[i] for i in(1,2,3,4,9,10)],3,bg,4,(40,85,200,246)).save(S+f'w/z3_{bg}.png')
