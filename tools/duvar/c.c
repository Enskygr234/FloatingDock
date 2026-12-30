// gercekci bulut denizi: hacimsel isin yurutme
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <pthread.h>
typedef struct{float x,y,z;}V; static V v(float a,float b,float c){V r={a,b,c};return r;} static V add(V a,V b){return v(a.x+b.x,a.y+b.y,a.z+b.z);} static V mul(V a,float s){return v(a.x*s,a.y*s,a.z*s);} static V mv(V a,V b){return v(a.x*b.x,a.y*b.y,a.z*b.z);} static float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static V nrm(V a){return mul(a,1/sqrtf(dot(a,a)));}
static V mix(V a,V b,float t){return add(mul(a,1-t),mul(b,t));} static float cl(float x,float a,float b){return x<a?a:x>b?b:x;} static float ss(float a,float b,float x){x=cl((x-a)/(b-a),0,1);return x*x*(3-2*x);}
static unsigned h3(int x,int y,int z){unsigned h=x*374761393u+y*668265263u+z*2147483647u*3u;h=(h^(h>>13))*1274126177u;h^=h>>16;h*=2246822519u;return h^(h>>13);}
static float hf(int x,int y,int z){return (h3(x,y,z)&0xffffff)/16777216.f;}
#define W(a,p) (((a)%(p)+(p))%(p))
static float gr(int x,int y,int z,int p,float fx,float fy,float fz){unsigned h=h3(W(x,p),W(y,p),W(z,p)+p*77);float a=(h&1023)/1023.f*2-1,b=((h>>10)&1023)/1023.f*2-1,c=((h>>20)&1023)/1023.f*2-1;return a*fx+b*fy+c*fz;}
static float perl(float x,float y,float z,int p){x*=p;y*=p;z*=p;int i=floorf(x),j=floorf(y),k=floorf(z);float fx=x-i,fy=y-j,fz=z-k;
#define Q(t) (t*t*t*(t*(t*6-15)+10))
 float u=Q(fx),w=Q(fy),q=Q(fz),r[2];for(int c=0;c<2;c++){float a=gr(i,j,k+c,p,fx,fy,fz-c),b=gr(i+1,j,k+c,p,fx-1,fy,fz-c),d=gr(i,j+1,k+c,p,fx,fy-1,fz-c),e=gr(i+1,j+1,k+c,p,fx-1,fy-1,fz-c);a+=(b-a)*u;d+=(e-d)*u;r[c]=a+(d-a)*w;}return r[0]+(r[1]-r[0])*q;}
static float wor(float x,float y,float z,int p){x*=p;y*=p;z*=p;int i=floorf(x),j=floorf(y),k=floorf(z);float m=9;for(int a=-1;a<2;a++)for(int b=-1;b<2;b++)for(int c=-1;c<2;c++){int X=W(i+a,p),Y=W(j+b,p),Z=W(k+c,p)+p*131;float dx=i+a+hf(X,Y,Z)-x,dy=j+b+hf(X+71,Y,Z)-y,dz=k+c+hf(X,Y+37,Z)-z,d=dx*dx+dy*dy+dz*dz;if(d<m)m=d;}return 1-cl(sqrtf(m),0,1);}
#define N 128
#define M 64
static float *A,*D;
static float tx(float*t,int n,float x,float y,float z){x=(x-floorf(x))*n;y=(y-floorf(y))*n;z=(z-floorf(z))*n;int i=x,j=y,k=z;float a=x-i,b=y-j,c=z-k;i&=n-1;j&=n-1;k&=n-1;int I=(i+1)&(n-1),J=(j+1)&(n-1),K=(k+1)&(n-1);
#define G(i,j,k) t[((k)*n+(j))*n+(i)]
 float p=G(i,j,k)+(G(I,j,k)-G(i,j,k))*a,q=G(i,J,k)+(G(I,J,k)-G(i,J,k))*a,r=G(i,j,K)+(G(I,j,K)-G(i,j,K))*a,s=G(i,J,K)+(G(I,J,K)-G(i,J,K))*a;p+=(q-p)*b;r+=(s-r)*b;return p+(r-p)*c;}
