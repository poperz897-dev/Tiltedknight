import numpy as np, cv2, json
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates, binary_dilation
A=cv2.imread('ref.jpg'); A=cv2.cvtColor(A,cv2.COLOR_BGR2RGB); H,W,_=A.shape
EX=[(15,15,260,80),(1285,10,1335,55),(140,0,260,95),(1020,0,1140,90),(560,195,730,350),(600,360,710,450),(350,335,430,440),(865,320,945,415),
(315,175,375,235),(410,170,500,220),(810,170,890,225),(570,455,715,510),(625,500,710,575),(755,605,835,685),(1090,40,1344,150),(0,225,90,325),(1120,610,1344,768),
(0,620,130,768),(1265,215,1344,285),(35,640,120,735),(0,415,60,520),(80,490,210,620),(1020,515,1170,640),(370,685,505,768),(1215,585,1344,680),(1255,45,1344,110),
(130,480,230,570),(1060,500,1190,640),(940,0,1010,60)]
m=np.zeros((H,W),bool)
for x0,y0,x1,y1 in EX: m[y0:y1,x0:x1]=True
lab=cv2.cvtColor(cv2.GaussianBlur(A,(0,0),1.0),cv2.COLOR_RGB2LAB).astype(float)
bg=cv2.cvtColor(cv2.medianBlur(A,31),cv2.COLOR_RGB2LAB).astype(float)
dev=np.sqrt(((lab-bg)**2).sum(2))
auto=dev>16
# dark outlines / very dark pixels not part of broad shadow: local min darkness
L=lab[...,0]; auto|= (L<bg[...,0]-28)
m|=auto
m=binary_dilation(m,iterations=3)
print('masked %.1f%%'%(m.mean()*100))
known=(~m).astype(float)
def fill(vals,known,sigs):
    out=np.zeros_like(vals); done=np.zeros(known.shape,bool)
    for s in sigs:
        w=gaussian_filter(known,s,mode='nearest')
        v=np.stack([gaussian_filter(vals[...,c]*known,s,mode='nearest') for c in range(3)],-1)
        ok=(w>0.08)&~done; out[ok]=v[ok]/w[ok,None]; done|=ok
    out[~done]=vals[~done]; return out
Af=A.astype(float)
sm=fill(Af,known,[2,4,8,16,32,64])
# keep original pixels where known (retains painted variation), blend 2px feather
fe=gaussian_filter(known,1.2)
plate=Af*fe[...,None]+sm*(1-fe[...,None])
# soften only the very fine detail of plate slightly (leaf specks that survived) 
plate=cv2.GaussianBlur(plate,(0,0),1.1)
np.save('plate.npy',plate); Image.fromarray(np.clip(plate,0,255).astype(np.uint8)).save('plate.png')
Image.fromarray((m*255).astype(np.uint8)).save('plate_mask.png')
