import numpy as np,sys
from PIL import Image
from scipy.ndimage import gaussian_filter
def ton(f,w,h,out,exp=1.0,bloom=.10,sat=1.08,grain=.006):
    a=np.fromfile(f,'<f4').reshape(h,w,3)*exp
    b=sum(gaussian_filter(np.clip(a,0,6),(s*h/1080,s*h/1080,0)) for s in(6,24,70))/3; a=a*(1-bloom)+b*bloom
    l=a@[.2126,.7152,.0722]; a=np.clip(l[...,None]+(a-l[...,None])*sat,0,None)
    a=(a*(2.51*a+.03))/(a*(2.43*a+.59)+.14)
    a=np.clip(a,0,1)**(1/2.2); a+=np.random.default_rng(1).normal(0,grain,(h,w,1)); Image.fromarray((np.clip(a,0,1)*255+.5).astype('u1')).save(out,quality=92)
if __name__=='__main__': ton(sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4],float(sys.argv[5]) if len(sys.argv)>5 else 1)