static int w,h,mode;static float*img;static V sun,sunc,zen,hor,amb,lowc;static float camy,pitch,fov,TOP=1.5f;
static float dens(V p,int full){if(p.y<0||p.y>TOP)return 0;
 float big=tx(A,N,p.x*.045f+.31f,.37f,p.z*.045f+.6f),mid=tx(A,N,p.x*.19f+.1f,.71f,p.z*.19f);float cov=.62f*big+.38f*mid; // 0..1
 float top=.28f+1.55f*ss(.42f,.86f,cov);float hh=p.y/top;if(hh>1)return 0;
 float s=tx(A,N,p.x*.52f,p.y*.52f,p.z*.52f);float prof=ss(0,.08f,hh)*(1-ss(.55f,1.f,hh));float d=s*.75f+.42f-(1-prof)*.78f; if(d<=.18f)return 0;
 if(full){float e=tx(D,M,p.x*1.15f,p.y*1.15f,p.z*1.15f),e2=tx(D,M,p.x*3.7f,p.y*3.7f,p.z*3.7f);d-=.40f*(1-e)+.17f*(1-e2);}else d-=.26f;
 return cl((d-.02f)*2.6f,0,1);}
static unsigned h2(int x,int y){unsigned h=x*374761393u+y*668265263u;h=(h^(h>>13))*1274126177u;return h^(h>>16);} static float hf2(int x,int y){return (h2(x,y)&0xffffff)/16777216.f;}
static float nd(float x,float y,float*dx,float*dy){int i=floorf(x),j=floorf(y);float a=x-i,b=y-j;float u=a*a*a*(a*(a*6-15)+10),w=b*b*b*(b*(b*6-15)+10),du=30*a*a*(a*(a-2)+1),dw=30*b*b*(b*(b-2)+1);float A=hf2(i,j),B=hf2(i+1,j),C=hf2(i,j+1),D=hf2(i+1,j+1);*dx=du*((B-A)+(A-B-C+D)*w);*dy=dw*((C-A)+(A-B-C+D)*u);return A+(B-A)*u+(C-A)*w+(A-B-C+D)*u*w;}
static float vn(float x,float y){float a,b;return nd(x,y,&a,&b);} static float fbm(float x,float y,int o){float s=0,a=.5f;for(int i=0;i<o;i++){s+=a*vn(x,y);float t=x*1.6f-y*1.2f;y=x*1.2f+y*1.6f;x=t+7.3f;a*=.5f;}return s;}
static V stars(V r){ // gercek dagilimli yildizlar + Samanyolu
 V ax=nrm(v(.80f,.34f,-.50f));float lat=dot(r,ax);V e1=nrm(v(-ax.y,ax.x,0));float lon=atan2f(dot(r,e1),dot(r,v(ax.y*e1.z-ax.z*e1.y,ax.z*e1.x-ax.x*e1.z,ax.x*e1.y-ax.y*e1.x)));
 float wob=(fbm(lon*2.2f+5,lat*3,4)-.47f)*.22f;float b=expf(-powf((lat+wob)/.17f,2)),core=expf(-powf((lat+wob*.6f)/.085f,2))*(.55f+.75f*ss(-.9f,.6f,cosf(lon-1.75f)));float cl1=fbm(lon*7+3,lat*13,6),du=fbm(lon*5.5f+11+cl1*.9f,lat*15+2,6);float dust=ss(.42f,.60f,du)*expf(-powf((lat+wob*.7f)/.10f,2));
 V c=mul(v(.0052f,.0082f,.0170f),1.f+1.2f*ss(.5f,0,r.y));V mw=add(mul(v(.022f,.027f,.042f),b*(.10f+1.25f*cl1*cl1*1.6f)),mul(v(.074f,.056f,.050f),core*(.10f+1.5f*cl1*cl1*1.5f)));c=add(c,mul(mw,1-.86f*dust));c=add(c,mul(v(.05f,.012f,.022f),core*ss(.60f,.74f,fbm(lon*16,lat*30,3))*.7f));
 float u=lon*230,q=lat*230;for(int L=0;L<3;L++){float k=L==0?1:L==1?.52f:.2f;float U=u*k+L*91,Q=q*k;int i=floorf(U),j=floorf(Q);for(int a=-1;a<2;a++)for(int d=-1;d<2;d++){float p=hf2(i+a+L*999,j+d);float lim=(L==0?.05f+.42f*b*(1-.7f*dust):L==1?.05f:.022f);if(p<lim){float sx=i+a+hf2(i+a,j+d+777),sy=j+d+hf2(i+a+555,j+d);float D=(sx-U)*(sx-U)+(sy-Q)*(sy-Q);float mg=powf(hf2(i+a+31,j+d+17),L==2?2.f:5.f);float sz=L==0?.030f:L==1?.013f:.0035f;float I=(L==0?.05f+.35f*mg:L==1?.10f+.8f*mg:.35f+2.2f*mg)*expf(-D/sz);if(L==2)I+=.05f*(1+mg*5)*expf(-D/(sz*7));float t=hf2(i+a+3,j+d+5);V sc=t<.25f?v(1.25f,.92f,.7f):t>.7f?v(.75f,.92f,1.3f):v(1,1,1);c=add(c,mul(sc,I));}}}
 return c;}
