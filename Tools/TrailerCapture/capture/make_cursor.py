from PIL import Image, ImageDraw, ImageFilter, ImageChops
S=4; Wd,Ht=512,640
def canvas(): return Image.new('L',(Wd*S,Ht*S),0)
def rr(box,r):
    m=canvas(); ImageDraw.Draw(m).rounded_rectangle([v*S for v in box],radius=r*S,fill=255); return m
def ell(cx,cy,w,h,rot):
    m=Image.new('L',(int(w*S*1.6),int(h*S*1.6)),0)
    d=ImageDraw.Draw(m); W2,H2=m.size; d.ellipse([W2/2-w*S/2,H2/2-h*S/2,W2/2+w*S/2,H2/2+h*S/2],fill=255)
    m=m.rotate(rot,resample=Image.BICUBIC,expand=True)
    c=canvas(); c.paste(m,(int(cx*S-m.size[0]/2),int(cy*S-m.size[1]/2)),m); return c
def circ(cx,cy,r):
    m=canvas(); ImageDraw.Draw(m).ellipse([(cx-r)*S,(cy-r)*S,(cx+r)*S,(cy+r)*S],fill=255); return m
def dil(m,px):
    b=m.filter(ImageFilter.BoxBlur(px*S))
    return b.point(lambda v: 0 if v<2 else min(255,(v-2)*40))
INK=(59,36,20,255); WHITE=(255,255,255,255); SHADE=(226,218,210,255)
parts=[
 ('thumb', ell(118,415,78,165,38), WHITE),
 ('palm', rr((104,268,402,560),92), WHITE),
 ('f3', rr((330,300,420,392),44), WHITE),
 ('f2', rr((262,276,360,368),46), WHITE),
 ('f1', rr((190,262,292,352),48), WHITE),
 ('index', rr((112,26,202,340),45), WHITE),
 ('cuff', rr((140,530,392,630),26), (214,64,52,255)),
]
img=Image.new('RGBA',(Wd*S,Ht*S),(0,0,0,0))
union=canvas()
for _,m,_ in parts: union=ImageChops.lighter(union,m)
outer=dil(union,11)
img.paste(INK,(0,0),outer)
for name,m,col in parts:
    o=dil(m,6); img.paste(INK,(0,0),o); img.paste(col,(0,0),m)
    if name in('palm','index','thumb'):
        # soft shade on the right edge for volume
        sh=ImageChops.subtract(m, m.transform(m.size,Image.AFFINE,(1,0,22*S,0,1,0)))
        sh=sh.filter(ImageFilter.GaussianBlur(10*S)); sh=ImageChops.multiply(sh,m)
        img.paste(SHADE,(0,0),sh)
    if name=='cuff':
        stripe=ImageChops.multiply(rr((140,556,392,572),0),m); img.paste((255,236,214,255),(0,0),stripe)
        stripe=ImageChops.multiply(rr((140,590,392,600),0),m); img.paste((255,236,214,255),(0,0),stripe)
# fingernail highlight on the index tip
hl=rr((136,48,176,92),18).filter(ImageFilter.GaussianBlur(2*S)); img.paste((255,255,255,255),(0,0),hl)
nail=ImageChops.multiply(rr((132,40,182,96),22), rr((112,26,202,340),45)); img.paste((240,228,236,255),(0,0),nail)
nl=dil(nail,3); edge=ImageChops.subtract(nl,nail); img.paste((150,110,90,255),(0,0),edge)
img=img.resize((Wd,Ht),Image.LANCZOS)
img.save('hand.png')
print('fingertip at', 157/Wd, 1-30/Ht)
# ripple ring
R=256; m=Image.new('L',(R*4,R*4),0); d=ImageDraw.Draw(m); d.ellipse([20,20,R*4-20,R*4-20],outline=255,width=44)
g=m.filter(ImageFilter.GaussianBlur(18)); ring=Image.new('RGBA',(R*4,R*4),(255,255,255,0)); a=ImageChops.lighter(m,ImageChops.multiply(g,Image.new('L',m.size,150))); ring.putalpha(a)
ring.resize((R,R),Image.LANCZOS).save('ring.png')
dm=Image.new('L',(256,256),0); ImageDraw.Draw(dm).ellipse([40,40,216,216],fill=255); dm=dm.filter(ImageFilter.GaussianBlur(14))
dot=Image.new('RGBA',(256,256),(255,255,255,0)); dot.putalpha(dm); dot.resize((64,64),Image.LANCZOS).save('dot.png')
# preview on a background
bg=Image.new('RGBA',(700,700),(120,180,90,255)); bg.alpha_composite(img.resize((256,320),Image.LANCZOS),(60,60)); bg.alpha_composite(ring.resize((200,200)),(400,100)); bg.alpha_composite(dot.resize((64,64)),(450,450)); bg.save('preview.png')
