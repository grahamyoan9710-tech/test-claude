# Key-pose plan for Hakuen jab2 (rising cut) + jab3 (overhead cut). Pixel coords on the 256 canvas; facing right.
# Each pose: hips (dx,dy), lean (chest x shift), front ankle x, near wrist (x,y), blade angle (deg, 0=right, +=up), two_hands.
import json,math
B={'NOSE':(128,123),'NECK':(120,140),'RIGHT SHOULDER':(107,140),'RIGHT ELBOW':(102,161),'RIGHT ARM':(101,179),
   'LEFT SHOULDER':(133,139),'LEFT ELBOW':(141,161),'LEFT ARM':(153,174),'RIGHT HIP':(116,178),'RIGHT KNEE':(108,208),
   'RIGHT LEG':(102,234),'LEFT HIP':(136,178),'LEFT KNEE':(141,208),'LEFT LEG':(143,234),
   'RIGHT EYE':(123,119),'LEFT EYE':(132,119),'RIGHT EAR':(115,117),'LEFT EAR':(130,117)}
Z={'NOSE':-2,'NECK':-2,'RIGHT SHOULDER':0,'RIGHT ELBOW':0,'RIGHT ARM':0,'LEFT SHOULDER':-4,'LEFT ELBOW':-4,'LEFT ARM':-4,
   'RIGHT HIP':-1,'RIGHT KNEE':-1,'RIGHT LEG':-1,'LEFT HIP':-3,'LEFT KNEE':-3,'LEFT LEG':-3,'RIGHT EYE':-1,'LEFT EYE':-3,'RIGHT EAR':0,'LEFT EAR':-4}
HEAD=['NOSE','RIGHT EYE','LEFT EYE','RIGHT EAR','LEFT EAR']
def elbow(sh,wr,bend):  # bend >0 pushes the elbow down/out, perpendicular to shoulder->wrist
    mx,my=(sh[0]+wr[0])/2,(sh[1]+wr[1])/2; dx,dy=wr[0]-sh[0],wr[1]-sh[1]; L=math.hypot(dx,dy) or 1
    reach=40  # upper+lower arm ~ 2x20 px; shorter span -> more bend
    b=max(2.0,math.sqrt(max(0,(reach/2)**2-(L/2)**2)))*bend
    return (mx-dy/L*b, my+dx/L*b) if dx>=0 else (mx+dy/L*b, my-dx/L*b)
def pose(hx=0,hy=0,lean=0,front=143,wr=None,ang=-25,two=False,bend=1.0):
    P={}
    for k,(x,y) in B.items():
        if k in ('RIGHT LEG','LEFT LEG','RIGHT KNEE','LEFT KNEE'): continue
        sx=hx+(lean if k not in ('RIGHT HIP','LEFT HIP') else 0)
        P[k]=(x+sx,y+hy)
    P['RIGHT LEG']=(102,234); P['LEFT LEG']=(front,234)
    for s,h,a in (('RIGHT','RIGHT HIP','RIGHT LEG'),('LEFT','LEFT HIP','LEFT LEG')):
        hp,an=P[h],P[a]; P[s+' KNEE']=((hp[0]+an[0])/2+3+hy*0.5,(hp[1]+an[1])/2)
    if wr is None: wr=(B['RIGHT ARM'][0]+hx+lean,B['RIGHT ARM'][1]+hy)
    P['RIGHT ARM']=wr; P['RIGHT ELBOW']=elbow(P['RIGHT SHOULDER'],wr,bend)
    if two:
        d=(math.cos(math.radians(ang)),-math.sin(math.radians(ang)))
        lw=(wr[0]-9*d[0],wr[1]-9*d[1]); P['LEFT ARM']=lw; P['LEFT ELBOW']=elbow(P['LEFT SHOULDER'],lw,bend)
    else:
        P['LEFT ELBOW']=(B['LEFT ELBOW'][0]+hx+lean,B['LEFT ELBOW'][1]+hy); P['LEFT ARM']=(B['LEFT ARM'][0]+hx+lean,B['LEFT ARM'][1]+hy)
    return {'P':P,'ang':ang,'wr':wr,'two':two}