static V sky(V r){if(mode==2){float e=cl(r.y,0,1);V s=mul(stars(r),1.55f*(ss(-.01f,.20f,r.y)*.92f+.08f));s=add(s,mul(v(.011f,.026f,.044f),expf(-e*9.f)));return s;}float t=cl(r.y,0,1);V c=mix(hor,zen,1-expf(-t*4.2f));float m=cl(dot(r,sun),0,1);c=add(c,mul(sunc,.10f*powf(m,7)+.30f*powf(m,60)));c=add(c,mul(sunc,9.f*ss(.99988f,.99996f,m)+.8f*powf(m,900)));
 // yuksek ince bulutlar
 if(r.y>.02f){float k=6/(r.y+.06f);float a=tx(A,N,r.x*k*.012f,.2f,r.z*k*.045f),b=tx(D,M,r.x*k*.03f,.5f,r.z*k*.11f);float q=ss(.42f,.95f,a*.75f+b*.35f)*.42f*ss(.02f,.16f,r.y);c=mix(c,add(mul(hor,.75f),mul(sunc,.16f+.3f*powf(m,6))),q);}
 return c;}
static float hg(float c,float g){return (1-g*g)/powf(1+g*g-2*g*c,1.5f)*.0796f;}
static V trace(V o,V r,float j){V bg=sky(r);if(r.y>=0&&o.y>TOP)return bg;float t0=o.y>TOP?(TOP-o.y)/r.y:0,t1=r.y<0?-o.y/r.y:(TOP-o.y)/r.y;if(t1>70)t1=70;if(t0>=t1)return bg;
 V L=v(0,0,0);float T=1,mu=dot(r,sun),ph=.62f*hg(mu,.72f)+.38f*hg(mu,-.12f)+.035f,t=t0,dep=0,dw=0;t+=j*.03f;int zero=0;
 while(t<t1&&T>.012f){float st=.022f+t*.0075f;V p=add(o,mul(r,t));float d=dens(p,0)>0||zero<2?dens(p,1):0;if(d<=.001f){zero++;t+=st*2.0f;continue;}zero=0;
  float od=0,ls=.05f;V q=p;for(int i=0;i<7;i++){q=add(q,mul(sun,ls));od+=dens(q,i<3)*ls;ls*=1.55f;}
  float sg=11.f*d;float b=expf(-od*9.5f)*.72f+expf(-od*2.6f)*.24f+expf(-od*.8f)*.075f;float pw=1-.55f*expf(-d*3.f-od*6);V S=add(mul(sunc,b*ph*pw*9.6f),mul(mix(lowc,amb,cl(p.y/1.1f,0,1)),.55f+.45f*cl(p.y/TOP,0,1)));
  float a=1-expf(-sg*st);L=add(L,mul(S,T*a));dep+=t*T*a;dw+=T*a;T*=1-a;t+=st;}
 if(T<.013f){T=0;}
 float tr=1-T;if(dw<=0)return bg; float f=1-expf(-powf(dep/dw/19.f,1.5f));V hz=add(mul(hor,.96f),mul(sunc,.05f*powf(cl(mu,0,1),5)));V c=add(mix(mul(L,1/fmaxf(tr,1e-3f)),hz,f),v(0,0,0));
 if(t1>=69&&T>0){}
 return add(mul(c,tr),mul(r.y<0?hz:bg,T));}
