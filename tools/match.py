import numpy as np
from PIL import Image
import fit
B=fit.B
G={("tt32","teal"):[[6,7,10],[3,11,8],[4,5,9]],
("tt33","green"):[[12,11,9],[42,45,7],[43,44,8]],
("tt33","red"):[[21,20,19,17],[22,25,26,18],[23,27,28,16],[24,10,13,14]],
("tt33","blue"):[[35,36,38],[32,40,39],[33,34,37]],
("tt34","teal"):[[4,3,10,17],[11,5,6,16],[14,7,9,12],[15,8,18,13]],
("eh21","teal"):[[4,3,10,17],[11,5,6,16],[14,7,9,12],[15,8,18,13]]}
def load(m,t): return np.asarray(Image.open(B+f"remastered/map/{m}.map/-{t}.dds").convert("RGBA")).astype(np.float32)
def best(a,b):   # a left of b (H,W,3): overlap o, perpendicular shift s
    H,W=a.shape[:2];res=[]
    for s in range(-6,7):
        ya=slice(max(0,s),H+min(0,s)); yb=slice(max(0,-s),H+min(0,-s))
        for o in range(2,21):
            d=np.abs(a[ya,W-o:]-b[yb,:o]).mean(); res.append((round(float(d),2),o,s))
    # seam continuity for overlap 0
    res.sort(); return res[:3]
if __name__=="__main__":
  for (m,n),g in G.items():
    print(m,n)
    T={t:load(m,t) for r in g for t in r}
    for t,x in T.items():
        a=x[...,3]; mip=fit.dds(B+f"remastered/map/{m}.map/-{t}.dds")
        print("  ",t,mip[:4],"alpha",a.min(),a.max(),round(float((a!=128).mean()),4),"rgbmax",x[...,:3].max())
    for r in range(len(g)):
      for c in range(len(g)):
        t=g[r][c]
        if T[t].shape[0]!=1024: continue
        if c+1<len(g) and T[g[r][c+1]].shape[0]==1024: print("  H",t,g[r][c+1],best(T[t][...,:3],T[g[r][c+1]][...,:3]))
        if r+1<len(g) and T[g[r+1][c]].shape[0]==1024: print("  V",t,g[r+1][c],best(T[t][...,:3].transpose(1,0,2),T[g[r+1][c]][...,:3].transpose(1,0,2)))
