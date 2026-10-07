import sys, glob
from PIL import Image
d=sys.argv[1]; fs=sorted(glob.glob(d+'/*.png')); w=int(sys.argv[2]) if len(sys.argv)>2 else 270
ims=[Image.open(f).convert('RGB') for f in fs]; ims=[i.resize((w,int(w*i.height/i.width))) for i in ims]
g=Image.new('RGB',(len(ims)*(w+4),ims[0].height),(0,0,0))
for k,i in enumerate(ims): g.paste(i,(k*(w+4),0))
g.save(d+'_sheet.jpg',quality=90)
