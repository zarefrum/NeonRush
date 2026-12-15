# Картинки стенок трёх контейнеров: уличный (ржавчина и граффити), Токио (неон), Легенда GT (карбон и золото)
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
import random,math,sys
OUT=sys.argv[1]; W,H=1024,512
def F(n,s): return ImageFont.truetype("C:/Windows/Fonts/"+n,s)
def ribs(im,n=26,k=.28):
    g=Image.new("L",(W,H)); d=ImageDraw.Draw(g)
    for x in range(W):
        t=(x*n/W)%1; v=1 if t<.35 else .55 if t<.5 else .8 if t<.85 else .45; d.line((x,0,x,H),fill=int(255*(1-k+k*v)))
    return Image.composite(im,Image.new("RGB",(W,H)),g)
def noise(seed,s,blur):
    r=random.Random(seed); i=Image.new("L",(W//s,H//s)); i.putdata([r.randint(0,255) for _ in range((W//s)*(H//s))]); return i.resize((W,H),Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))
def tag(im,t,f,c,fill,out,rot,sw=10):
    i=Image.new("RGBA",(W*2,H*2)); d=ImageDraw.Draw(i); d.text((W,H),t,font=f,fill=fill,anchor="mm",stroke_width=sw,stroke_fill=out); i=i.rotate(rot,resample=Image.BICUBIC); im.paste(i,(int(c[0]-W),int(c[1]-H)),i)
# 1. уличный
im=Image.new("RGB",(W,H),(52,86,96)); rust=noise(3,16,5).point(lambda v:max(0,min(255,(v-120)*5))); im=Image.composite(Image.new("RGB",(W,H),(122,58,24)),im,rust)
im=Image.composite(Image.new("RGB",(W,H),(64,28,14)),im,noise(8,9,3).point(lambda v:max(0,min(255,(v-168)*7)))); d=ImageDraw.Draw(im); r=random.Random(5)
for _ in range(40): x=r.randint(0,W); y=r.randint(0,60); d.line((x,y,x+r.randint(-3,3),y+r.randint(60,330)),fill=(96,44,18),width=r.randint(1,4))
tag(im,"RUSH",F("ariblk.ttf",250),(520,290),(255,70,150),(250,240,230),7,16); tag(im,"NEON",F("ariblk.ttf",120),(270,110),(70,230,240),(20,20,30),-6,10); tag(im,"86",F("impact.ttf",150),(900,120),(255,200,40),(30,20,20),12,8)
d=ImageDraw.Draw(im)
for _ in range(14): x=r.randint(120,940); d.line((x,r.randint(330,380),x,r.randint(390,500)),fill=r.choice([(255,70,150),(250,240,230)]),width=5)
ribs(im).save(OUT+"/street.png")
# 2. Токио: светится всё, что ярче фона
im=ribs(Image.new("RGB",(W,H),(17,13,30)),26,.45); gl=Image.new("RGB",(W,H)); d=ImageDraw.Draw(gl); jp=lambda s:F("msgothic.ttc",s)
PK,CY,PU,YE=(255,40,150),(40,225,255),(160,70,255),(255,205,70)
d.text((272,250),"東京",font=jp(232),fill=PK,anchor="mm",stroke_width=6,stroke_fill=PK); d.text((765,175),"夜の速さ",font=jp(106),fill=CY,anchor="mm",stroke_width=3,stroke_fill=CY); d.text((765,330),"TOKYO NIGHT",font=F("arialbi.ttf",62),fill=YE,anchor="mm")
d.rounded_rectangle((28,28,W-28,H-28),26,outline=PU,width=9); d.line((540,415,950,415),fill=PK,width=7); d.line((540,440,860,440),fill=CY,width=7)
im=ImageChops.screen(ImageChops.screen(im,gl.filter(ImageFilter.GaussianBlur(22))),gl); im.save(OUT+"/tokyo.png")
# 3. Легенда GT
im=Image.new("RGB",(W,H)); px=im.load()
for y in range(H):
    for x in range(W):
        a,b=x//8,y//8; s=(a+b)%4<2; v=(30 if s else 15)+((x%8) if s else (y%8)); px[x,y]=(v,v,v+2)
d=ImageDraw.Draw(im); G1,G2=(235,185,80),(150,104,30)
d.polygon([(0,400),(W,300),(W,338),(0,438)],fill=G1); d.polygon([(0,450),(W,350),(W,362),(0,462)],fill=G2)
d.text((W//2,180),"LEGEND GT",font=F("ariblk.ttf",128),fill=G1,anchor="mm",stroke_width=3,stroke_fill=G2); d.rectangle((16,16,W-16,H-16),outline=G1,width=8); d.text((W-60,H-52),"NEON RUSH",font=F("arialbi.ttf",44),fill=G1,anchor="rm")
im.save(OUT+"/gt.png")
