from lib import *
PICK=dict(ftilt='raa',utilt='raa',dtilt='rar',nair='aas',fair='asr',ledgeattack='arr',getupattack='rrr')
PICK.update(ftilt='rra',utilt='laa',dtilt='llr',nair='kas',fair='alk',ledgeattack='nrr',getupattack='trr')  # round 2
def raw(m,i):
    im=Image.open(R+f'tools/pixellab/pxa/h01/b2/{m}{i}_{PICK[m][i]}/f_00.png').convert('RGBA')
    return im.transpose(0) if (m,i)==('getupattack',2) else im
