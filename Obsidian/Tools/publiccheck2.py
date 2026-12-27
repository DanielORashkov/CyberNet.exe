# Wins the first fight with fireballs, runs to the second enemy and watches that opponent: python twofights.py <url> <tag>
from play import *
import touchplay, math, sys, io
REM=.33
from PIL import Image
url,tag=sys.argv[1:3]; name="pixel-land"; OUT=os.path.join(HERE,"shots","public"); os.makedirs(OUT,exist_ok=True)
W,H,_,(l,r,t,bt),_=PHONES[name]
x0=l+4; x1=W-10; y0=10; size=min(78,(H-y0)*.163,(x1-x0-21)/7.5); block=2*size+7
start=time.time(); LIMIT=float(sys.argv[3]) if len(sys.argv)>3 else 280
with Browser() as b:
    b.phone(name); b.open(url)
    while not b.js("!!document.querySelector('#touch-start.ready')"):
        time.sleep(.3); assert time.time()-start<120,"never ready"
    b.tap(b.w/2,b.h/2); touchplay.use_page_touches(b); time.sleep(5)
    ps=max(62,min(92,H*.2)); yy=H-y0-ps/2; R=(x0+ps*1.5+7,yy); J=(x1-ps*.65,yy)
    class C:
        def run(s,on): b.down(2,*R) if on else b.up(2)
        def jump(s,on): b.down(3,*J) if on else b.up(3)
    c=C()
    def at(col,row): return x1-(3-col)*size-(2-col)*7+size/2, H-(y0+row*(size+7)+size/2)
    SX,SY=x0+block/2,H-(y0+block/2); rad=block*.37*.95
    def quarter(side):
        b.down(1,SX,SY); time.sleep(.02); b.move(1,SX,SY+rad); time.sleep(.04)
        for i in range(1,5): a=math.radians(22.5*i); time.sleep(.02); b.move(1,SX+side*math.sin(a)*rad,SY+math.cos(a)*rad)
    def press(c0,r0=0): b.down(4,*at(c0,r0)); time.sleep(.06); b.up(4)
    def grab():
        d=b.call("Page.captureScreenshot",format="jpeg",quality=70,captureBeyondViewport=False)["data"]; return Image.open(io.BytesIO(base64.b64decode(d))).convert("RGB")
    def green(im,a,z):
        k=im.width/2402; xs=range(int(a*k),int(z*k)); y=int(60*k)
        return sum(1 for x in xs if (lambda p:p[1]>180 and p[0]<90 and p[2]<90)(im.getpixel((x,y))))/len(xs)
    def infight(im):  # the clock's black box and a white pause frame, and the burst button's place
        k=im.width/2402; return sum(im.getpixel((int(1190*k),int(60*k))))<120 and green(im,120,2370)>0
    part1(c); part2(c); time.sleep(5)
    for i in range(14): b.tap(b.w/2,b.h/2); time.sleep(.35)
    # reach the first enemy even if the jumps were off
    def reach(seconds):
        c.run(True); t0=time.time(); ok=False
        while time.time()-t0<seconds and not ok:
            c.jump(True); time.sleep(.42); c.jump(False); time.sleep(.3); ok=not platformer(grab())
        c.run(False); return ok
    def platformer(im): # the white frame of the JUMP button
        k=im.width/2402; return all(min(im.getpixel((int(2096*k),int(y*k))))>200 for y in (880,940,1000))
    if platformer(grab()): print(tag,"reach 1:",reach(25))
    def talk():
        time.sleep(4)
        for i in range(14): b.tap(b.w/2,b.h/2); time.sleep(.35)
    talk()
    # AI (the harpoon) from where the round begins, and what the health bars show
    t0=time.time()
    while not infight(grab()) and time.time()-t0<25: b.tap(b.w/2,b.h/2); time.sleep(.4)
    time.sleep(.6); m0=round(green(grab(),120,832),2); press(0,1); time.sleep(.25); print(tag,"AI alone:",m0,">",round(green(grab(),120,832),2))
    n=0; fr=[]; bars=[]
    for i in range(3):
        im=grab(); me0,foe0=round(green(im,120,832),2),round(green(im,1660,2370),2)
        b.down(1,SX,SY); b.move(1,SX+rad,SY); time.sleep(.1); press(0,1); b.up(1); shots=[]; t1=time.time()
        while time.time()-t1<1.7: shots.append(grab())
        im=shots[-1]; bars.append((me0,round(green(shots[1],120,832),2),foe0,round(green(im,1660,2370),2))); fr+=shots; time.sleep(1.6)
    print(tag,"health me before > right after AI, foe before > after:",bars)
    k=fr[0].width/2402; w=640; step=max(1,len(fr)//18); fr=fr[::step][:18]; hh=int(w*fr[0].height/fr[0].width)
    o=Image.new("RGB",(3*w,6*hh)); [o.paste(f.resize((w,hh)),((i%3)*w,(i//3)*hh)) for i,f in enumerate(fr)]; o.save(OUT+f"/{tag}.png")
    t0=time.time(); im=grab()
    while time.time()-t0<22 and green(im,120,832)>0: im=grab(); time.sleep(.2)
    time.sleep(3); grab().save(OUT+f"/{tag}_score.png")
    print(tag,"problems:",[q for q in b.log if q[0] in("dialog","exception","error")][:3], round(time.time()-start),"s")
