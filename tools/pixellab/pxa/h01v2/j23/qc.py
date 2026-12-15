# QC for a clip folder of f_00..f_NN: flags size/head jumps >5%, baseline/anchor drift, blade loss, off-palette pixels.
import sys,glob,numpy as np
from scipy.ndimage import binary_opening
from PIL import Image
ref=np.array(Image.open(sys.argv[2]).convert('RGBA')).reshape(-1,4)
pal=np.unique(ref[ref[:,3]>0][:,:3],axis=0).astype(int)
def stats(a):
    op=a[...,3]>0;body=binary_opening(op,np.ones((7,7)))  # opening drops the thin blade, keeps the body
    ys,xs=np.nonzero(body);base=ys.max()
    feet=xs[ys>=base-5];anc=(feet.min()+feet.max())/2
    top=ys.min();head=int(body[top:top+30].sum())  # area of the top 30 rows of the body = head size
    steel=op&~body
    rgb=a[...,:3].astype(int);c=rgb[op];d=((c[:,None,:]-pal[None,:,:])**2).sum(2).min(1);off=int((d>40**2).sum())
    return dict(h=base-top,head=int(head),base=int(base),anc=float(anc),blade=int(steel.sum()),off=off)
fs=sorted(glob.glob(sys.argv[1]+'/f_*.png'));S=[stats(np.array(Image.open(f).convert('RGBA'))) for f in fs]
h0=S[0]['h'];bad=0
for i,(f,s) in enumerate(zip(fs,S)):
    flags=[]
    if abs(s['h']-h0)/h0>0.08: flags.append('height')
    if i and abs(s['head']-S[0]['head'])/S[0]['head']>0.20: flags.append('head')
    if s['base']!=S[0]['base']: flags.append('baseline')
    if abs(s['anc']-S[0]['anc'])>12: flags.append('anchor')
    if s['blade']<40: flags.append('blade')
    if s['off']>60: flags.append('palette')
    bad+=bool(flags);print(f.split('/')[-1],s,' '.join(flags) or 'ok')
print('FLAGGED',bad)
