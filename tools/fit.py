import numpy as np, struct, mapmodel, sys
import os
# Your own extracted KH2 files (OpenKH extract), with original/map/<m>.map and remastered/map/<m>.map/-N.dds inside.
B=os.environ.get("KH2_EXTRACT","kh2-extract").rstrip("/\\")+"/"
FL={"tt32":{"teal":list(range(3,12))},"tt33":{"green":[7,8,9,11,12,42,43,44,45],"red":[10,13,14,*range(16,29)],"blue":[*range(32,41)]},"tt34":{"teal":list(range(3,19))},"eh21":{"teal":list(range(3,19))}}
def dds(p):
    h=open(p,"rb").read(148); H,W=struct.unpack_from("<2I",h,12); return W,H,struct.unpack_from("<I",h,28)[0],h[84:88],struct.unpack_from("<5I",h,88)
def fits(m):
    by={}
    for i,t,(tr,o) in mapmodel.meshes(B+f"original/map/{m}.map"): by.setdefault(t,[]).append((i,tr))
    return by
if __name__=="__main__":
  for m,fl in FL.items():
    by=fits(m)
    for name,ps in fl.items():
      print(m,name)
      for t in ps:
        W,H,mips,cc,px=dds(B+f"remastered/map/{m}.map/-{t}.dds")
        A=[];U=[];drop=[]
        # robust: fit on all, refit on chains whose residual is small
        ch=[(i,np.array([[p[0],p[2],1] for q in tr for p,_ in q]),np.array([u for q in tr for _,u in q]),max(abs(p[1]-tr[0][0][0][1]) for q in tr for p,_ in q)) for i,tr in by[t] if tr]
        big=[c for c in ch if c[3]<1]
        best=None
        for c in big:
            MM=np.linalg.lstsq(c[1],c[2],rcond=None)
            if MM[2]<3: continue
            s2=[d for d in big if np.abs(d[1]@MM[0]-d[2]).max()<0.02]
            if best is None or len(s2)>len(best): best=s2
        sel=best
        for _ in range(3):
            A=np.vstack([c[1] for c in sel]);U=np.vstack([c[2] for c in sel]); M=np.linalg.lstsq(A,U,rcond=None)[0]
            sel=[c for c in big if np.abs(c[1]@M-c[2]).max()<0.02]
        drop=[(c[0],round(float(np.abs(c[1]@M-c[2]).max()),3)) for c in ch if not any(c is s for s in sel)]
        r=np.abs(A@M-U)*[W,H]
        print(f"{t:3} {W}x{H} mips{mips} {cc} du/dx {M[0,0]*W:.4f} du/dz {M[1,0]*W:.4f} dv/dx {M[0,1]*H:.4f} dv/dz {M[1,1]*H:.4f}  u0 {M[2,0]*W:.2f} v0 {M[2,1]*H:.2f} maxres {r.max():.2f}px drop {drop} y {A.shape}")
