"""Batch 3 full clips: approved poses + PixelLab in-betweens, each drawing with its length in game ticks (60/s)."""
import sys,os
from mkb3 import *
from PIL import ImageOps
IB=O+'ib_{}/f_{:02d}.png'
hip=lambda x,y:[(x-24,y-32),(x-8,y-34),(x+6,y-14),(x+15,y-10),(x+15,y+11),(x-4,y+13),(x-24,y+4)]   # near sleeve + hand around a hip fist
bx=lambda x,y,w=10,h=10:(x-w,y-h,x+w,y+h)
# (in-between, frame): spec in its own px, optional up-shift; kinds as in mkb3.T
F={
 ('nsin_1',2):('hilt',(122,170),18,hip(122,170),13),
 ('nscut_2',3):('cut',(196,145),3,bx(195,144),(122,167),8,0),
 ('nssh_1',2):('cut',(164,151),70,bx(164,151),(126,166),8,0),
 ('nssh_1',3):('cut',(171,161),181,bx(171,161),(124,170),14,0),
 ('nscl_1',1):('half',(166,175),bx(165,175),(131,180),(110,157,132,180)),
 ('nsup_1',2):('hilt',(119,169),18,hip(119,169)),
 ('nsup_1',3):('cut',(116,174),-22,bx(115,173),(126,168),14,0),
 ('ssin_1',2):('hilt',(127,167),14,hip(127,167),12),
 ('sssh_2',1):('cut',(85,165),187,bx(85,164),(140,173),5,1),
 ('sssh_2',2):('cut',(81,160),192,bx(81,158),(134,166),8,1),
 ('sssh_2',3):('cut',(114,161),200,bx(114,160),(131,156),14,0),
 ('sscl_1',4):('half',(163,154),bx(163,154),(131,164),None),
 ('sscl_1',5):('half',(151,163),bx(151,163),(128,171),None),
 ('sscl_1',6):('hilt',(134,167),16,hip(134,167)),
 ('sscl_1',7):('cut',(124,172),-22,bx(123,171),(128,164),14,0),
 ('usrise_2',1):('cut',(187,92),48,bx(187,91),(142,132),0,1),
 ('usab_1',1):('cut',(190,106),30,bx(190,106),(142,128),5,0),
 ('usspin_1',3):('cut',(192,105),2,bx(192,104),(138,130),4,0),
 ('uscd_2',2):('cut',(176,110),-28,bx(175,110),(142,131),6,1),
 ('usrec_1',3):('cut',(158,55),78,bx(158,54),(137,126),8,1),
 ('usrec_1',4):('cut',(163,129),20,bx(163,128),(131,132),10,0),
 ('usrec_1',6):('cut',(134,149),6,bx(133,148),(136,144),14,0),
 ('dsin_1',2):('hilt',(127,165),12,hip(127,165),12),
 ('dsrec_1',1):('cut',(182,135),-4,bx(182,135),(134,161),8,1),
 ('dsrec_1',2):('cut',(171,161),-14,bx(171,161),(132,161),10,1),
 ('dsrec_1',3):('cut',(155,178),-24,bx(155,177),(130,163),12,0),
 ('dsrec_1',4):('cut',(115,177),-22,bx(114,176),(128,163),14,0),
 ('ulin_2',3):('hilt',(123,181),18,hip(123,181),13),
 ('ulin_1',2):('hilt',(127,186),20,hip(127,186),5),
 ('ulin_1',3):('hilt',(128,187),20,hip(128,187)),
 ('ulsh_1',1):('cut',(209,188),10,bx(209,188),(147,172),-12,0),
 ('ulsh_1',2):('cut',(206,181),75,bx(206,180),(142,172),0,0),
 ('ulsh_1',3):('cut',(195,165),186,bx(195,165),(134,175),10,0),
 ('ulcl_1',3):('half',(171,170),bx(170,170),(139,175),(118,158,143,182)),
 ('ulcl_1',4):('thumb',(143,172),10,11,[(105,160),(128,164),(156,160),(156,182),(130,184),(108,186)]),
 ('ulcl_1',5):('thumb',(143,172),10,5,[(105,160),(128,164),(156,160),(156,182),(130,184),(108,186)]),
}
UP={('usrec_1',3):8,('usrec_1',4):18,('usrec_1',6):26}   # climbs back to the height the game draws the fall pose at
HID='hidden'
SNAP=[('guard',2),(('nscl_1',1),2)]     # the game enters every move from the drawn guard: sheathe fast, then the stance
C=dict(
 nspecial=[*SNAP,(0,4),(('nscut_2',3),1),(1,15),(('nssh_1',2),3),(('nssh_1',3),3),(2,4),(('nscl_1',1),3),(0,8),(('nsup_1',2),3),(('nsup_1',3),2),('guard',2)],
 sspecial=[*SNAP,(0,4),(HID,2),(1,8),(('sssh_2',1),2),(('sssh_2',2),2),(('sssh_2',3),2),(2,5),(('sscl_1',4),3),(('sscl_1',5),3),(('sscl_1',6),3),(('sscl_1',7),1),('guard',1)],
 uspecial=[(0,3),(('usrise_2',1),1),(1,3),(('usab_1',1),1),(2,4),(('usspin_1',3),4),(2,4),(('uscd_2',2),2),(3,8),(('usrec_1',3),3),(('usrec_1',4),3),(('usrec_1',6),4),('fall',4)],
 dspecial=[*SNAP,(0,18),(1,4),(2,10),(('dsrec_1',1),2),(('dsrec_1',2),3),(('dsrec_1',3),3),(('dsrec_1',4),3),('guard',5)],
 ultimate=[*SNAP,(('ulin_2',3),2),(('ulin_1',2),2),(('ulin_1',3),3),(0,23),(HID,6),(1,18),(('ulsh_1',1),3),(('ulsh_1',2),3),(('ulsh_1',3),3),(2,7),(('ulcl_1',3),3),(('ulcl_1',4),3),(('ulcl_1',5),2),(3,19),(('ulin_2',3),3),(('nsup_1',2),2),(('nsup_1',3),2),('guard',2)])
