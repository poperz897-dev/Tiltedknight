import numpy as np, json
from PIL import Image, ImageDraw, ImageFont
from sklearn.cluster import KMeans
from skimage import color as skc
from scipy import ndimage as ndi
im=Image.open('../ref.jpg').convert('RGB'); A=np.asarray(im).astype(float); H,W,_=A.shape
EX=[(15,15,260,80),(1285,10,1335,55),(140,0,260,95),(1020,0,1140,90),(560,195,730,350),(600,360,710,450),(350,335,430,440),(865,320,945,415),
(315,175,375,235),(410,170,500,220),(810,170,890,225),(570,455,715,510),(625,500,710,575),(755,605,835,685),(1090,40,1344,150),(0,225,90,325),(1120,610,1344,768),
(0,620,130,768),(1265,215,1344,285),(35,640,120,735),(0,415,60,520),(80,490,210,620),(1020,515,1170,640),(370,685,505,768),(1215,585,1344,680),(1255,45,1344,110)]
ex=np.zeros((H,W),bool)
for x0,y0,x1,y1 in EX: ex[y0:y1,x0:x1]=True
CS=16
poly=[(270,360),(300,260),(380,200),(520,160),(700,150),(850,185),(960,240),(1005,320),(990,390),(900,450),(780,500),(640,530),(470,505),(340,440)]
pm=Image.new('L',(W,H),0); ImageDraw.Draw(pm).polygon(poly,fill=255); pm=np.asarray(pm)>0
din=ndi.distance_transform_edt(pm); dout=ndi.distance_transform_edt(~pm); sd=np.where(pm,-din,dout)  # signed dist, negative inside
cx,cy,a,b=640,340,370,190
rows=[]
for gy in range(0,H-CS+1,CS):
  for gx in range(0,W-CS+1,CS):
    if ex[gy:gy+CS,gx:gx+CS].mean()>0.02: continue
    p=A[gy:gy+CS,gx:gx+CS].reshape(-1,3); med=np.median(p,0)
    lum=p@[.299,.587,.114]
    if lum.std()>22: continue     # edges, small objects, outlines
    xc,yc=gx+CS/2,gy+CS/2
    rows.append((xc,yc,*med,sd[int(yc),int(xc)],np.hypot((xc-cx)/a,(yc-cy)/b)))
