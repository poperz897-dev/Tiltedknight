import sys,numpy as np
from PIL import Image,ImageDraw,ImageFont
ref=Image.open('/home/claude/work/ref.jpg').convert('RGB'); 
games={'v5':'/home/claude/work/v5_baseline.png', 'v6':sys.argv[1]}
BOX={'soil_L':(300,300,370,340),'soil_UL':(330,215,400,260),'soil_C':(520,330,600,370),'soil_R':(760,380,830,440),'soil_LL':(430,420,520,480),'soil_UR':(720,180,800,215),
'grass_UL':(30,110,130,200),'grass_Utop':(540,30,700,110),'grass_UR':(900,60,1000,140),'grass_L':(20,330,140,400),'grass_R':(1050,230,1200,320),
'grass_LL':(380,620,520,700),'grass_Lmid':(560,600,760,700),'grass_LR':(900,680,1050,750),'halo_L':(240,300,290,400),'halo_B':(520,540,740,580),
'path_T':(400,40,480,110),'path_R':(1120,350,1250,410),'path_BL':(200,600,300,680)}
hx=lambda c:'#%02x%02x%02x'%tuple(int(v) for v in c)
def med(im,b): a=np.asarray(im.crop(b)).reshape(-1,3); return np.median(a,0)
print('%-10s %-8s'%('region','ref'),*['%-8s'%k for k in games],' dE(v5) dE(v6)')
tot={k:[] for k in games}
for n,b in BOX.items():
  r=med(ref,b); row=[hx(r)]; 
  for k,pth in games.items():
    g=med(Image.open(pth).convert('RGB'),b); d=np.abs(g-r).mean(); tot[k].append(d); row.append(hx(g)); row.append('%.1f'%d)
  print('%-10s'%n,*row)
print('mean abs RGB diff:',{k:round(float(np.mean(v)),1) for k,v in tot.items()})
