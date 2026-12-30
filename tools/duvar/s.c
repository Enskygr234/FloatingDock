// gercekci deniz alti: dalgali yuzey, isik huzmeleri, kum dip, kayalar
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <pthread.h>
typedef struct{float x,y,z;}V; static V v(float a,float b,float c){V r={a,b,c};return r;} static V add(V a,V b){return v(a.x+b.x,a.y+b.y,a.z+b.z);} static V mul(V a,float s){return v(a.x*s,a.y*s,a.z*s);} static V mv(V a,V b){return v(a.x*b.x,a.y*b.y,a.z*b.z);} static float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static V nrm(V a){return mul(a,1/sqrtf(dot(a,a)));}
static float cl(float x,float a,float b){return x<a?a:x>b?b:x;} static float ss(float a,float b,float x){x=cl((x-a)/(b-a),0,1);return x*x*(3-2*x);} static V mix(V a,V b,float t){return add(mul(a,1-t),mul(b,t));}
static unsigned h2(int x,int y){unsigned h=x*374761393u+y*668265263u;h=(h^(h>>13))*1274126177u;return h^(h>>16);} static float hf(int x,int y){return (h2(x,y)&0xffffff)/16777216.f;}
static float vn(float x,float y){int i=floorf(x),j=floorf(y);float a=x-i,b=y-j;a=a*a*(3-2*a);b=b*b*(3-2*b);float p=hf(i,j),q=hf(i+1,j),r=hf(i,j+1),s=hf(i+1,j+1);p+=(q-p)*a;r+=(s-r)*a;return p+(r-p)*b;}
static float fbm(float x,float y,int o){float s=0,a=.5f;for(int i=0;i<o;i++){s+=a*vn(x,y);float t=x*1.6f-y*1.2f;y=x*1.2f+y*1.6f;x=t+7.3f;a*=.5f;}return s;}
static float vn3(float x,float y,float z){int k=floorf(z);float c=z-k;c=c*c*(3-2*c);return vn(x+k*37.7f,y+k*17.3f)*(1-c)+vn(x+(k+1)*37.7f,y+(k+1)*17.3f)*c;}
static float fb3(V p,int o){float s=0,a=.5f;for(int i=0;i<o;i++){s+=a*vn3(p.x,p.y,p.z);p=v(p.x*.8f*2+p.z*.6f*2,p.y*2.03f,p.z*.8f*2-p.x*.6f*2);a*=.5f;}return s;}
#define SURF 7.5f
// kostik: su dalgalarinin dipte topladigi isik
static float caus(float x,float y,float sh){float s=0,m=1;float px=x,py=y;float a=1e9;for(int k=0;k<3;k++){float qx=px+.9f*sinf(py*1.1f+k*1.7f)+.55f*sinf(px*.7f+k),qy=py+.9f*sinf(px*1.3f+k*2.1f)+.5f*cosf(py*.8f-k);float n=fabsf(vn(qx*1.25f+k*11,qy*1.25f)-.5f)*2;s+=powf(1-n,sh)*m;m*=.75f;px=px*1.7f+3;py=py*1.7f-5;}return s;}
static float ter(float x,float z){float d=-1.9f+1.1f*fbm(x*.13f+3,z*.13f,3)+.10f*fbm(x*.9f,z*.9f,3);d+=ss(3,13,fabsf(x+.10f*z-1))*1.5f*fbm(x*.21f+9,z*.21f,2);return d;}
static float ripple(float x,float z){float w=x*1.5f+z*5.2f+2.6f*fbm(x*.6f,z*.6f,3);return .018f*powf(.5f+.5f*sinf(w*1.55f),1.6f)+.010f*fbm(x*14,z*14,2);}
static float smin(float a,float b,float k){float h=cl(.5f+.5f*(b-a)/k,0,1);return b+(a-b)*h-k*h*(1-h);}
typedef struct{float x,z,r,sy;}R; static R rk[60];static int nr;
static float rock(V p){float d=9;for(int i=0;i<nr;i++){float dx=p.x-rk[i].x,dz=p.z-rk[i].z;float hd=dx*dx+dz*dz;if(hd>rk[i].r*rk[i].r*9+4)continue;float by=ter(rk[i].x,rk[i].z)+rk[i].r*.12f;V q=v(dx,(p.y-by)/rk[i].sy,dz);float s=(sqrtf(dot(q,q))-rk[i].r)*.75f;d=smin(d,s,.35f);}if(d<1.0f){d-=.62f*(fb3(mul(p,1.05f),4)-.47f);d-=.20f*(fb3(mul(p,4.1f),3)-.44f);}return d;}
static float map(V p,int*m){float t=(p.y-ter(p.x,p.z)-ripple(p.x,p.z))*.8f;float r=rock(p);if(m)*m=r<t;return r<t?r:t;}
static V sun;static int w,h,row;static float*img;static pthread_mutex_t mx=PTHREAD_MUTEX_INITIALIZER;
static V sigma={.115f,.040f,.024f};
static V wcol(float ry){float u=ss(-.5f,.75f,ry);return mix(v(.004f,.045f,.105f),v(.040f,.36f,.56f),u*u*.85f+.10f*u);}
static float shaft(V p){float t=(SURF-p.y)/sun.y;float x=p.x+sun.x*t,z=p.z+sun.z*t;float c=caus(x*.42f,z*.42f,3.0f);float big=ss(.34f,.70f,fbm(x*.16f+4,z*.16f+1,2)*1.35f);return c*c*.42f*(.25f+big);}
static V shade(V p,V n,int m,V r){V al;if(m){float a=fb3(mul(p,2.2f),4),b=fb3(mul(p,6.f),3);al=mix(v(.10f,.095f,.075f),v(.30f,.25f,.19f),a);al=mix(al,v(.26f,.12f,.20f),ss(.52f,.68f,b)*.55f);al=mix(al,v(.12f,.20f,.08f),ss(.2f,.8f,n.y)*ss(.42f,.62f,a)*.75f);}else{float g=fbm(p.x*26,p.z*26,2);al=mul(v(.62f,.54f,.40f),.72f+.40f*g);al=mul(al,.80f+.35f*fbm(p.x*1.2f,p.z*1.2f,3));}
 float dep=SURF-p.y;V tr=v(expf(-sigma.x*dep*1.1f),expf(-sigma.y*dep*1.1f),expf(-sigma.z*dep*1.1f));float dif=cl(dot(n,sun),0,1);float sh=1;V q=add(p,mul(n,.03f));float t=.06f;for(int i=0;i<22&&t<5;i++){float d=map(add(q,mul(sun,t)),0);sh=fminf(sh,9*d/t);if(d<.004f){sh=0;break;}t+=cl(d,.05f,.5f);}sh=cl(sh,0,1);
 float tt=dep/sun.y;float ca=caus((p.x+sun.x*tt)*.62f,(p.z+sun.z*tt)*.62f,5.f);float ao=cl(.35f+.65f*map(add(p,mul(n,.35f)),0)/.28f,0,1);
 V L=add(mul(v(1.9f,1.95f,1.75f),dif*sh*(.35f+1.0f*ca)),mul(v(.24f,.55f,.68f),(.55f+.45f*n.y)*ao));return mv(mv(al,L),tr);}
