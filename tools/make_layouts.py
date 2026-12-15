r"""Writes layouts.json (where each floor piece sits on the big picture). No game art in it. See README "How the layout was found"."""
import json, numpy as np
import match
from PIL import Image
out=[]
TITLE={("tt32","teal"):"First station, teal (tt32)",("tt33","green"):"Green station (tt33)",("tt33","red"):"Red station (tt33)",("tt33","blue"):"Blue station (tt33)",("tt34","teal"):"Teal station, big (tt34)",("eh21","teal"):"The World That Never Was (eh21)"}
# measured seams of the 4x4 floors (tt34, eh21 and tt33 red agree): (row,col,dir) -> (overlap, perpendicular shift)
def solve4():
    H={(0,0):8,(0,1):4,(0,2):8,(1,0):8,(1,1):4,(1,2):8,(2,0):10,(2,1):8,(2,2):8,(3,0):8,(3,1):8,(3,2):8}
    V={(0,0):(8,0),(0,1):(8,0),(0,2):(8,0),(0,3):(8,0),(1,0):(8,0),(1,1):(8,-1),(1,2):(8,-2),(1,3):(8,0),(2,0):(8,0),(2,1):(8,1),(2,2):(8,0),(2,3):(8,0)}
    k=lambda r,c:r*4+c
    A=[];b=[]
    def eq(i,j,d,w=1):
        row=np.zeros(16);row[j]=w;row[i]=-w;A.append(row);b.append(d*w)
    for (r,c),o in H.items(): eq(k(r,c),k(r,c+1),1024-o)
    for (r,c),(o,s) in V.items(): eq(k(r,c),k(r+1,c),s)
    row=np.zeros(16);row[0]=1;A.append(row);b.append(0)
    x=np.linalg.lstsq(np.array(A),np.array(b),rcond=None)[0]
    xs=np.round(x).astype(int); xs-=xs.min()
    ys=[r*1016 for r in range(4) for _ in range(4)]
    return xs.reshape(4,4),np.array(ys).reshape(4,4)
for (m,n),g in match.G.items():
    N=len(g)
    if N==3: X=np.array([[c*1016 for c in range(3)] for r in range(3)]);Y=X.T
    else: X,Y=solve4(); print(X)
    pcs=[{"tex":int(g[r][c]),"x":int(X[r,c]),"y":int(Y[r,c]),"w":1024,"h":1024} for r in range(N) for c in range(N)]
    out.append({"id":f"{m}-{n}","map":m,"title":TITLE[(m,n)],"width":int(X.max())+1024,"height":int(Y.max())+1024,"pieces":pcs})
    # sanity picture
    im=Image.new("RGB",(int(X.max())+1024,int(Y.max())+1024))
    for p in pcs:
        t=Image.open(match.B+f"remastered/map/{m}.map/-{p['tex']}.dds").convert("RGB").resize((1024,1024),Image.BICUBIC)
        a=np.asarray(t).astype(int)
        # seam error against what is already there is checked by eye; crop 4 px so seams sit mid-overlap
        im.paste(t.crop((4 if p['x'] else 0,4 if p['y'] else 0,1024,1024)),(p['x']+(4 if p['x'] else 0),p['y']+(4 if p['y'] else 0)))
    import os; S=os.environ["SCR"]; im.resize((1000,1000),Image.LANCZOS).save(f"{S}/{m}-{n}.png")
    c=im.width//2; im.crop((c-500,c-500,c+500,c+500)).save(f"{S}/{m}-{n}-mid.png")
W=lambda m,t,ti,w,h:out.append({"id":f"{m}-window{t}","map":m,"title":ti,"width":w,"height":h,"pieces":[{"tex":t,"x":0,"y":0,"w":w,"h":h}]})
for m in("tt32","tt34","eh21"):
    W(m,1,f"Window strip ({m})",1024,512); W(m,2,f"Window arch ({m})",1024,1024)
for t,ti,h in((1,"Green window strip",512),(2,"Red window strip",512),(15,"Blue window strip",512),(41,"Green window arch",1024),(4,"Red window arch",1024),(3,"Blue window arch",1024)): W("tt33",t,ti+" (tt33)",1024,h)
W("tt33",5,"Glass path (tt33)",1024,1024)
json.dump(out,open("layouts.json","w",newline="\n"),indent=1)
