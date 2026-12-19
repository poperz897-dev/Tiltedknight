"""Generates the transparent grassblade + mushroom sprites in assets/ground_ref/ (modelled on crops of references/gemini_forest_reference.webp).
Run: python3 make_ground_sprites.py <out_dir>.  Deterministic (fixed seeds)."""
import sys, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
SS=6
OUT=sys.argv[1] if len(sys.argv)>1 else '.'
def bez(p0,p1,p2,t): return ((1-t)**2*p0[0]+2*(1-t)*t*p1[0]+t*t*p2[0],(1-t)**2*p0[1]+2*(1-t)*t*p1[1]+t*t*p2[1])
def blade_poly(base,tip,bend,wmax,peak=.38,n=28):
    bx,by=base;tx,ty=tip;mx,my=(bx+tx)/2,(by+ty)/2;dx,dy=tx-bx,ty-by;L=math.hypot(dx,dy)or 1;nx,ny=-dy/L,dx/L
    ctrl=(mx+nx*bend,my+ny*bend);L_=[];R_=[];C=[]
    for i in range(n+1):
        t=i/n;px,py=bez(base,ctrl,tip,t);ax,ay=bez(base,ctrl,tip,min(1,t+.01));bx_,by_=bez(base,ctrl,tip,max(0,t-.01))
        tdx,tdy=ax-bx_,ay-by_;tl=math.hypot(tdx,tdy)or 1;tnx,tny=-tdy/tl,tdx/tl
        w=wmax*(math.sin(math.pi*min(1,(t/peak)*.5 if t<peak else .5+(t-peak)/(1-peak)*.5))**1.0)*(1-t)**.35 if 0<t<1 else 0
        w=max(w,wmax*.12*(1-t)) if t<.2 else w
        L_.append((px+tnx*w,py+tny*w));R_.append((px-tnx*w,py-tny*w));C.append((px,py))
    return L_,R_,C
def sh(c,f): return tuple(max(0,min(255,int(v*f))) for v in c)
def draw_blade(d,base,tip,bend,wmax,fill,hi,line,ol,ow):
    L,R,C=blade_poly(base,tip,bend,wmax);poly=L+R[::-1]
    d.polygon(poly,fill=fill)
    d.polygon(L+C[::-1],fill=hi)                       # lit half
    d.line(C[2:-3],fill=line,width=max(1,int(ow*.8)))    # midrib
    d.line(poly+[poly[0]],fill=ol,width=ow,joint='curve')
PAL={'sun':dict(fill=(84,118,40),hi=(140,170,60),line=(54,84,32),ol=(26,44,24)),
     'shade':dict(fill=(64,102,56),hi=(104,140,70),line=(44,76,46),ol=(22,42,32))}