static V trace(V o,V r,float j){float t=.4f,tm=60;int hit=0,m=0;if(r.y>0)tm=(SURF-o.y)/r.y;float te=fminf(tm,42);for(int i=0;i<190&&t<te;i++){float d=map(add(o,mul(r,t)),&m);if(d<.0012f*t){hit=1;break;}t+=d;}V c;V wc=wcol(r.y);if(hit){V p=add(o,mul(r,t));float e=.0014f*t+.001f;V n=nrm(v(map(v(p.x+e,p.y,p.z),0)-map(v(p.x-e,p.y,p.z),0),map(v(p.x,p.y+e,p.z),0)-map(v(p.x,p.y-e,p.z),0),map(v(p.x,p.y,p.z+e),0)-map(v(p.x,p.y,p.z-e),0)));c=shade(p,n,m,r);}
 else if(r.y>0&&tm<60){t=tm;float x=o.x+r.x*t,z=o.z+r.z*t;float e=.05f;
#define HH(x,z) (.9f*fbm((x)*.55f,(z)*.55f+2,4)+.22f*fbm((x)*2.4f,(z)*2.4f,3))
  float h0=HH(x,z),hx=HH(x+e,z),hz=HH(x,z+e);V n=nrm(v((hx-h0)/e*.42f,-1,(hz-h0)/e*.42f));float co=-dot(r,n)*-1;co=fabsf(dot(r,n));float s2=1.77f*(1-co*co);if(s2<1){V rf=add(mul(r,1.33f),mul(n,-(1.33f*co-sqrtf(1-s2))*-1));rf=nrm(rf);V su=nrm(v(sun.x*1.33f,sun.y,sun.z*1.33f));float g=cl(dot(v(rf.x,fabsf(rf.y),rf.z),su),0,1);float F=1-powf(ss(.55f,1.f,s2),2);c=add(mul(v(.52f,.86f,.98f),.95f*F),mul(v(1,1,.92f),12*powf(g,42)+1.5f*powf(g,7)));c=mix(wcol(-.1f),c,F);}else c=mul(wcol(-.12f),1.15f+.5f*h0);}
 else {t=te;c=wc;}
 V T=v(expf(-sigma.x*t*1.15f),expf(-sigma.y*t*1.75f),expf(-sigma.z*t*1.9f));c=add(mv(c,T),v(wc.x*(1-T.x),wc.y*(1-T.y),wc.z*(1-T.z)));
 float dt=.55f,mu=cl(dot(r,sun),0,1),ph=.10f+.55f*powf(mu,4)+1.3f*powf(mu,18);float g=0;V acc=v(0,0,0);for(float s=j*dt;s<fminf(t,26);s+=dt){V p=add(o,mul(r,s));float k=shaft(p)*ss(-3,SURF,p.y)*expf(-s*.055f)*dt;acc=add(acc,mul(v(.16f*expf(-.09f*s),.42f*expf(-.02f*s),.50f),k*ph*.62f));}return add(c,acc);}
