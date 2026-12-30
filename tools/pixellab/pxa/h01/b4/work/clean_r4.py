"""Batch 4 r4: dair0_m at the clip's scale (.84), with the outline pixels lost by the shrink put back -> dair0_k/f_00.png (the PixelLab seed stays untouched)."""
from mkb4 import *
b=np.array(shrink(gold(clean(Image.open(O+'dair0_m/f_00.png'))),.84));op=b[...,3]>0
lt=op&(b[...,:3].astype(int).sum(2)>200);n=np.zeros_like(op);n[1:]|=lt[:-1];n[:-1]|=lt[1:];n[:,1:]|=lt[:,:-1];n[:,:-1]|=lt[:,1:]
b[n&~op]=(10,5,12,255);os.makedirs(O+'dair0_k',exist_ok=True);Image.fromarray(b).save(O+'dair0_k/f_00.png');print((n&~op).sum(),'outline pixels')
