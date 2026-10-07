import os, subprocess, sys, numpy as np, os
FF = os.environ.get('FFMPEG', 'ffmpeg')
def scan(path):
    w,h=86,186
    raw=subprocess.run([FF,'-v','error','-i',path,'-vf',f'scale={w}:{h}','-f','rawvideo','-pix_fmt','gray','-'],capture_output=True).stdout
    f=np.frombuffer(raw,np.uint8).reshape(-1,h,w).astype(np.float32)[:,50:140]
    lap=np.abs(4*f[:,1:-1,1:-1]-f[:,:-2,1:-1]-f[:,2:,1:-1]-f[:,1:-1,:-2]-f[:,1:-1,2:]).mean(axis=(1,2))
    med=np.median(lap)
    return [i for i,v in enumerate(lap) if v<0.35*med], len(f)
for p in sys.argv[1:]:
    bad,n=scan(p)
    if bad: print(os.path.basename(p), n, 'smooth frames', bad[:12], '...' if len(bad)>12 else '', len(bad))
print('scan done')
