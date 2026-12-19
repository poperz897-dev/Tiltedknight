import numpy as np, json, base64
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy.ndimage import map_coordinates, gaussian_filter
A=np.asarray(Image.open('../ref.jpg').convert('RGB')).astype(float); H,W,_=A.shape
exec(open('extract.py').read().split("CS=16")[0].split("EX=")[1].join(["EX=",""]) if False else "")
EX=[(15,15,260,80),(1285,10,1335,55),(140,0,260,95),(1020,0,1140,90),(560,195,730,350),(600,360,710,450),(350,335,430,440),(865,320,945,415),
(315,175,375,235),(410,170,500,220),(810,170,890,225),(570,455,715,510),(625,500,710,575),(755,605,835,685),(1090,40,1344,150),(0,225,90,325),(1120,610,1344,768),
(0,620,130,768),(1265,215,1344,285),(35,640,120,735),(0,415,60,520),(80,490,210,620),(1020,515,1170,640),(370,685,505,768),(1215,585,1344,680),(1255,45,1344,110)]
poly=[(270,360),(300,260),(380,200),(520,160),(700,150),(850,185),(960,240),(1005,320),(990,390),(900,450),(780,500),(640,530),(470,505),(340,440)]
CS=8
exm=np.zeros((H,W),bool)
for x0,y0,x1,y1 in EX: exm[y0:y1,x0:x1]=True
pm=Image.new('L',(W,H),0); ImageDraw.Draw(pm).polygon(poly,fill=255); pm=np.asarray(pm)>0
pmd=ndi.binary_dilation(pm,iterations=10)
ny,nx=H//CS,W//CS
cellrgb=np.zeros((ny,nx,3)); known=np.zeros((ny,nx),bool); cls=np.zeros((ny,nx),int)  # 0 unknown 1 grass 2 soil 3 sand
for j in range(ny):
  for i in range(nx):
    y0,x0=j*CS,i*CS; blk=A[y0:y0+CS,x0:x0+CS].reshape(-1,3); m=np.median(blk,0); cellrgb[j,i]=m
    lum=blk@[.299,.587,.114]
    if exm[y0:y0+CS,x0:x0+CS].mean()>.02 or lum.std()>20: continue
    inside=pm[y0+CS//2,x0+CS//2]; r,g,b=m
    if g>r+6: c=1
    elif inside or (pmd[y0+CS//2,x0+CS//2] and r<g+12 and r+g<260): c=2   # dark non-green near clearing
    elif r>g+8: c=3
    else: c=1
    # dark brown outside the clearing (path shaded) treated as sand-shadow -> ignore as unknown
    if c==2 and not inside: continue
    cls[j,i]=c; known[j,i]=True
def nconv(vals,mask,sigs):
  """normalised convolution with fallback to larger sigma; vals (ny,nx,C) mask bool"""
  out=np.zeros_like(vals); filled=np.zeros(mask.shape,bool)
  for s in sigs:
    w=gaussian_filter(mask.astype(float),s,mode='nearest'); 
    v=np.stack([gaussian_filter(vals[...,c]*mask,s,mode='nearest') for c in range(vals.shape[2])],-1)
    ok=(w>0.02)&~filled; out[ok]=v[ok]/w[ok,None]; filled|=ok
  return out
sig=[2.5,6,14,40]
grass=nconv(cellrgb,cls==1,sig); soil=nconv(cellrgb,cls==2,sig); sand=nconv(cellrgb,cls==3,[3,8,20,60])
# masks (cell-res): soil prob and sand prob using known cells, polygon as prior for unknown
polyc=np.asarray(Image.fromarray((pm*255).astype(np.uint8)).resize((nx,ny),Image.BILINEAR)).astype(float)/255
soilm=np.where(known,(cls==2).astype(float),polyc)
soilm=np.where(known&(cls!=2)&(polyc>.5)&(cls==1)&(cellrgb[...,1]>cellrgb[...,0]+14),0,soilm)
sandm=nconv(((cls==3).astype(float))[...,None],known,[1.5,4,10])[...,0]
sandm=np.clip(sandm,0,1)
# project to world grid
g=np.array(json.load(open('../grid_screen.json'))).reshape(100,144,2)
sx,sy=g[...,0],g[...,1]
valid=((sx>=6)&(sx<=W-6)&(sy>=6)&(sy<=H-6)).astype(float)
cx,cy=sx/CS-.5,sy/CS-.5
def samp(a,order=1): return map_coordinates(a,[cy,cx],order=order,mode='nearest')
soilM=np.clip(samp(gaussian_filter(soilm,.7)),0,1); sandM=np.clip(samp(gaussian_filter(sandm,.5)),0,1)
validB=np.clip(gaussian_filter(valid,6.0)*1.6-.45,0,1)
G=np.stack([samp(grass[...,c]) for c in range(3)],-1); S=np.stack([samp(soil[...,c]) for c in range(3)],-1); N=np.stack([samp(sand[...,c]) for c in range(3)],-1)
# store: masks at 0.25 tile, colours decimated to 0.5 tile
u8=lambda a:np.clip(np.round(a),0,255).astype(np.uint8)
d={'w':144,'h':100,'x0':-18,'z0':-12,'cs':.25}
for k,a in dict(soil=soilM*255,sand=sandM*255,valid=validB*255).items(): d[k]=base64.b64encode(u8(a).tobytes()).decode()
for k,a in dict(gr=G,so=S,sa=N).items():
  # box-average 2x2 then store
  b=a.reshape(50,2,72,2,3).mean((1,3)); d[k]=base64.b64encode(u8(b).tobytes()).decode()
json.dump(d,open('refbake.json','w'))
print({k:len(v) for k,v in d.items() if isinstance(v,str)})
# preview image of baked world-space fields
pv=np.zeros((100,144,3)); pv[:]=G; pv=pv*(1-soilM[...,None])+S*soilM[...,None]; pv=pv*(1-sandM[...,None]*(1-soilM[...,None]))+N*(sandM[...,None]*(1-soilM[...,None]))
pv=pv*validB[...,None]+np.array([30,30,30])*(1-validB[...,None])
Image.fromarray(u8(pv)).resize((144*5,100*5),Image.NEAREST).transpose(Image.FLIP_TOP_BOTTOM).save('baked_preview.png')
