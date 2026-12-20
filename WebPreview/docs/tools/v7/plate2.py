import numpy as np, cv2, scipy.sparse as sp, scipy.sparse.linalg as sla
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, binary_dilation, binary_erosion
exec(open('plate.py').read().split("known=(~m)")[0])      # A, m (object mask), EX, W,H
poly=[(270,360),(300,260),(380,200),(520,160),(700,150),(850,185),(960,240),(1005,320),(990,390),(900,450),(780,500),(640,530),(470,505),(340,440)]
pm=Image.new('L',(W,H),0); ImageDraw.Draw(pm).polygon(poly,fill=255); pm=np.asarray(pm)>0
R,G,B=[A[...,i].astype(float) for i in range(3)]; lum=.299*R+.587*G+.114*B
soilcol=(G<R+10)&(lum<125)
inS=binary_erosion(pm,iterations=10); outS=~binary_dilation(pm,iterations=10)
known=~m
kS=known&binary_dilation(pm,iterations=10)&soilcol&~(G>R+6)
kO=known&~(binary_dilation(pm,iterations=6)&soilcol)
kA=known
S=3  # work at 1/3
def small(a): return cv2.resize(a.astype(np.float32),(W//S,H//S),interpolation=cv2.INTER_AREA)
def harmonic(img,kn):
    h,w=H//S,W//S
    k=cv2.resize(kn.astype(np.uint8),(w,h),interpolation=cv2.INTER_NEAREST)>0
    # require mostly-known blocks as known
    kf=cv2.resize(kn.astype(np.float32),(w,h),interpolation=cv2.INTER_AREA)>0.9
    vals=np.stack([cv2.resize((img[...,c]*kn).astype(np.float32),(w,h),interpolation=cv2.INTER_AREA)/np.maximum(cv2.resize(kn.astype(np.float32),(w,h),interpolation=cv2.INTER_AREA),1e-6) for c in range(3)],-1)
    unk=~kf; n=h*w; ids=-np.ones((h,w),int); ids[unk]=np.arange(unk.sum())
    ys,xs=np.where(unk); N=len(ys)
    rows=[];cols=[];dat=[]; b=np.zeros((N,3))
    for dy,dx in((1,0),(-1,0),(0,1),(0,-1)):
        yy=np.clip(ys+dy,0,h-1); xx=np.clip(xs+dx,0,w-1)
        nb_unk=unk[yy,xx]
        rows+=list(range(N)); cols+=list(range(N)); dat+=[1.0]*N
        sel=np.where(nb_unk)[0]; rows+=list(sel); cols+=list(ids[yy[sel],xx[sel]]); dat+=[-0.25]*len(sel) if False else [-1.0]*len(sel)
        # Laplacian: sum(x_i - x_nb)=0 -> 4x_i - sum nb ; handle via degree
    Lm=sp.coo_matrix((dat,(rows,cols)),shape=(N,N)).tocsr()
    # diag currently 4 (4 loops each +1); off-diag -1 for unknown nbs ; known nbs go to rhs
    for dy,dx in((1,0),(-1,0),(0,1),(0,-1)):
        yy=np.clip(ys+dy,0,h-1); xx=np.clip(xs+dx,0,w-1); kn_=~unk[yy,xx]
        b[kn_]+=vals[yy[kn_],xx[kn_]]
    sol=np.stack([sla.spsolve(Lm.tocsc(),b[:,c]) for c in range(3)],-1)
    out=vals.copy(); out[unk]=sol
    return cv2.resize(out.astype(np.float32),(W,H),interpolation=cv2.INTER_CUBIC), kn
Af=A.astype(float)
fS,_=harmonic(Af,kS); fO,_=harmonic(Af,kO); fA,_=harmonic(Af,kA)
band=gaussian_filter(inS.astype(float),4); bandO=gaussian_filter(outS.astype(float),4)
wS=np.clip(band*1.0,0,1); wO=np.clip(bandO,0,1); wA=np.clip(1-wS-wO,0,1)
tot=wS+wO+wA; fill=(fS*wS[...,None]+fO*wO[...,None]+fA*wA[...,None])/tot[...,None]
fe=gaussian_filter(known.astype(float),2.5); fe=np.clip((fe-.0)**1.0,0,1)
fe=np.where(known,np.maximum(fe,.0),fe)
plate=Af*(known*1.0)[...,None]*fe[...,None]+fill*(1-(known*1.0*fe))[...,None]
plate=cv2.GaussianBlur(plate,(0,0),1.0)
np.save('plate.npy',plate); Image.fromarray(np.clip(plate,0,255).astype(np.uint8)).save('plate.png')
print('done')
