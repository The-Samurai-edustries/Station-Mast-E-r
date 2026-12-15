r"""Reads a KH2 .map's MAP model: for every mesh, the texture index + triangles (position, uv). Used only to derive layouts."""
import struct
def bar(d):
    n=struct.unpack_from("<I",d,4)[0]
    for i in range(n):
        o=16+i*16
        yield struct.unpack_from("<I",d,o)[0], d[o+4:o+8].rstrip(b"\0").decode("latin1"), *struct.unpack_from("<II",d,o+8)
def meshes(path):
    d=open(path,"rb").read()
    for t,name,off,size in bar(d):
        if t==4 and name=="MAP": m=d[off:off+size]; break
    n=struct.unpack_from("<H",m,0xA0)[0]
    for i in range(n):
        vo,tex=struct.unpack_from("<Ii",m,0xB0+16*i)
        if vo==0: continue
        yield i,tex,chain(m,0x90+vo)
def chain(m,o):
    """VIF packets live inside DMA tags (id 1=cnt, 3=ref...). Yields one dict per VU batch."""
    tris=[]
    # packet data start right at o; the DMA tag list that refers to it sits after. Parse as a raw VIF stream until END.
    mem={}
    def flush():
        if 'pos' not in mem or 'uv' not in mem: return
        hist=[]
        for (u,v),ix,fl in zip(mem['uv'],mem['idx'],mem['flg']):
            hist.append((mem['pos'][ix],(u,v)))
            if len(hist)>=3 and fl&0x20 or len(hist)>=3 and fl==0:
                tris.append(tuple(hist[-3:]))
    while o+4<=len(m):
        imm,num,cmd=struct.unpack_from("<HBB",m,o); o+=4
        c=cmd&0x7f
        if c==0 or c in(1,2,3,4,5,6,7,0x10,0x11,0x13): continue
        if c==0x20: mask=struct.unpack_from("<I",m,o)[0]; o+=4; continue
        if c in(0x30,0x31): o+=16; continue
        if c in(0x14,0x15,0x17): flush(); mem={}; break_=False; 
        if c in(0x14,0x15,0x17):
            # end of this batch; the next batch begins at next qword with an unpack or a DMA tag
            o=(o+15)&~15
            return tris,o
        if (c&0x60)==0x60:
            vn=(c>>2)&3; vl=c&3
            size=[[4,2,1,0],[8,4,2,0],[12,6,3,0],[16,8,4,2]][vn][vl]*(num or 256)
            size=(size+3)&~3
            k=num or 256
            raw=m[o:o+size]; o+=size
            if c==0x65: mem['uv']=[(a/4096,b/4096) for a,b in struct.iter_unpack("<hh",raw)]
            elif c in(0x72,0x62) :
                key='idx' if mask==0xcfcfcfcf else 'flg'
                mem[key]=list(raw[:k])
            elif c==0x78: mem['pos']=list(struct.iter_unpack("<fff",raw))
            continue
        raise ValueError(f"vif {cmd:02x} at {o-4:x}")
    return tris,o
if __name__=="__main__":
    import sys
    from collections import defaultdict
    for m in sys.argv[1:]:
        by=defaultdict(list); nflag=0
        import os
        base=os.environ.get("KH2_EXTRACT","kh2-extract")   # your own extracted KH2 files (OpenKH extract)
        for i,t,(tr,o) in meshes(os.path.join(base,"original","map",f"{m}.map")): by[t]+=tr
        print(m)
        for t,tr in sorted(by.items()):
            P=[p for q in tr for p,_ in q]; U=[u for q in tr for _,u in q]
            if not P: print(t,"EMPTY"); continue
            f=lambda a,k:(round(min(x[k] for x in a),3),round(max(x[k] for x in a),3))
            print(t,len(tr),"x",f(P,0),"y",f(P,1),"z",f(P,2),"u",f(U,0),"v",f(U,1))
