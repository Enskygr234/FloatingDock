# yagmurlu cam: arkada bulanik sehir isiklari, onde isigi kiran su damlalari
import numpy as np,sys
from PIL import Image
from scipy.ndimage import gaussian_filter,map_coordinates
W,H=int(sys.argv[1]),int(sys.argv[2]); k=H/1080; r=np.random.default_rng(5)
yy,xx=np.mgrid[0:H,0:W].astype('f4'); u=xx/W; v=yy/H
bg=np.zeros((H,W,3),'f4')
top=np.array([.010,.018,.040]);mid=np.array([.050,.052,.085]);low=np.array([.018,.018,.030])
t=np.clip(v/.62,0,1)[...,None]; bg+=top*(1-t)+mid*t; q=np.clip((v-.62)/.38,0,1)[...,None]; bg=bg*(1-q)+low*q
# binalarin bulanik golgeleri
b=np.zeros((H,W),'f4'); x=0
while x<W:
    w=int(W*r.uniform(.03,.09)); h=r.uniform(.28,.62); b[int(H*(.70-h*.75)):int(H*.72),x:x+w]=r.uniform(.5,1); x+=int(w*r.uniform(.8,1.15))
b=gaussian_filter(b,16*k)[...,None]; bg=bg*(1-.62*b)
def disc(cx,cy,R,col,I):
    x0,x1,y0,y1=[int(z) for z in(max(0,cx-R-3),min(W,cx+R+3),max(0,cy-R-3),min(H,cy+R+3))]
    if x0>=x1 or y0>=y1: return
    d=np.hypot(xx[y0:y1,x0:x1]-cx,yy[y0:y1,x0:x1]-cy); a=np.clip((R-d)/(1.6*k)+.5,0,1)*(.70+.38*np.clip(d/R,0,1)**5)
    bg[y0:y1,x0:x1]+=a[...,None]*np.array(col)*I
warm=[(1,.62,.26),(1,.74,.42),(1,.50,.18)];cool=[(.45,.75,1),(.62,.86,1)];neon=[(1,.18,.30),(.95,.25,.62),(.22,.90,.72)]
for i in range(230):
    y=r.normal(.60,.10) if i<150 else r.uniform(.14,.66); R=(r.uniform(9,25) if i<150 else r.uniform(8,17))*k
    c=(warm*3+cool+neon)[r.integers(14)] if i<150 else (warm*3+cool*2)[r.integers(13)]; disc(r.uniform(-.02,1.02)*W,y*H,R,c,r.uniform(.05,.42)*(1 if i<150 else .5))
for i in range(26): disc(r.uniform(0,1)*W,r.uniform(.66,.74)*H,r.uniform(26,44)*k,[(1,.93,.80),(1,.14,.08),(1,.6,.2)][r.integers(3)],r.uniform(.16,.5))
# islak yol yansimasi
f=int(H*.72); ref=bg[max(0,2*f-H):f][::-1]; n=min(H-f,ref.shape[0]); rf=gaussian_filter(ref[:n],(34*k,5*k,0)); bg[f:f+n]=bg[f:f+n]*.6+rf*.62*np.linspace(1,.45,n)[:,None,None]
bg=gaussian_filter(bg,(2.2*k,2.2*k,0))
blur=gaussian_filter(bg,(20*k,20*k,0))
# damla yukseklikleri (ust uste binmeyen)
ht=np.zeros((H,W),'f4'); sharp=np.zeros((H,W),'f4')
def drop(cx,cy,R,el=1.,wob=0.):
    x0,x1,y0,y1=[int(z) for z in(max(0,cx-R*1.5-2),min(W,cx+R*1.5+2),max(0,cy-R*el*1.4-2),min(H,cy+R*el*1.4+2))]
    if x0>=x1 or y0>=y1: return
    X=(xx[y0:y1,x0:x1]-cx)/R; Y=(yy[y0:y1,x0:x1]-cy)/(R*el); th=np.arctan2(Y,X); p=1+wob*(np.sin(th*2+cx)+.6*np.sin(th*3+cy)); X=X*(1+.10*Y) ; d=np.hypot(X,Y)/p
    z=np.sqrt(np.clip(1-d*d,0,1))*R*.62; m=ht[y0:y1,x0:x1]; np.maximum(m,z,out=m)
occ=[]; grid={}
def ok(cx,cy,R):
    g=60*k; a,b_=int(cx//g),int(cy//g)
    for i in range(a-1,a+2):
        for j in range(b_-1,b_+2):
            for (p,q_,s) in grid.get((i,j),[]):
                if (p-cx)**2+(q_-cy)**2<((s+R)*1.04)**2: return False
    grid.setdefault((a,b_),[]).append((cx,cy,R)); return True
for i in range(15): # akan damlalar ve birakan izleri
    cx=r.uniform(.02,.98)*W; end=r.uniform(.25,.98)*H; st=end-r.uniform(.2,.6)*H; R=r.uniform(8,13)*k; y=end; px=cx; drop(px,y,R*1.15,1.35,.03); ok(px,y,R*1.5); y-=R*2.2
    while y>max(0,st):
        px+=r.normal(0,1.1*k); s=r.uniform(.8,4.6)*k
        if r.random()<.72 and ok(px,y,s): drop(px,y,s,r.uniform(1,1.5),.06)
        y-=r.uniform(3,13)*k
for lo,hi,n in((11,19,75),(6,11,520),(3,6,3000),(1.2,3,15000)):
    for i in range(n):
        R=r.uniform(lo,hi)*k; cx,cy=r.uniform(0,W),r.uniform(0,H)
        if ok(cx,cy,R): drop(cx,cy,R,r.uniform(1,1.18 if R<8*k else 1.3),.05 if R>4*k else .02)
ht=gaussian_filter(ht,.55*k); gy,gx=np.gradient(ht); cov=np.clip(ht/(.9*k),0,1)
# kirilma: damla arkadaki manzarayi ters ve kucuk gosterir
s=190*k; X=xx-gx*s; Y=yy-gy*s*1.0
big=np.dstack([map_coordinates(bg[...,c],[np.clip(Y,0,H-1),np.clip(X,0,W-1)],order=1) for c in range(3)])
nz=1/np.sqrt(1+gx*gx+gy*gy); fres=(1-nz)**2.0
img=(bg*.80+blur*.20)*(1-cov[...,None]*1.0)+cov[...,None]*(big*1.12*(1-.80*fres[...,None])+.004)
spec=np.clip((-gx*.45-gy*.80)*nz+nz*.42,0,1)**46; img+=spec[...,None]*np.array([.75,.85,1])*.55*cov[...,None]
sh=gaussian_filter(np.roll(cov,int(2*k),0),2.2*k); img*=1-.22*(sh*(1-cov))[...,None]
fog=gaussian_filter(r.normal(0,1,(H,W)),60*k); fog=(fog/fog.std()*.5+.5).clip(0,1); img+= (.010+.014*fog*(1-.6*v))[...,None]*(1-cov[...,None])*np.array([.75,.85,1])
img.astype('<f4').tofile(sys.argv[3])