static void*work(void*_){for(;;){pthread_mutex_lock(&mx);int y=row++;pthread_mutex_unlock(&mx);if(y>=h)return 0;for(int x=0;x<w;x++){V s=v(0,0,0);int n=3;for(int k=0;k<n;k++){float a=(x+hf(x*7+k,y)-w*.5f)/h*1.25f,b=-(y+hf(x,y*7+k)-h*.5f)/h*1.25f;V r=nrm(v(a,b,1));float c=cosf(.10f),q=sinf(.10f);r=v(r.x,r.y*c+r.z*q,r.z*c-r.y*q);V t=trace(v(0,1.1f,0),r,hf(x+k*991,y));s=add(s,v(fminf(t.x,6),fminf(t.y,6),fminf(t.z,6)));}float*o=img+(y*w+x)*3;o[0]=s.x/n;o[1]=s.y/n;o[2]=s.z/n;}}}
int main(int c,char**a){w=atoi(a[1]);h=atoi(a[2]);sun=nrm(v(.30f,1,.62f));
 for(int i=0;i<900&&nr<44;i++){float z=2.6f+hf(i,1)*24,x=(hf(i,2)-.5f)*z*2.5f;float side=fabsf(x)/(z*.9f);if(side<.38f&&hf(i,5)>.14f)continue;R q={x,z,(.25f+hf(i,3)*hf(i,3)*1.25f)*(.6f+side*.8f),.6f+.55f*hf(i,4)};rk[nr++]=q;}
 img=malloc(12*w*h);pthread_t p[4];for(int i=0;i<2;i++)pthread_create(p+i,0,work,0);for(int i=0;i<2;i++)pthread_join(p[i],0);FILE*f=fopen(a[3],"wb");fwrite(img,12,w*h,f);fclose(f);return 0;}