R=np.array(rows); print('clean cells',len(R),'of',(W//CS)*(H//CS))
rgb=R[:,2:5]; lab=skc.rgb2lab(rgb[None]/255)[0]
hsv=skc.rgb2hsv(rgb[None]/255)[0]
# class: soil (inside poly, not green-dominant), path(tan outside), grass
sd_=R[:,5]; isg=(rgb[:,1]>rgb[:,0]+6)
cls=np.where(~isg & (sd_<8),'soil',np.where(~isg,'path','grass'))
# polygon interior cells that are green (moss/transition) -> grass-in-clearing
cls=np.where((sd_<-6)&isg,'moss_in_clearing',cls)
fam={}
K={'soil':5,'path':3,'grass':8,'moss_in_clearing':2}
for c,k in K.items():
  m=cls==c
  if m.sum()<k: continue
  km=KMeans(k,n_init=5,random_state=1).fit(lab[m])
  cent=skc.lab2rgb(km.cluster_centers_[None])[0]*255
  for i in range(k):
    mm=np.where(m)[0][km.labels_==i]
    fam.setdefault(c,[]).append(dict(rgb=[int(v) for v in cent[i]],hex='#%02x%02x%02x'%tuple(int(v) for v in cent[i]),n=int(len(mm)),
      pct=round(100*len(mm)/m.sum(),1),mean_xy=[int(R[mm,0].mean()),int(R[mm,1].mean())],mean_r=round(float(R[mm,6].mean()),2)))
  fam[c].sort(key=lambda d:sum(d['rgb']))
# radial bands (normalised ellipse radius): median colour & hue
bands=[(0,.35),(.35,.6),(.6,.8),(.8,.95),(.95,1.1),(1.1,1.35),(1.35,1.7),(1.7,3)]
bs=[]
for lo,hi in bands:
  m=(R[:,6]>=lo)&(R[:,6]<hi)
  if m.sum()<3: continue
  med=np.median(rgb[m],0); hh=hsv[m]
  bs.append(dict(r=[lo,hi],n=int(m.sum()),median='#%02x%02x%02x'%tuple(int(v) for v in med),
     p10='#%02x%02x%02x'%tuple(int(v) for v in np.percentile(rgb[m],10,0)),p90='#%02x%02x%02x'%tuple(int(v) for v in np.percentile(rgb[m],90,0)),
     green_frac=round(float(isg[m].mean()),2)))
# upper vs lower vs left vs right grass (outside clearing)
sect={}
for nm,f in {'upper':lambda x,y:y<250,'lower':lambda x,y:y>470,'left':lambda x,y:x<260,'right':lambda x,y:x>1010}.items():
  m=(cls=='grass')&np.array([f(x,y) for x,y in R[:,:2]])
  if m.sum()<3: continue
  km=KMeans(4,n_init=5,random_state=1).fit(lab[m]); cent=skc.lab2rgb(km.cluster_centers_[None])[0]*255
  cnt=np.bincount(km.labels_,minlength=4)
  sect[nm]=sorted([dict(hex='#%02x%02x%02x'%tuple(int(v) for v in cent[i]),pct=round(100*cnt[i]/m.sum(),1)) for i in range(4)],key=lambda d:-d['pct'])
json.dump(dict(cell=CS,families=fam,radial_bands=bs,grass_sectors=sect,class_counts={c:int((cls==c).sum()) for c in set(cls)}),open('palette.json','w'),indent=1)
print(json.dumps(dict(families=fam,bands=bs,sect=sect),indent=0)[:6000])
# ---- palette sheet
try: ft=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',13)
except: ft=ImageFont.load_default()
rowsN=sum(len(v) for v in fam.values())+len(bs)+sum(len(v) for v in sect.values())+4
S=Image.new('RGB',(900,30*rowsN+40),(24,24,28)); d=ImageDraw.Draw(S); y=10
for c,L in fam.items():
  d.text((10,y),f'{c.upper()}',fill=(240,240,240),font=ft); y+=20
  for f in L:
    d.rectangle((10,y,90,y+22),fill=tuple(f['rgb'])); d.text((100,y+3),f"{f['hex']}  {f['pct']}% of class  n={f['n']}  mean xy={f['mean_xy']}  mean r={f['mean_r']}",fill=(220,220,220),font=ft); y+=26
d.text((10,y),'RADIAL BANDS from clearing centre (ellipse radius 1.0 = clearing edge), median / p10 / p90',fill=(240,240,240),font=ft); y+=20
for bnd in bs:
  for k,xo in (('p10',10),('median',70),('p90',130)): d.rectangle((xo,y,xo+55,y+22),fill=tuple(int(bnd[k][i:i+2],16) for i in (1,3,5)))
  d.text((200,y+3),f"r {bnd['r'][0]}-{bnd['r'][1]}  median {bnd['median']}  green cells {int(bnd['green_frac']*100)}%  n={bnd['n']}",fill=(220,220,220),font=ft); y+=26
d.text((10,y),'GRASS BY SECTOR (outside clearing)',fill=(240,240,240),font=ft); y+=20
for nm,L in sect.items():
  d.text((10,y+3),nm,fill=(200,200,200),font=ft)
  for i,f in enumerate(L): d.rectangle((90+i*70,y,90+i*70+64,y+22),fill=tuple(int(f['hex'][j:j+2],16) for j in (1,3,5)))
  d.text((90+4*70+10,y+3),'  '.join(f"{f['hex']} {f['pct']}%" for f in L),fill=(220,220,220),font=ft); y+=26
S.crop((0,0,900,y+10)).save('palette_sheet.png')
# ---- spatial colour map: median cell colours, excluded cells hatched grey, + class map
sm=Image.new('RGB',(W,H),(40,40,44)); sd2=ImageDraw.Draw(sm)
for (x,y,r_,g_,b_,s,rr),c in zip(R,cls): sd2.rectangle((x-CS/2,y-CS/2,x+CS/2,y+CS/2),fill=(int(r_),int(g_),int(b_)))
sm.save('spatial_map_cells.png')
cc={'soil':(120,70,30),'path':(230,190,110),'grass':(60,180,70),'moss_in_clearing':(200,60,200)}
cm=Image.new('RGB',(W,H),(30,30,30)); d2=ImageDraw.Draw(cm)
for (x,y,*_),c in zip(R,cls): d2.rectangle((x-CS/2,y-CS/2,x+CS/2,y+CS/2),fill=cc[c])
d2.polygon(poly,outline=(255,255,255))
cm.save('spatial_map_classes.png')
