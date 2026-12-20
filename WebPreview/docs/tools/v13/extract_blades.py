#!/usr/bin/env python3
"""v13: CUT the grass blades out of the supplied art (nothing is drawn).

Sources
  references/gemini_grass_patch_sheet.webp   12 grass patches. The marks painted INSIDE the patches (light yellow-green flicks and dark outlined sprigs)
  references/gemini_berry_bush_sheet.jpg     the single blade clumps that sit next to the berry bushes

Method
  marks : local green = per-channel 15px median of the patch (outside-patch filled by nearest pixel, so the rim never leaks in).
          residual = luminance - local green. light flicks = residual > +13, dark sprigs = thin residual < -8 (patch rim eroded away).
          Each mark keeps a soft alpha (from the residual) and, per pixel, the RATIO colour/local-green.  A ratio (not an absolute colour) is what lets
          the game re-colour a mark for any green: ground * ratio is darker on dark ground and lighter on light ground, with the artist's own tint.
  clumps: yellow-green hue mask on the off-white sheet (beige shadow smudge and bush foliage excluded), soft alpha from (G-R). Colour kept as the ratio
          to the clump's own mean, so the game can tone it to the ground it lands on.
Stored as PNG: RGB = ratio / qref (<=1, multiply-able), A = alpha. qref (per channel) is in the manifest (blades.js) so  tone = ground * qref.
"""
import numpy as np, cv2, base64, io, json, os, sys
from PIL import Image
from scipy import ndimage as ndi
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..','..'))
PATCH=os.path.join(ROOT,'references','gemini_grass_patch_sheet.webp')
BERRY=os.path.join(ROOT,'references','gemini_berry_bush_sheet.jpg')
OUT=os.path.join(ROOT,'assets','ground_blades')
LIGHT_IDS=[1,3,14,15,16,21,22,32,38,39,40,19]      # indices into the stage-1 candidate list (checked by eye on the contact sheet)
DARK_IDS=[2,4,5,12,14,16,19,24,33,34,39]      # indices into the stage-2 (dark sprig) candidate list
CLUMP_IDS=[13,26,27,29,30,28]                      # component ids on the berry sheet (hue mask)
Y=np.array([.299,.587,.114],np.float32)
def png(arr):
    b=io.BytesIO();Image.fromarray(arr,'RGBA').save(b,'PNG',optimize=True);return b.getvalue()
def crop_tight(q,al,thr=.04,pad=1):
    ys,xs=np.where(al>thr)
    y0,y1,x0,x1=max(0,ys.min()-pad),ys.max()+1+pad,max(0,xs.min()-pad),xs.max()+1+pad
    return q[y0:y1,x0:x1],al[y0:y1,x0:x1]
def pack(q,al,qref):
    Q=np.clip(q/qref,0,1)
    return png(np.dstack([Q*255,al*255]).round().astype(np.uint8))

# ---------------- marks from the patch sheet ----------------
rgb=np.array(Image.open(PATCH).convert('RGB')).astype(np.float32)
patch=((rgb[:,:,1]>rgb[:,:,0]+8)&(rgb[:,:,1]>60)).astype(np.uint8)
patch=cv2.morphologyEx(patch,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8))
lab,n=ndi.label(patch);sz=ndi.sum(patch,lab,range(1,n+1))
M=np.isin(lab,[i+1 for i,s in enumerate(sz) if s>6000])
idx=ndi.distance_transform_edt(~M,return_distances=False,return_indices=True)
filled=rgb[idx[0],idx[1]]
base=np.stack([cv2.medianBlur(np.clip(filled[:,:,c],0,255).astype(np.uint8),15) for c in range(3)],2).astype(np.float32)
L=rgb@Y;bL=cv2.medianBlur(np.clip(filled@Y,0,255).astype(np.uint8),15).astype(np.float32);res=L-bL   # residual against a luminance median
def components(cand,grp_it,amin,amax,hmin,hmax,wmax,wmin):
    grp=ndi.binary_dilation(cand,structure=np.ones((3,3)),iterations=grp_it)
    lb,nn=ndi.label(grp);out=[]
    for i,sl in enumerate(ndi.find_objects(lb),1):
        h=sl[0].stop-sl[0].start;w=sl[1].stop-sl[1].start;a=int(((lb[sl]==i)&cand[sl]).sum())
        if a<amin or a>amax or h<hmin or w<wmin or h>hmax or w>wmax:continue
        out.append((i,sl,a))
    return lb,out
