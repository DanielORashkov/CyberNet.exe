from PIL import Image, ImageDraw
import math, random
K=(16,12,24,255); W=(236,242,250,255); S=(160,176,200,255); D=(92,104,134,255)
R1=(92,10,28,255); R2=(150,18,36,255); R3=(206,34,44,255); R4=(255,92,72,255); R5=(255,168,140,255)
# ---------------------------------------------------------------- vines: 8 pictures of growth, back row and front row
FW,FH,N=52,48,8
def stem(base,lean,amp,waves,length,phase,thick):
    pts=[]
    n=int(length*2)
    for i in range(n+1):
        t=i/n; y=t*length; x=base+lean*t+amp*math.sin(phase+waves*2*math.pi*t)*(0.35+0.65*t)
        pts.append((x,y,max(1.0,thick*(1-t*0.75))))
    return pts
back=[stem(12,-5,3,.8,34,0.3,3.2),stem(40,6,3,.9,36,2.6,3.2),stem(20,-2,4,.7,43,1.2,3),stem(33,3,4,.75,41,4.2,3)]
def wrap(y,rise,side,wide=11):  # a vine that comes up beside him and winds across his body
    pts=[]; n=70
    for i in range(n+1):
        t=i/n
        if t<.35: u=t/.35; x=26-side*(wide+3-2*u*u); yy=u*y
        else: u=(t-.35)/.65; x=26-side*math.cos(u*math.pi)*wide; yy=y+rise*u+math.sin(u*math.pi)*-2.2
        pts.append((x,yy,2.6-1.3*t))
    return pts
