from refsheet import *;from poses import K
import os
os.makedirs(S+'pg',exist_ok=True)
def guide(q):
    q=dict(q);Z=4;im=Image.new('RGBA',(256*Z,256*Z));d=ImageDraw.Draw(im);U=156*Z;P=lambda k:(128*Z+q[k][0]*U,243*Z-q[k][1]*U)
    def limb(ks,c,w):
        v=[P(k) for k in ks];d.line(v,fill=c,width=w*Z,joint='curve')
        for x,y in v:d.ellipse((x-w*Z/2,y-w*Z/2,x+w*Z/2,y+w*Z/2),fill=c)
    limb(('hip','kb','fb'),(110,130,170,255),13);limb(('sh','eb','hb'),(110,130,170,255),11);limb(('hip','kf','ff'),(60,70,110,255),13);limb(('neck','hip'),(60,70,110,255),20);limb(('sh','ef','hf'),(200,120,60,255),11)
    x,y=P('head');r=17*Z;d.ellipse((x-r,y-r,x+r,y+r),fill=(60,70,110,255));return im.resize((256,256),1)
if __name__=='__main__':
    o=Image.new('RGBA',(256*7,256*3),'white')
    for a,(m,v) in enumerate(K.items()):
        for i,q in enumerate(v):
            g=guide(q);g.save(S+f'pg/{m}{i}.png');o.alpha_composite(g,(a*256,i*256))
            t=math.radians(q['sw']);h=(a*256+128+q['hf'][0]*156,i*256+243-q['hf'][1]*156);ImageDraw.Draw(o).line([h,(h[0]+math.cos(t)*98,h[1]-math.sin(t)*98)],fill='red',width=2)
    o.save(S+'w/pg.png')