LEN=dict(nspecial=52,sspecial=40,uspecial=44,dspecial=52,ultimate=110)
KEYAT={'nspecial':[(0,4),(('nscut_2',3),8),(1,9)],'sspecial':[(HID,8),(1,10)],'uspecial':[(1,4),(2,8),(('usspin_1',3),12),(3,22)],'dspecial':[(0,4),(1,22),(2,26)],'ultimate':[(HID,34),(1,40),(3,82)]}   # tick each drawing must start on
def start(m,d):
    t=0
    for x,n in C[m]:
        if x==d:return t
        t+=n
for m in C:
    assert sum(n for _,n in C[m])==LEN[m],m
    if m!='uspecial':assert C[m][0][0]==C[m][-1][0]=='guard',m
    for d,t in KEYAT[m]:assert start(m,d)==t,(m,d,start(m,d))
def draw(m,d):
    if d==HID:return layer()
    if d in('guard','fall'):
        c=layer();c.paste(canon(*load('w0_jab3' if d=='guard' else 'w0_fall'))[0],(DX,FL-242));return c
    if isinstance(d,int):return Image.open(O+f'keys/{m}_{d}.png')
    b=gold(clean(Image.open(IB.format(*d))));mir=d[0]=='usspin_1'
    r=build(ImageOps.mirror(b) if mir else b,F[d],m=='uspecial')
    if mir:r=ImageOps.mirror(r)                       # the turned body: composed facing the foe, then mirrored whole
    if d in UP:c=layer();c.paste(r,(0,-UP[d]));r=c
    return r
if __name__=='__main__':
    from chk3 import fix
    for m in(sys.argv[1:] or C):
        os.makedirs(S+f'w/c3/{m}',exist_ok=True)
        for i,(d,n) in enumerate(C[m]):
            z=draw(m,d)
            if d not in(HID,'guard','fall') and not isinstance(d,int):z=fix(z,f'{m} {i} {d}')
            if d==('ulin_2',3):                     # stray red scrap between the coat hem and the calf
                p=np.array(z);p[329,166]=p[329,167]
                for y,x0,x1 in((330,164,167),(331,163,168),(332,163,168),(333,162,168),(334,161,168),(335,161,166),(336,162,166)):p[y,x0:x1+1]=0
                z=Image.fromarray(p)
            z.save(S+f'w/c3/{m}/f_{i:02d}.png')