G=pose()                                                                           # guard = the idle pose, blade low forward
POSES={
 'guard':G,
 # jab2: rising cut, low-back -> high-forward
 'j2_ant': pose(hx=-2,hy=8,lean=3,wr=(130,196),ang=-28,two=True),                 # sink low, blade pointing down in front (gedan)
 'j2_swing':pose(hx=2,hy=6,lean=4,front=149,wr=(134,196),ang=-15,two=True),       # step in, blade sweeps forward low
 'j2_hit': pose(hx=3,hy=1,lean=5,front=149,wr=(162,132),ang=55,two=True,bend=0.4),# IMPACT: arms extended up-forward, blade 55 deg up
 'j2_fol': pose(hx=2,hy=0,lean=3,front=149,wr=(172,126),ang=85,two=True,bend=0.4),# follow-through: arms forward at chin height, blade straight up
 'j2_set': pose(hx=2,hy=2,lean=3,front=149,wr=(172,129),ang=88,two=True,bend=0.4),# settle (held)
 'j2_rec1':pose(hx=1,hy=2,lean=1,front=146,wr=(160,146),ang=60,two=True),          # lowering
 'j2_rec2':pose(hx=0,hy=2,lean=0,front=144,wr=(130,166),ang=15,two=True),          # back to guard
 'j2_rec3':pose(hx=0,hy=1,wr=(110,178),ang=-15),                                   # one hand, blade forward
 # jab3: heavy overhead cut into a low lunge
 'j3_up':  pose(hx=-2,hy=0,lean=-3,wr=(104,128),ang=135,two=True,bend=0.8),        # lift blade to the back shoulder (hasso), face clear
 'j3_cham':pose(hx=4,hy=1,lean=-2,front=156,wr=(100,120),ang=160,two=True,bend=0.8),# step in, blade cocked back behind the shoulder
 'j3_hit': pose(hx=8,hy=10,lean=8,front=162,wr=(182,160),ang=-5,two=True,bend=0.3),# IMPACT: lunge, arms extended, blade level
 'j3_fol': pose(hx=8,hy=11,lean=8,front=162,wr=(184,176),ang=-30,two=True,bend=0.4),# follow-through: blade cuts down-forward (held)
 'j3_rec1':pose(hx=5,hy=6,lean=4,front=156,wr=(166,180),ang=-28,two=True),         # rise out of the lunge
 'j3_rec2':pose(hx=2,hy=3,lean=1,front=148,wr=(118,182),ang=-25),                   # front foot back, one hand
}
ORDER=list(POSES)   # the 15 frames sent to PixelLab, in this order
SEQ={  # 12 frames each, impact at index 3 (same as the raylib clips)
 'w0_jab2':['guard','j2_ant','j2_swing','j2_hit','j2_fol','j2_set','j2_set','j2_set','j2_rec1','j2_rec2','j2_rec3','guard'],
 'w0_jab3':['guard','j3_up','j3_cham','j3_hit','j3_fol','j3_fol','j3_fol','j3_fol','j3_fol','j3_rec1','j3_rec2','guard'],
}
BEHIND={'j2_fol','j2_set','j2_rec1','j3_up','j3_cham'}  # overhead: arms pass behind the head so the face stays visible
def kp(P,behind=False): return [{'label':k,'x':round(x/256,4),'y':round(y/256,4),'z_index':(-8 if behind and ('ELBOW' in k or k.endswith(' ARM')) else Z[k])} for k,(x,y) in P.items()]
if __name__=='__main__':
    assert len(ORDER)<=15 and all(len(s)==12 for s in SEQ.values())
    json.dump([kp(POSES[n]['P']) for n in ORDER],open('keypoints.json','w'))
    json.dump([kp(POSES[n]['P'],True) for n in sorted(BEHIND,key=ORDER.index)],open('keypoints_behind.json','w'))
    from PIL import Image,ImageDraw
    g=Image.new('RGB',(256*len(ORDER),256),(60,60,70));d=ImageDraw.Draw(g)
    bones=[('NECK','RIGHT SHOULDER'),('RIGHT SHOULDER','RIGHT ELBOW'),('RIGHT ELBOW','RIGHT ARM'),('NECK','LEFT SHOULDER'),('LEFT SHOULDER','LEFT ELBOW'),('LEFT ELBOW','LEFT ARM'),
           ('NECK','RIGHT HIP'),('RIGHT HIP','RIGHT KNEE'),('RIGHT KNEE','RIGHT LEG'),('NECK','LEFT HIP'),('LEFT HIP','LEFT KNEE'),('LEFT KNEE','LEFT LEG'),('NECK','NOSE')]
    for i,n in enumerate(ORDER):
        P=POSES[n]['P'];o=i*256
        for a,b in bones: d.line([(P[a][0]+o,P[a][1]),(P[b][0]+o,P[b][1])],fill=(255,200,0) if 'LEFT' in a+b else (0,220,255),width=2)
        w=POSES[n]['wr'];t=math.radians(POSES[n]['ang'])
        d.line([(w[0]+o-20*math.cos(t),w[1]+20*math.sin(t)),(w[0]+o+90*math.cos(t),w[1]-90*math.sin(t))],fill=(255,255,255),width=2)
        d.line([(o,234),(o+255,234)],fill=(90,90,100));d.text((o+4,4),n,fill=(255,255,255))
    g.save('/tmp/claude-1000/s/417652950276/scratchpad/plan.png')