def clump(w,h,blades,pal,seed,ow=5):
    rnd=random.Random(seed);W,H=w*SS,h*SS;im=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(im)
    p=PAL[pal];bx0=W*.5
    bl=[]
    for (ax,ln,bend,wd) in blades:                  # angle (deg from vertical), length fraction, bend, width fraction
        bl.append((ax,ln,bend,wd))
    bl.sort(key=lambda b:-abs(b[0]))                # outer blades behind, centre in front
    for k,(ax,ln,bend,wd) in enumerate(bl):
        a=math.radians(ax);base=(bx0+rnd.uniform(-.05,.05)*W+ax*.0015*W,H*.97);L=H*.93*ln
        tip=(base[0]+math.sin(a)*L,base[1]-math.cos(a)*L)
        f=.78+.22*k/max(1,len(bl)-1)
        draw_blade(d,base,tip,bend*L,wd*W,sh(p['fill'],f),sh(p['hi'],f),sh(p['line'],f),p['ol'],ow*SS//3)
    # soft base shadow tuft
    return im
def finish(im,w,h,name,ds=None):
    im=im.resize((w*2//1,h*2//1),Image.LANCZOS) if False else im.resize((w,h),Image.LANCZOS)
    im.save(f'{OUT}/{name}.png');return im
def mk_grass():
    S={}
    tall_a=[(-26,.72,.09,.05),(-16,.9,.07,.055),(-7,1.0,.05,.058),(2,.94,-.02,.058),(11,.98,-.06,.055),(20,.82,-.09,.05),(29,.62,-.1,.045),(-34,.5,.11,.04)]
    tall_b=[(-20,.8,.08,.055),(-8,1.0,.04,.06),(5,.96,-.03,.06),(16,.84,-.08,.055),(27,.58,-.1,.045)]
    wide=[(-48,.42,.12,.05),(-34,.66,.1,.055),(-22,.84,.07,.06),(-10,.72,.03,.055),(6,.92,-.03,.06),(18,1.0,-.06,.062),(30,.8,-.08,.055),(44,.5,-.12,.05),(-2,.6,.0,.05)]
    tuft_a=[(-20,.7,.08,.08),(-6,1.0,.03,.09),(8,.88,-.05,.08),(22,.6,-.08,.07)]
    tuft_b=[(-26,.6,.1,.085),(-10,.92,.04,.09),(4,1.0,-.02,.09),(18,.76,-.07,.085),(32,.5,-.09,.075)]
    for pal in('sun','shade'):
        S[f'grass_tall_a_{pal}']=finish(clump(96,170,tall_a,pal,1),96,170,f'grass_tall_a_{pal}')
        S[f'grass_tall_b_{pal}']=finish(clump(80,150,tall_b,pal,2),80,150,f'grass_tall_b_{pal}')
        S[f'grass_wide_{pal}']=finish(clump(150,140,wide,pal,3),150,140,f'grass_wide_{pal}')
        S[f'grass_tuft_a_{pal}']=finish(clump(40,44,tuft_a,pal,4,ow=3),40,44,f'grass_tuft_a_{pal}')
        S[f'grass_tuft_b_{pal}']=finish(clump(46,40,tuft_b,pal,5,ow=3),46,40,f'grass_tuft_b_{pal}')
    # tiny sprigs: no outline, thin dark strokes (the reference's smallest marks)
    for pal,col in(('sun',(60,92,38)),('shade',(34,66,52))):
        for i,(n,seed) in enumerate([(3,11),(4,12),(2,13)]):
            rnd=random.Random(seed);W,H=22*SS,18*SS;im=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(im)
            for k in range(n):
                a=math.radians(-28+56*k/max(1,n-1)+rnd.uniform(-6,6));b=(W/2,H*.96);L=H*rnd.uniform(.6,.95)
                t=(b[0]+math.sin(a)*L,b[1]-math.cos(a)*L);c=(b[0]+math.sin(a)*L*.4+rnd.uniform(-2,2)*SS,b[1]-L*.55)
                pts=[bez(b,c,t,j/16) for j in range(17)];d.line(pts,fill=col+(235,),width=int(1.6*SS))
            im=im.resize((22,18),Image.LANCZOS);im.save(f'{OUT}/grass_sprig_{"abc"[i]}_{pal}.png')
    # fern frond (serrated, as at the top of the reference)
    for pal in('sun','shade'):
        p=PAL[pal];W,H=80*SS,120*SS;im=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(im)
        base=(W*.45,H*.97);tip=(W*.62,H*.06);ctrl=(W*.3,H*.5);ol=p['ol']
        pts=[bez(base,ctrl,tip,j/40) for j in range(41)]
        for j in range(4,39):
            t=j/40;px,py=pts[j];qx,qy=pts[j+1];ang=math.atan2(qy-py,qx-px);ll=W*.42*math.sin(math.pi*min(1,t*1.05))**.7*(1-t*.5)
            for sgn in(-1,1):
                a=ang+sgn*math.radians(62);ex,ey=px+math.cos(a)*ll,py+math.sin(a)*ll;mx,my=(px+ex)/2,(py+ey)/2;nx,ny=-math.sin(a),math.cos(a);w=ll*.17
                poly=[(px,py),(mx+nx*w,my+ny*w),(ex,ey),(mx-nx*w,my-ny*w)];d.polygon(poly,fill=p['fill'] if sgn<0 else p['hi'],outline=ol)
        d.line(pts,fill=ol,width=int(2.4*SS))
        im.resize((80,120),Image.LANCZOS).save(f'{OUT}/grass_fern_{pal}.png')
def mushroom(w,h,cap,capd,spot,stem,stemd,seed,name,spots=7,capw=.92,caph=.46,stemw=.26):
    rnd=random.Random(seed);W,H=w*SS,h*SS;im=Image.new('RGBA',(W,H),(0,0,0,0));d=ImageDraw.Draw(im);ol=(38,22,14)
    cx=W*.5;ow=int(2.4*SS)
    st_t=H*(caph*.86);st_b=H*.96;sw=W*stemw
    # stem: tapered, slightly curved
    stp=[(cx-sw*.5,st_t),(cx+sw*.5,st_t),(cx+sw*.62,st_b),(cx-sw*.62,st_b)]
    d.polygon(stp,fill=stem);d.polygon([(cx+sw*.05,st_t),(cx+sw*.5,st_t),(cx+sw*.62,st_b),(cx+sw*.15,st_b)],fill=stemd);d.line(stp+[stp[0]],fill=ol,width=ow,joint='curve')
    # base blobs
    d.ellipse((cx-sw*.9,st_b-H*.04,cx+sw*.9,st_b+H*.025),fill=sh((70,96,50),.9),outline=ol,width=ow//2)
    # cap: dome, flat rim underside
    cw=W*capw;ch=H*caph;ctop=H*.03;cb=ctop+ch
    dome=[(cx-cw/2+cw*i/40,cb-ch*math.sqrt(max(0,1-((i/40*2-1)**2)))**.95*1.0) for i in range(41)]
    under=[(cx+cw/2-cw*i/20,cb+ch*.10*math.sin(math.pi*i/20)) for i in range(21)]
    cap_poly=dome+under
    d.polygon(cap_poly,fill=cap)
    shade=Image.new('L',(W,H),0);sd=ImageDraw.Draw(shade);sd.polygon([(cx+cw*.05,ctop)]+dome[22:]+under[:12],fill=255);sd.ellipse((cx-cw*.5,cb-ch*.35,cx+cw*.5,cb+ch*.35),fill=0)
    layer=Image.new('RGBA',(W,H),capd+(255,));im.paste(layer,(0,0),Image.composite(shade,Image.new('L',(W,H),0),shade).filter(ImageFilter.GaussianBlur(SS*3)).point(lambda v:int(v*.75)))
    d=ImageDraw.Draw(im)
    # clip shade to cap by redrawing outside area transparent
    mask=Image.new('L',(W,H),0);ImageDraw.Draw(mask).polygon(cap_poly,fill=255);stemmask=Image.new('L',(W,H),0);ImageDraw.Draw(stemmask).polygon(stp,fill=255)
    a=np.array(im);m=np.array(mask)|np.array(stemmask)|np.array(Image.new('L',(W,H),0));ellm=Image.new('L',(W,H),0);ImageDraw.Draw(ellm).ellipse((cx-sw*.9,st_b-H*.04,cx+sw*.9,st_b+H*.025),fill=255);m|=np.array(ellm)
    a[...,3]=np.where(m>0,a[...,3],0);im=Image.fromarray(a);d=ImageDraw.Draw(im)
    # spots with outline
    for i in range(spots):
        t=rnd.uniform(.12,.88);x=cx-cw/2+cw*t;ye=cb-ch*math.sqrt(max(0,1-((t*2-1)**2)))**.95
        y=ye+rnd.uniform(.18,.6)*(cb-ye)*.85;r=rnd.uniform(.035,.06)*W
        d.ellipse((x-r,y-r*.8,x+r,y+r*.8),fill=spot,outline=sh(capd,.7),width=max(1,SS//2))
    # cap highlight
    d.arc((cx-cw*.38,ctop+ch*.12,cx+cw*.1,ctop+ch*.6),200,260,fill=sh(cap,1.35),width=int(2.2*SS))
    d.line(cap_poly+[cap_poly[0]],fill=ol,width=ow,joint='curve')
    d.line([(cx-cw/2,cb+ch*.0),(cx+cw/2,cb)],fill=sh(capd,.5),width=ow//2)
    im.resize((w,h),Image.LANCZOS).save(f'{OUT}/{name}.png')
def mk_mush():
    mushroom(96,112,(205,142,62),(150,86,38),(246,226,170),(214,204,186),(160,152,142),21,'mushroom_big_orange',spots=8)
    mushroom(50,62,(176,78,62),(120,46,40),(236,214,190),(206,198,184),(150,142,132),22,'mushroom_small_red',spots=4,capw=.95)
    mushroom(48,58,(226,164,70),(168,104,42),(250,232,176),(224,214,196),(168,160,148),23,'mushroom_small_orange',spots=3,capw=.95)
mk_grass();mk_mush();print('done')
