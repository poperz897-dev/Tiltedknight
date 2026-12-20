import numpy as np, json, base64, cv2
from PIL import Image, ImageDraw
from scipy.ndimage import map_coordinates, gaussian_filter, binary_dilation
plate=np.load('plate.npy'); H,W,_=plate.shape
d=json.load(open('grid2.json'))['o']; g=np.array(d).reshape(320,352,2); sx,sy=g[...,0],g[...,1]
ddx=np.maximum(np.maximum(-sx,sx-(W-1)),0); ddy=np.maximum(np.maximum(-sy,sy-(H-1)),0); dist=np.hypot(ddx,ddy)
t_=np.clip(1-dist/130,0,1); validB=t_*t_*(3-2*t_)            # 1 inside the reference frame, fades to 0 over ~130 px (about 2.5 tiles) outside it
inside=(dist<=0).astype(float)
# lower-right corner: the reference is dark forest shade there (bush + its cast shadow were masked out and filled from lighter meadow) -> pull the fill to the reference's own shade
gy,gx=np.mgrid[0:H,0:W]; fw=gaussian_filter(((gx>1110)&(gy>575)).astype(float),22)
gain=np.array([.94,.83,.89]); plate=plate*(1-fw[...,None]*(1-gain))
plate_blur=cv2.GaussianBlur(plate,(0,0),22)
def samp(a): return map_coordinates(a,[sy-.5,sx-.5],order=1,mode='nearest')
def sampc(a,ab):
    t=np.clip(dist/28,0,1); return samp(a)*(1-t)+samp(ab)*t
rgb=np.stack([sampc(plate[...,c],plate_blur[...,c]) for c in range(3)],-1)
# soil mask from the plate itself (consistent with the colours): brown, dark, inside the hand-drawn clearing outline (dilated)
poly=[(270,360),(300,260),(380,200),(520,160),(700,150),(850,185),(960,240),(1005,320),(990,390),(900,450),(780,500),(640,530),(470,505),(340,440)]
pm=Image.new('L',(W,H),0); ImageDraw.Draw(pm).polygon(poly,fill=255); pm=binary_dilation(np.asarray(pm)>0,iterations=14)
R,G,B=[plate[...,i] for i in range(3)]; lum=.299*R+.587*G+.114*B
soil=(pm&(G<R+9)&(lum<125)).astype(float); soil=gaussian_filter(soil,3.0); soil=np.clip((soil-.35)*2.4,0,1)
soilG=samp(soil)*inside
pmw=binary_dilation(np.asarray(pm),iterations=45)
path=((~pmw)&(R>G+14)&(lum>105)).astype(float); path=gaussian_filter(path,3.0); path=np.clip((path-.3)*2.5,0,1)
pathG=samp(path)*inside
u8=lambda a:np.clip(np.round(a),0,255).astype(np.uint8)
out=dict(w=352,h=320,x0=-22,z0=-14,cs=.125,
  rgb=base64.b64encode(u8(rgb).tobytes()).decode(),valid=base64.b64encode(u8(validB*255).tobytes()).decode(),soil=base64.b64encode(u8(soilG*255).tobytes()).decode(),path=base64.b64encode(u8(pathG*255).tobytes()).decode())
json.dump(out,open('plateb.json','w'))
print({k:len(v) for k,v in out.items() if isinstance(v,str)})
# grass percentile ramp (outside clearing, green dominant)
gm=(~pm)&(G>R+4)
px=plate[gm]; l=px@[.299,.587,.114]; order=np.argsort(l)
for q in (2,10,25,45,65,85,97): print(q,[int(v) for v in px[order[int(len(px)*q/100)]]])
Image.fromarray(u8(rgb)).resize((352*3,320*3),Image.NEAREST).transpose(Image.FLIP_TOP_BOTTOM).save('plateb_preview.png')
Image.fromarray(u8(soilG*255)).resize((352*2,320*2)).save('soilb_preview.png')
Image.fromarray(u8(path*255)).resize((672,384)).save('path_preview.png')
