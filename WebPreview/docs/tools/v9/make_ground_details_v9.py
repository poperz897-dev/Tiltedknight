# V9 ground-detail artwork. Run from the project root:  python3 docs/tools/v9/make_ground_details_v9.py
# 1) shrub_*.png : the 16 existing special_bush_* sprites re-painted so they read as paint on the ground
#    (black outline dissolved into the local leaf colour, softened + noisy alpha edge, muted olive palette). Originals are NOT touched.
# 2) grass_NN.png: 18 different tiny hand-painted grassblade marks (2-5 narrow blades each).
import numpy as np, glob, os, math, random
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi
OUT='assets/ground_v9'; os.makedirs(OUT,exist_ok=True)

def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)

def value_noise(h,w,cell,seed):
    r=np.random.RandomState(seed); g=r.rand(h//cell+3,w//cell+3)
    return ndi.zoom(g,cell,order=1)[:h,:w]

def paint_shrub(path):
    im=np.asarray(Image.open(path).convert('RGBA')).astype(np.float32)
    rgb,a=im[...,:3],im[...,3]/255.
    lum=rgb@np.array([.299,.587,.114])
    solid=(a>.6)
    # 1) dissolve the dark outline / dark leaf edges: normalised blur of the NON-dark colour fills the dark pixels
    dark=smooth(95,38,lum)*solid                       # 1 on black ink lines
    ok=(solid&(lum>70)).astype(np.float32)
    num=np.stack([ndi.gaussian_filter(rgb[...,c]*ok,5.0) for c in range(3)],-1)
    den=ndi.gaussian_filter(ok,5.0)[...,None]+1e-4
    fill=num/den*0.80                                   # a little darker than the leaf next to it, but never black
    rgb2=rgb*(1-dark[...,None]*.92)+fill*(dark[...,None]*.92)
    # 2) muted, slightly olive, lower contrast
    g=rgb2@np.array([.299,.587,.114]); rgb2=g[...,None]+(rgb2-g[...,None])*.80
    rgb2=rgb2*.94+np.array([104,124,72])*.06
    rgb2=(rgb2-rgb2.mean((0,1)))*.88+rgb2.mean((0,1))
    # 3) loose painterly alpha edge: blurred, noise-eroded, never a crisp cut-out
    H,W=a.shape; n=value_noise(H,W,9,hash(path)&0xffff)*.6+value_noise(H,W,3,7)*.4
    soft=ndi.gaussian_filter(a,1.5)
    a2=np.clip((soft-.12+(n-.5)*.22)*2.6,0,1)
    a2*=.97
    out=np.dstack([np.clip(rgb2,0,255),a2*255]).astype(np.uint8)
    return Image.fromarray(out,'RGBA')

shr=[]
for f in sorted(glob.glob('assets/props/special_bush_*.png')):
    nm=os.path.basename(f).replace('special_bush_','shrub_')
    paint_shrub(f).save(f'{OUT}/{nm}',optimize=True); shr.append(nm)

# (grassblades are no longer assets: they are painted procedurally into the floor in index.html -> dGrass)
print('shrubs',len(shr))
