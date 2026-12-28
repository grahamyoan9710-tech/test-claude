import sys,json,time,os;sys.path[:0]=['/home/yoyo/test-claude/tools/pixellab/tools','/tmp/claude-1000/s/340901590521/scratchpad']
import pxcli
from lib import *
from ov import ov
REF=R+'tools/pixellab/pxa/base/h01_guard_fists256.png'
SUBJ=("adult woman, very long silver-white ponytail tied high with red ribbons and beads, red eyes, black sleeveless top, long white coat "
 "with red-gold flames worn off the shoulders, wide white sleeves with gold trim, red belt, black fingerless gloves, baggy black trousers, red and black boots, both hands closed in fists")
def refkp():
    p=S+'w/fists.json'
    if not os.path.exists(p):
        t,sc,_=pxcli.call('estimate_skeleton',{'image':pxcli.upload(REF)});j=pxcli.job_id_of(t,sc)
        for k in range(30):
            time.sleep(8);t,sc,r=pxcli.call('estimate_skeleton',{'job_id':j})
            if sc.get('keypoints'):break
        json.dump(sc['keypoints'],open(p,'w'))
    return json.load(open(p))
# pose: neck, nose, Rs,Re,Rw, Ls,Le,Lw, Rh,Rk,Ra, Lh,Lk,La (pixels of the 256 canvas); R = image-left side
L=['NECK','NOSE','RIGHT SHOULDER','RIGHT ELBOW','RIGHT ARM','LEFT SHOULDER','LEFT ELBOW','LEFT ARM','RIGHT HIP','RIGHT KNEE','RIGHT LEG','LEFT HIP','LEFT KNEE','LEFT LEG']
def kp(pose,ref):
    D={k['label']:k for k in ref};nx,ny=pose[1];n0=D['NOSE'];o=[]
    P=dict(zip(L,pose))
    for k in ref:
        l=k['label']
        x,y=(P[l][0]/256,P[l][1]/256) if l in P else (nx/256+k['x']-n0['x'],ny/256+k['y']-n0['y'])
        z=k['z_index']
        if 'ELBOW' in l or 'ARM' in l: z=9
        o.append({'label':l,'x':round(x,4),'y':round(y,4),'z_index':z})
    return o
def run(name,poses,seeds,action,subj=SUBJ):
    ref=refkp();ks=[kp(p,ref) for p in poses]
    b=Image.new('RGBA',(256,256));o=[ov(b,k,2) for k in ks]
    W=Image.new('RGB',(512*len(o),512));[W.paste(x.convert('RGB'),(i*512,0)) for i,x in enumerate(o)];W.save(S+f'w/{name}_skel.png')
    up=pxcli.upload(REF);outs=[]
    for s in seeds:
        out=R+f'tools/pixellab/pxa/h01/b1/{name}_s{s}';outs.append(out)
        pxcli.submit(out,'animate_with_skeleton_v3',{'description':subj,'action':action,'direction':'south-east','first_frame_keypoints':ref,'keypoints':ks,'first_frame_url':up,'seed':s},{'tool':'skeleton','poses':poses})
    for out in outs:
        r=__import__('subprocess').run(['python3',R+'tools/pixellab/tools/pxcli.py','wait',out,'--timeout','1200'],capture_output=True,text=True);print(out[-20:],(r.stdout+r.stderr)[-200:])