inner7=ndi.binary_erosion(M,iterations=7)
lab1,c1=components((np.abs(res)>13)&inner7,2,30,10**9,7,70,70,6)
inner12=ndi.binary_erosion(M,iterations=12)
cd=ndi.binary_opening((res<-8)&inner12,structure=np.ones((2,2)))
lab2,c2=components(cd,3,35,700,12,60,70,12)
print('light candidates',len(c1),'dark candidates',len(c2))
marks=[]
def add_mark(lb,comp,dark):
    i,sl,a=comp;pad=3
    y0=max(0,sl[0].start-pad);y1=sl[0].stop+pad;x0=max(0,sl[1].start-pad);x1=sl[1].stop+pad
    reg=ndi.binary_dilation(lb[y0:y1,x0:x1]==i,iterations=1);r=res[y0:y1,x0:x1]
    if dark:
        core=(r<-7)&reg;cl,k=ndi.label(ndi.binary_dilation(core,iterations=2))
        if k==0:return
        keep=np.argmax(ndi.sum(core,cl,range(1,k+1)))+1
        core&=(cl==keep);reg=ndi.binary_dilation(core,iterations=1)
        al=np.clip((-r-4)/12,0,1)*reg
    else:
        al=np.clip((np.abs(r)-5)/14,0,1)*reg
    q=np.clip(rgb[y0:y1,x0:x1]/np.maximum(base[y0:y1,x0:x1],1),.25,2.0)
    w=al>.15
    if w.sum()<8:return
    qref=np.maximum(np.percentile(q[al>.5],85,axis=0) if (al>.5).sum()>5 else q[w].max(0),1.0)   # robust peak ratio (outlier pixels must not set the tint)
    qc,ac=crop_tight(q,al)
    h,wd=ac.shape
    marks.append(dict(t='m',p='d' if dark else 'l',w=int(wd),h=int(h),ax=wd/2,ay=float(h-1),L=round(float(bL[y0:y1,x0:x1][w].mean()),1),
                      g=[round(float(v),3) for v in qref],src='data:image/png;base64,'+base64.b64encode(pack(qc,ac,qref)).decode()))
for k in LIGHT_IDS:add_mark(lab1,c1[k],False)
for k in DARK_IDS:add_mark(lab2,c2[k],True)

# ---------------- clumps from the berry sheet ----------------
br=np.array(Image.open(BERRY).convert('RGB')).astype(np.float32)
hsv=cv2.cvtColor(br.astype(np.uint8),cv2.COLOR_RGB2HSV).astype(np.float32);h_,s_,v_=hsv[...,0]*2,hsv[...,1]/255,hsv[...,2]/255
blade=(h_>50)&(h_<100)&(s_>.28)&(v_>.5)
bl,nb=ndi.label(ndi.binary_dilation(blade,iterations=1));bobj=ndi.find_objects(bl)
clumps=[]
for i,sl in enumerate(bobj,1):
    if i not in CLUMP_IDS:continue
    pad=5;y0=sl[0].start-pad;y1=sl[0].stop+pad;x0=sl[1].start-pad;x1=sl[1].stop+pad
    reg=ndi.binary_dilation(bl[y0:y1,x0:x1]==i,iterations=3);c=br[y0:y1,x0:x1]
    al=np.clip(np.clip((c[...,1]-c[...,0]+2)/26,0,1)*1.15,0,1)*reg
    w=al>.5;mean=c[w].mean(0);q=c/np.maximum(mean,1);q=np.where(q>1,1+(q-1)*.7,q)   # soften highlights
    qref=np.percentile(q[al>.3],97,axis=0);qref=np.maximum(qref,1.0)
    qc,ac=crop_tight(q,al);h,wd=ac.shape
    clumps.append(dict(t='c',p='c',w=int(wd),h=int(h),ax=wd/2,ay=float(h-2),L=0,g=[round(float(v),3) for v in qref],
                       src='data:image/png;base64,'+base64.b64encode(pack(qc,ac,qref)).decode()))
print('marks',len(marks),'(light',sum(m['p']=='l' for m in marks),'dark',sum(m['p']=='d' for m in marks),') clumps',len(clumps))
os.makedirs(OUT,exist_ok=True)
js='// v13 grass-blade sprites, CUT from the supplied sheets by docs/tools/v13/extract_blades.py (nothing here is drawn).\n// m = mark from the patch sheet (p: l light flick / d dark sprig), c = blade clump from beside the berry bushes.\n// png = ratio colour / g (multiply-able), alpha; tone = ground colour * g.  w,h,ax,ay in sprite pixels; L = luminance of the green it was cut from.\nconst BLADES='+json.dumps(marks+clumps,separators=(',',':'))+';\n'
open(os.path.join(OUT,'blades.js'),'w').write(js);print('blades.js',len(js)//1024,'KB')