front=[wrap(3,9,1),wrap(10,8,-1,10),stem(9,-6,2,.6,17,0,2.6),stem(43,7,2,.6,19,3,2.6)]
def draw(stems,g,seed):
    im=Image.new('RGBA',(FW,FH),(0,0,0,0)); px=im.load(); body={}
    for s,pts in enumerate(stems):
        late=.12*s/len(stems); gg=max(0,min(1,(g-late)/(1-late))); m=int(len(pts)*gg)
        for i,(x,y,w) in enumerate(pts[:m]):
            r=w/2*(1 if gg>.98 else min(1,(m-i)/9+.3))
            for dx in range(-3,4):
                for dy in range(-3,4):
                    if dx*dx+dy*dy<=r*r+.3:
                        X,Y=round(x)+dx,round(y)+dy
                        body[(X,Y)]=R4 if dx<0 and dy>=0 and r>1.0 and i%5<3 else R3 if dx<=0 else R2
            if i%13==8 and m-i>5:  # thorns
                side=1 if (i//13+s)%2 else -1
                for k in range(1,4 if w>2 else 3): body[(round(x)+side*(round(r)+k),round(y)+(1 if k>1 else 0))]=R5 if k==(3 if w>2 else 2) else R3
        if m>14 and gg>.5:  # a pointed tip
            x,y,_=pts[m-1]; body[(round(x),round(y)+1)]=R5; body[(round(x),round(y)+2)]=R5
    for (x,y) in body:
        for dx,dy in((1,0),(-1,0),(0,1),(0,-1)):
            X,Y=x+dx,FH-1-(y+dy)
            if 0<=X<FW and 0<=Y<FH and (x+dx,y+dy) not in body and y+dy>=0: px[X,Y]=K
    for (x,y),c in body.items():
        if 0<=x<FW and 0<=y<FH: px[x,FH-1-y]=c
    return im
def mound(im,g,front_):  # the floor breaks open
    d=ImageDraw.Draw(im); w=int(6+17*g)
    for i in range(-w,w+1):
        h=(1.8+1.6*math.sin(i*1.7)+1.3*math.sin(i*.6+1))*(1-abs(i)/(w+1))*g*1.6
        if front_:
            for y in range(int(h)+1): im.putpixel((26+i,FH-1-y),(R1 if y<h-1 else R2) if abs(i)<w else K)
strip=Image.new('RGBA',(FW*N,FH*2),(0,0,0,0))
for n in range(N):
    g=((n+1)/N)**.8
    b=draw(back,g,1); f=draw(front,max(0,(g-.12)/.88),2); mound(f,min(1,g*1.5),True)
    strip.paste(b,(n*FW,0)); strip.paste(f,(n*FW,FH))
strip.save('VineTrap.png')
# ---------------------------------------------------------------- the truck, 58 x 40, looking right
TW,TH=58,40
t=Image.new('RGBA',(TW,TH),(0,0,0,0)); d=ImageDraw.Draw(t)
def box(x0,y0,x1,y1,c): d.rectangle((x0,y0,x1,y1),fill=c)
box(0,3,37,31,K); box(1,4,36,30,R3); box(1,4,36,6,R4); box(1,26,36,30,R2)          # the load
for x in (8,15,22,29): box(x,7,x,25,R2); box(x+1,7,x+1,25,R4)                      # ribs
box(36,28,39,33,K)
box(38,9,56,33,K); box(39,10,51,32,R3); box(52,19,55,32,R3); box(39,10,51,11,R4); d.line((51,10,56,18),fill=K); box(52,18,55,19,R4)  # the cab
box(43,13,50,19,K); box(44,14,49,18,(70,96,140,255)); d.line((45,18,49,14),fill=W); d.line((44,17,47,14),fill=S)   # window
box(39,13,41,30,R2); box(45,23,47,23,K)                                             # door, handle
box(53,23,56,26,K); box(54,24,56,25,(255,236,170,255))                              # lamp
for y in (28,30): box(52,y,56,y,D)                                                  # grille
box(54,31,57,34,K); box(54,32,56,33,S)                                              # bumper
box(40,5,44,9,K); box(41,6,43,9,(255,200,90,255))                                   # beacon
box(1,31,53,34,K); box(2,32,52,32,D)                                                # frame
for cx in (9,18,46):                                                                # wheels
    d.ellipse((cx-5,29,cx+5,39),fill=K); d.ellipse((cx-3,31,cx+3,37),fill=D); d.ellipse((cx-1,33,cx+1,35),fill=W)
rnd=random.Random(4)                                                                # the red coat runs down over everything
for x in list(range(1,37,1)):
    if rnd.random()<.42:
        h=rnd.randint(2,9)
        for y in range(4,6+h): t.putpixel((x,y),R4 if y<5+h-2 else R5 if rnd.random()<.25 else R4)
for x,h in ((3,8),(12,6),(20,9),(27,7),(34,5),(41,4),(48,3)):
    y0=30 if x<37 else 32
    for y in range(y0,min(TH,y0+h)): 
        if t.getpixel((x,y))!=(0,0,0,0) or y<y0+h-1: t.putpixel((x,y),R3 if y<y0+h-2 else R4)
for y in range(5,19):                                                                # the slanted windscreen: nothing in front of it
    edge=51+max(0,(y-9))*6//9
    for x in range(edge+1,TW):
        if y<18: t.putpixel((x,y),(0,0,0,0))
    if 9<=y<18: t.putpixel((min(edge+1,TW-1),y),K); t.putpixel((edge,y),R4)
t.save('Truck.png')
# ---------------------------------------------------------------- a look at them
biker=Image.open('E:/CyberNet.exe/Assets/Snimki/3 Cyborg/Cyborg_hurt.png').convert('RGBA').crop((0,0,48,48)); bb=biker.getbbox(); man=biker.crop(bb); man=man.resize((man.width,round(man.height*.88)),0)
k=5; o=Image.new('RGBA',(FW*4*k,(FH*2+TH+8)*k),(44,40,78,255))
for n in range(N):
    c=Image.new('RGBA',(FW,FH),(0,0,0,0)); c.alpha_composite(strip.crop((n*FW,0,n*FW+FW,FH)))
    c.alpha_composite(man,(26-man.width//2,FH-man.height)); c.alpha_composite(strip.crop((n*FW,FH,n*FW+FW,2*FH)))
    c=c.resize((FW*k,FH*k),0); o.alpha_composite(c,((n%4)*FW*k,(n//4)*FH*k))
c=t.resize((TW*k,TH*k),0); o.alpha_composite(c,(20,(FH*2+6)*k)); o.alpha_composite(man.resize((man.width*k,man.height*k),0),(TW*k+60,(FH*2+6+TH-man.height)*k)); o.save('look.png'); print(man.size,o.size)
