import os, subprocess, sys, numpy as np
FF=os.environ.get('FFMPEG', 'ffmpeg')
def scan(path):
    w,h=43,93
    raw=subprocess.run([FF,'-v','error','-i',path,'-vf',f'scale={w}:{h}','-f','rawvideo','-pix_fmt','rgb24','-'],capture_output=True).stdout
    f=np.frombuffer(raw,np.uint8).reshape(-1,h,w,3).astype(np.float32)
    mid=f[:,25:70]   # board area
    d=np.abs(mid[1:]-mid[:-1]).mean(axis=(1,2,3))
    hits=[i+1 for i in range(1,len(d)) if d[i-1]>40 and d[i]>40]
    return len(f), hits
for p in sys.argv[1:]:
    n,h=scan(p); print(p.split('/')[-1], n, 'flash frames:', h[:20])