static int row;static pthread_mutex_t mx=PTHREAD_MUTEX_INITIALIZER;
static void*work(void*_){for(;;){pthread_mutex_lock(&mx);int y=row++;pthread_mutex_unlock(&mx);if(y>=h)return 0;for(int x=0;x<w;x++){V s=v(0,0,0);int n=NS;for(int k=0;k<n;k++){float jx=hf(x,y,k*3+1),jy=hf(x,y,k*3+2);float a=(x+jx-w*.5f)/h*fov,b=-(y+jy-h*.5f)/h*fov;V r=nrm(v(a,b,1));float cp=cosf(pitch),sp=sinf(pitch);r=v(r.x,r.y*cp+r.z*sp,r.z*cp-r.y*sp);s=add(s,trace(v(0,camy,0),r,hf(x,y,k+9)));}
 float*o=img+(y*w+x)*3;o[0]=s.x/n;o[1]=s.y/n;o[2]=s.z/n;}}}
int main(int c,char**a){mode=atoi(a[1]);w=atoi(a[2]);h=atoi(a[3]);A=malloc(4*N*N*N);D=malloc(4*M*M*M);
 for(int k=0;k<N;k++)for(int j=0;j<N;j++)for(int i=0;i<N;i++){float x=i/(float)N,y=j/(float)N,z=k/(float)N;float p=0,am=.5f;for(int o=0,f=4;o<5;o++,f*=2,am*=.5f)p+=am*perl(x,y,z,f);p=cl(p*.95f+.5f,0,1);float q=wor(x,y,z,4)*.6f+wor(x,y,z,8)*.28f+wor(x,y,z,16)*.12f;A[(k*N+j)*N+i]=cl(p*.45f+q*.62f,0,1);}
 for(int k=0;k<M;k++)for(int j=0;j<M;j++)for(int i=0;i<M;i++){float x=i/(float)M,y=j/(float)M,z=k/(float)M;D[(k*M+j)*M+i]=wor(x,y,z,4)*.55f+wor(x,y,z,8)*.3f+wor(x,y,z,16)*.15f;}
 fov=.95f;
 if(mode==0){sun=nrm(v(-.42f,.13f,1));sunc=v(2.9f,1.65f,.82f);zen=v(.035f,.15f,.46f);hor=v(.60f,.47f,.40f);amb=v(.24f,.34f,.56f);lowc=v(.09f,.12f,.24f);camy=1.75f;pitch=-.115f;}
 else {sun=nrm(v(.46f,.085f,1));sunc=v(2.9f,1.05f,.85f);zen=v(.11f,.10f,.34f);hor=v(.78f,.34f,.40f);amb=v(.40f,.25f,.50f);lowc=v(.16f,.09f,.25f);camy=1.7f;pitch=-.10f;}
 if(mode==2){sun=nrm(v(-.95f,.24f,.42f));sunc=v(.135f,.165f,.235f);zen=v(.004f,.007f,.016f);hor=v(.012f,.027f,.046f);amb=v(.006f,.011f,.025f);lowc=v(.0015f,.003f,.008f);camy=1.75f;pitch=.10f;fov=1.25f;}
 img=malloc(12*w*h);pthread_t p[8];int nt=2;for(int i=0;i<nt;i++)pthread_create(p+i,0,work,0);for(int i=0;i<nt;i++)pthread_join(p[i],0);
 FILE*f=fopen(a[4],"wb");fwrite(img,12,w*h,f);fclose(f);return 0;}
