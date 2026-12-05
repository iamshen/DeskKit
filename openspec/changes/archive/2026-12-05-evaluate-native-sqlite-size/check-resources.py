import sys,struct
from pathlib import Path
def resources(p):
 b=p.read_bytes()
 u=lambda f,o:struct.unpack_from(f,b,o)
 pe=u("<I",60)[0]; n=u("<H",pe+6)[0]; opt=u("<H",pe+20)[0]
 for i in range(n):
  o=pe+24+opt+40*i
  if b[o:o+8].startswith(b".rsrc"): _,rva,_,base=u("<IIII",o+8); break
 out={}
 def visit(o,ids=()):
  for i in range(sum(u("<HH",base+o+12))):
   k,v=u("<II",base+o+16+8*i)
   if v>>31:visit(v&0x7fffffff,(*ids,k))
   else:
    off,size,cp,_=u("<IIII",base+v)
    out[(*ids,k)]=cp,b[base+off-rva:base+off-rva+size]
 visit(0)
 return out
if __name__ == '__main__':
    root=Path(sys.argv[1])
    original=resources(root/"nuget"/"e_sqlite3.dll")
    for variant in ("resourced-o1","resourced-o2"):
     assert resources(root/variant/"e_sqlite3.dll")==original
    print("Exact resource directory keys, code pages and payloads",list(original))
