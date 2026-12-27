# Wins the first fight with fireballs, runs to the second enemy and watches that opponent: python twofights.py <url> <tag>
from play import *
import touchplay, math, sys, io
REM=.33
from PIL import Image
url,tag=sys.argv[1:3]; name="pixel-land"; OUT=os.path.join(HERE,"shots","twofights")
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
    def pt(d):
        dx=(d-1)%3-1; dy=(d-1)//3-1; q=math.hypot(dx,dy) or 1; return SX+dx/q*rad,SY-dy/q*rad
    last=None; won=False; k0=time.time(); hist=[]
    while time.time()-start<LIMIT:
        # low block, out of it a fireball, low block
        if 1 not in b.fingers: b.down(1,SX,SY)
        for d in (2,1,4): b.move(1,*pt(d)); time.sleep(.035)
        press(2); b.move(1,*pt(1)); time.sleep(.45)
        im=grab()
        if platformer(im): won=True; break
        if infight(im):
            last=(round(green(im,120,832),2),round(green(im,1660,2370),2))
            if time.time()-k0>20: k0=time.time(); hist.append(last)
        else:
            if 1 in b.fingers: b.up(1)
            if im.getpixel((im.width//2,int(im.height*.3)))[0]<40: b.tap(b.w/2, b.h*REM, i=9)
            time.sleep(.5)
    if 1 in b.fingers: b.up(1)
    print(tag,"won the first fight:",won,"after",round(time.time()-start),"s; health me/foe every 20 s:",hist,last)
    if not won: grab().save(OUT+f"/{tag}_stuck.png"); sys.exit()
    time.sleep(1.5)
    grab().save(OUT+f"/{tag}_part3.png"); print(tag,"reach 2:",reach(25)); talk(); im=grab()
    if infight(im):
        fr=[]; t0=time.time()
        while time.time()-t0<22:
            b.down(1,SX,SY); b.move(1,SX+rad,SY); time.sleep(.2); b.up(1); b.down(4,*at(1,0)); time.sleep(.13); fr.append(grab()); b.up(4); time.sleep(.1); fr.append(grab())
        k=fr[0].width/2402; w=600; fr=fr[::max(1,len(fr)//24)][:24]; box=(0,int(300*k),fr[0].width,int(700*k)); hh=int(w*(box[3]-box[1])/box[2])
        o=Image.new("RGB",(3*w,8*hh)); [o.paste(f.crop(box).resize((w,hh)),((i%3)*w,(i//3)*hh)) for i,f in enumerate(fr)]; o.save(OUT+f"/{tag}_second.png")
        print(tag,"second fight watched, health me/foe",round(green(grab(),120,832),2),round(green(grab(),1660,2370),2))
    else: print(tag,"did not reach the second fight")
    print(tag,"problems:",[q for q in b.log if q[0] in("dialog","exception","error")][:3])
