# Placeholder app icon (2026-12-07, until the owner picks a final icon): planet with hard terminator + atmosphere rim, orbit arc, probe glow. RGB, no alpha.
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops
S=4096; N=1024
bg=(5,7,13)
img=Image.new("RGB",(S,S),bg)
# subtle vertical space gradient
grad=Image.new("RGB",(1,S))
for y in range(S):
    t=y/S; grad.putpixel((0,y),(int(5+10*(1-t)),int(7+12*(1-t)),int(13+26*(1-t))))
img=grad.resize((S,S))
d=ImageDraw.Draw(img)
random.seed(7)
for _ in range(140):
    x,y=random.randrange(S),random.randrange(S); r=random.choice([3,4,5,6,8])
    b=random.randint(90,220); d.ellipse([x-r,y-r,x+r,y+r],fill=(b,b,min(255,b+20)))
# planet
cx,cy,R=int(S*0.46),int(S*0.54),int(S*0.30)
L=(0.78,-0.55); L=(L[0]/math.hypot(*L),L[1]/math.hypot(*L))
planet=Image.new("RGB",(S,S),(0,0,0)); mask=Image.new("L",(S,S),0)
pp=planet.load(); mp=mask.load()
step=2
for y in range(cy-R,cy+R,step):
    for x in range(cx-R,cx+R,step):
        nx=(x-cx)/R; ny=(y-cy)/R; rr=nx*nx+ny*ny
        if rr>1: continue
        nz=math.sqrt(1-rr)
        ndl=nx*L[0]+ny*L[1]*1+nz*0.25
        lit=max(0.0,min(1.0,(ndl+0.05)/0.18))   # hard terminator
        band=0.5+0.5*math.sin(ny*9+math.sin(nx*3)*1.4)
        base=(int(70+60*band),int(110+50*band),int(150+40*band))
        amb=0.04
        k=amb+(1-amb)*lit*(0.55+0.45*max(0,ndl))
        c=(int(base[0]*k),int(base[1]*k),int(base[2]*k))
        for dy in range(step):
            for dx in range(step):
                pp[x+dx,y+dy]=c; mp[x+dx,y+dy]=255
mask=mask.filter(ImageFilter.GaussianBlur(2))
img.paste(planet,(0,0),mask)
# atmosphere rim: only where the sphere edge faces the sun
rim=Image.new("L",(S,S),0); rp=rim.load()
for k in range(7200):
    t=2*math.pi*k/7200; ex,ey=math.cos(t),math.sin(t)
    f=max(0.0,ex*L[0]+ey*L[1]); f=f**0.8
    if f<=0: continue
    for w in range(0,30,2):
        x=int(cx+(R+w-6)*ex); y=int(cy+(R+w-6)*ey)
        v=int(255*f*(1-w/30)); 
        if 0<=x<S and 0<=y<S and v>rp[x,y]: rp[x,y]=v
rim=rim.filter(ImageFilter.GaussianBlur(10))
img=Image.composite(Image.new("RGB",(S,S),(130,205,255)),img,rim)
# orbit ellipse, tilted; back half hidden by the planet
a,b,tilt=R*1.5,R*0.42,math.radians(-16)
def P(t):
    x,y=a*math.cos(t),b*math.sin(t)
    return cx+x*math.cos(tilt)-y*math.sin(tilt), cy+x*math.sin(tilt)+y*math.cos(tilt)
front=Image.new("L",(S,S),0); back=Image.new("L",(S,S),0)
fd,bd=ImageDraw.Draw(front),ImageDraw.Draw(back)
pts=[P(2*math.pi*k/2000) for k in range(2001)]
for k in range(2000):
    t=2*math.pi*k/2000
    (bd if math.sin(t)<0 else fd).line([pts[k],pts[k+1]],fill=210,width=14)
pm=Image.new("L",(S,S),0); ImageDraw.Draw(pm).ellipse([cx-R,cy-R,cx+R,cy+R],fill=255)
back=ImageChops.subtract(back,pm)
orb=ImageChops.lighter(front,back).filter(ImageFilter.GaussianBlur(2))
img=Image.composite(Image.new("RGB",(S,S),(110,215,255)),img,orb)
# probe on the front of the orbit, right side, with a warm engine glow
px,py=P(math.radians(25))
glow=Image.new("L",(S,S),0); gd=ImageDraw.Draw(glow)
gd.ellipse([px-160,py-160,px+160,py+160],fill=150); glow=glow.filter(ImageFilter.GaussianBlur(90))
img=Image.composite(Image.new("RGB",(S,S),(255,196,110)),img,glow)
d=ImageDraw.Draw(img); d.ellipse([px-42,py-42,px+42,py+42],fill=(255,242,220))
img=img.resize((N,N),Image.LANCZOS).convert("RGB")
img.save(sys.argv[1],optimize=True)
