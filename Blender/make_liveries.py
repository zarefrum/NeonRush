# Четыре раскраски NEON RUSH. Лист 2048x2048: левый борт, правый борт, верх, нос и корма (см. livery_uv в convert_sketchfab.py).
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import random,math,os,sys
OUT=sys.argv[1]; S=2048
def font(sz):
    for f in ("ariblk.ttf","arialbd.ttf"):
        try: return ImageFont.truetype("C:/Windows/Fonts/"+f,sz)
        except OSError: pass
L=(0,0,2048,560); R=(0,560,2048,1120); T=(0,1120,2048,1770); F=(0,1770,1024,2048); B=(1024,1770,2048,2048)
def text(im,t,c,h,fill,w=None,ital=.22,stroke=0,sf=None,rot=0):
    """Надпись высотой h с центром c; w — растянуть до ширины."""
    f=font(200); b=f.getbbox(t,stroke_width=stroke*200//max(h,1)); tw,th=b[2]-b[0],b[3]-b[1]
    i=Image.new("RGBA",(tw+120,th+8),(0,0,0,0)); ImageDraw.Draw(i).text((60-b[0],4-b[1]),t,font=f,fill=fill,stroke_width=stroke*200//max(h,1),stroke_fill=sf)
    if ital: i=i.transform(i.size,Image.AFFINE,(1,ital,-ital*i.size[1]/2,0,1,0),Image.BICUBIC)
    k=h/th; i=i.resize((int((w*i.size[0]/tw) if w else i.size[0]*k),int(i.size[1]*k)),Image.LANCZOS)
    if rot: i=i.rotate(rot,expand=True,resample=Image.BICUBIC)
    im.paste(i,(int(c[0]-i.size[0]/2),int(c[1]-i.size[1]/2)),i)
def roundel(im,c,r,num,bg,fg,ry=None):
    ry=ry or r; d=ImageDraw.Draw(im); d.ellipse((c[0]-r,c[1]-ry,c[0]+r,c[1]+ry),fill=bg,outline=fg,width=8); text(im,num,c,int(ry*.95),fg,ital=.12)
def sides(paint):
    """Рисуем левый борт, правый — его отражение без надписей."""
    i=Image.new("RGB",(2048,560)); paint(i); return i
def build(name,side,top,nose,tail,marks):
    im=Image.new("RGB",(S,S)); a=side(); im.paste(a,(0,0)); im.paste(a.transpose(Image.FLIP_LEFT_RIGHT),(0,560)); im.paste(top(),(0,1120)); im.paste(nose(),(0,1770)); im.paste(tail(),(1024,1770)); marks(im)
    im.save(f"{OUT}/{name}.png"); print(name)
def grad(w,h,stops,ang=0):
    i=Image.new("RGB",(w,1)); 
    for x in range(w):
        t=x/(w-1)
        for (a,ca),(b,cb) in zip(stops,stops[1:]):
            if a<=t<=b:
                k=(t-a)/(b-a); i.putpixel((x,0),tuple(int(ca[j]+(cb[j]-ca[j])*k) for j in range(3))); break
    return i.resize((w,h))
def wavy(w,h,seed,base,cols,amp=60,n=7,lo=.3,hi=1.05):
    i=base.copy(); d=ImageDraw.Draw(i); rnd=random.Random(seed)
    for k in range(n):
        y0=h*(lo+(hi-lo)*k/n); ph=rnd.random()*6; f=rnd.uniform(1.2,2.2); t=rnd.uniform(10,34)
        p=[(x,y0+math.sin(x/w*math.pi*f+ph)*amp+(x/w-.5)*-120) for x in range(0,w+16,16)]
        d.polygon(p+[(x,y+t) for x,y in reversed(p)],fill=cols[k%len(cols)])
    return i
# 1. Neon Wave
PU,PK,CY,DK=(130,30,230),(255,40,150),(30,220,255),(16,10,34)
g=lambda w,h:grad(w,h,[(0,(70,14,150)),(.5,(28,12,66)),(1,DK)])
def m1(im):
    for r in (L,R):
        left=r is L; cx=lambda u:2048*(u if left else 1-u); text(im,"86",(cx(.47),r[1]+330),190,"white",stroke=6,sf=PK); text(im,"NEON RUSH",(cx(.71),r[1]+395),66,CY)
    text(im,"86",(1130,1445),170,"white",stroke=6,sf=PK); text(im,"NEON RUSH",(300,1445),74,"white",w=430,rot=-90); text(im,"NEON RUSH",(512,1830),40,"white",w=420); text(im,"NEON RUSH",(1536,1880),40,"white",w=420)
build("neon_wave",lambda:wavy(2048,560,3,g(2048,560),[PK,CY,PU]),lambda:wavy(2048,650,5,g(2048,650),[PU,PK,CY],90,8,.0,1.1),lambda:g(1024,278).copy(),lambda:Image.new("RGB",(1024,278),DK),m1)
# 2. Сакура
W2,P1,P2,P3=(246,240,244),(255,170,200),(240,90,140),(120,20,60)
def petals(i,seed,n,s=(14,46),xb=None):
    rnd=random.Random(seed); k=2; o=Image.new("RGBA",(i.size[0],i.size[1]),(0,0,0,0))
    for _ in range(n):
        z=rnd.randint(*s); q=Image.new("RGBA",(z*4,z*4),(0,0,0,0)); d=ImageDraw.Draw(q); c=rnd.choice([P1,P2,(255,205,222)])
        if z>30:
            for a in range(5):
                x,y=2*z+math.cos(a*1.2566)*z*.8,2*z+math.sin(a*1.2566)*z*.8; d.ellipse((x-z*.62,y-z*.62,x+z*.62,y+z*.62),fill=c)
            d.ellipse((2*z-z*.3,2*z-z*.3,2*z+z*.3,2*z+z*.3),fill=(255,225,120))
        else: d.ellipse((z,z*1.5,z*3,z*2.5),fill=c)
        q=q.rotate(rnd.random()*360); x=int(i.size[0]*(1-rnd.random()**1.7)) if xb else rnd.randint(0,i.size[0]); o.alpha_composite(q,(max(0,min(i.size[0]-z*4,x-2*z)),max(0,min(i.size[1]-z*4,rnd.randint(-z,i.size[1])-z))))
    i=i.convert("RGBA"); i.alpha_composite(o); return i.convert("RGB")
def s2():
    i=Image.new("RGB",(2048,560),W2); d=ImageDraw.Draw(i); d.polygon([(700,560),(1250,330),(2048,180),(2048,560)],fill=P2); d.polygon([(560,560),(1180,300),(2048,130),(2048,180),(1250,330),(700,560)],fill=P3); return petals(i,2,95,xb=1)
def m2(im):
    for r in (L,R):
        left=r is L; cx=lambda u:2048*(u if left else 1-u); roundel(im,(cx(.47),r[1]+320),118,"07",(255,255,255),P3); text(im,"NEON RUSH",(cx(.72),r[1]+420),62,"white",stroke=3,sf=P3)
    roundel(im,(1130,1445),140,"07",(255,255,255),P3,110); text(im,"NEON RUSH",(300,1445),74,P3,w=430,rot=-90); text(im,"NEON RUSH",(512,1830),40,P3,w=420); text(im,"NEON RUSH",(1536,1880),40,"white",w=420)
build("sakura",s2,lambda:petals(Image.new("RGB",(2048,650),W2),9,110,xb=1),lambda:petals(Image.new("RGB",(1024,278),W2),4,14),lambda:Image.new("RGB",(1024,278),P2),m2)
# 3. Ночной тигр
OR,BK=(255,112,10),(14,13,16)
def tiger(w,h,seed,n,both=True):
    i=grad(w,h,[(0,(255,140,20)),(.6,OR),(1,(190,50,6))]); d=ImageDraw.Draw(i); rnd=random.Random(seed)
    for k in range(n):
        x=w*(k+.5)/n+rnd.uniform(-20,20); t=rnd.uniform(26,62); ln=h*rnd.uniform(.45,.85); dx=rnd.uniform(-130,-40)
        top=k%2==0
        y=lambda v:v if top else h-v
        d.polygon([(x-t,y(-5)),(x+t,y(-5)),(x+dx*.45+t*.45,y(ln*.5)),(x+dx,y(ln)),(x+dx*.5-t*.35,y(ln*.45))],fill=BK)
    return i
def m3(im):
    for r in (L,R):
        left=r is L; cx=lambda u:2048*(u if left else 1-u); text(im,"13",(cx(.47),r[1]+330),200,"white",stroke=12,sf=BK); text(im,"NEON RUSH",(cx(.72),r[1]+400),64,"white",stroke=8,sf=BK)
    text(im,"13",(1130,1445),175,"white",stroke=12,sf=BK); text(im,"NEON RUSH",(300,1445),74,"white",w=430,rot=-90,stroke=8,sf=BK); text(im,"NEON RUSH",(512,1830),40,"white",w=420,stroke=4,sf=BK); text(im,"NEON RUSH",(1536,1880),40,"white",w=420)
build("tiger",lambda:tiger(2048,560,1,17),lambda:tiger(2048,650,6,15),lambda:Image.new("RGB",(1024,278),OR),lambda:Image.new("RGB",(1024,278),BK),m3)
# 4. Голубая линия
SB,O2,NV=(120,190,232),(255,96,20),(12,28,74)
def s4():
    i=Image.new("RGB",(2048,560),SB); d=ImageDraw.Draw(i); p=[(0,300),(700,300),(1250,330),(2048,250)]
    for o,c in ((-16,NV),(0,O2),(92,NV)):
        h={-16:124,0:92,92:16}[o]; d.polygon([(x,y+o) for x,y in p]+[(x,y+o+(h if o!=-16 else 16)) for x,y in reversed(p)],fill=c)
    return i
def t4():
    i=Image.new("RGB",(2048,650),SB); d=ImageDraw.Draw(i); d.rectangle((0,225,2048,425),fill=NV); d.rectangle((0,243,2048,407),fill=O2); return i
def e4():
    i=Image.new("RGB",(1024,278),SB); d=ImageDraw.Draw(i); d.rectangle((354,0,670,278),fill=NV); d.rectangle((383,0,641,278),fill=O2); return i
def m4(im):
    for r in (L,R):
        left=r is L; cx=lambda u:2048*(u if left else 1-u); roundel(im,(cx(.47),r[1]+330),122,"21",(255,255,255),NV); text(im,"NEON RUSH",(cx(.72),r[1]+450),62,NV)
    roundel(im,(1130,1445),140,"21",(255,255,255),NV,110); text(im,"NEON RUSH",(300,1445),74,"white",w=430,rot=-90); text(im,"NEON RUSH",(512,1830),40,"white",w=420); text(im,"NEON RUSH",(1536,1880),40,"white",w=420)
build("sky_line",s4,t4,e4,e4,m4)
