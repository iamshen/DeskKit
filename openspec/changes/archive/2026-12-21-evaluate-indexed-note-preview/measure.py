"""Read native WIC replies, verify lossless packing and bound maximum resident savings."""
from hashlib import sha256
from importlib import import_module
from pathlib import Path
import csv
import os
import struct
import subprocess
import sys
import zlib

sys.path.insert(0, str(Path('tests/smoke').resolve()))
fixture_png = import_module('installed-image-note-performance').fixture_png
exe, folder = map(Path, sys.argv[1:])

def png(name, width, height, pixel):
    def chunk(tag, data):
        return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))
    pixels = b''.join(b'\0'+b''.join(pixel(x,y) for x in range(width)) for y in range(height))
    path = folder/(name+'.png')
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',width,height,8,6,0,0,0))+
                     chunk(b'IDAT',zlib.compress(pixels))+chunk(b'IEND',b''))
    return path

def measure(name, path, maxw, maxh):
    digest = sha256(path.read_bytes()).hexdigest()
    with subprocess.Popen([exe,'--read-note-picture',path.resolve(),str(maxw),str(maxh)],
                          stdin=subprocess.PIPE,stdout=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW) as proc:
        reply = proc.stdout.read()
        assert proc.wait(8)==0 and digest==sha256(path.read_bytes()).hexdigest()
    width,height=struct.unpack_from('<ii',reply)
    data=memoryview(reply)[8:].cast('I')
    assert len(data)==width*height
    (folder/f"{name}-{maxw}-{maxh}.raw").write_bytes(reply)
    palette=dict.fromkeys(data)
    rgb=len({v&0xffffff for v in palette})
    stride=(width+3)&~3
    size=width*height*4
    packed=stride*height+1024
    if len(palette)<=256:
        indices={value:i for i,value in enumerate(palette)}
        rows=bytearray(stride*height)
        for y in range(height):
            rows[y*stride:y*stride+width]=bytes(indices[v] for v in data[y*width:(y+1)*width])
        colors=list(palette)
        assert all(colors[rows[y*stride+x]]==data[y*width+x] for y in range(height) for x in range(width))
    saved=max(0,size-packed) if len(palette)<=256 else 0
    out.writerow([name,maxw,maxh,width,height,len(palette),rgb,size,packed,saved,digest])

out=csv.writer(sys.stdout,lineterminator='\n')
out.writerow('sample maxw maxh width height bgra rgb raw indexed saved sha256'.split())
(folder/'fixture.png').write_bytes(fixture_png())
sources={name:folder/(name+'.png') for name in ('fixture','text','dashboard')}
sources['menu']=next(Path('openspec/changes/archive').glob('*/explorer-menu.png'))
sources['solid']=Path(os.environ['WINDIR'])/'Web/Screen/img105.jpg'
sources['photo']=Path(os.environ['WINDIR'])/'Web/Screen/img100.jpg'
sources['gradient']=png('gradient',960,540,lambda x,y:bytes((x//4,y//3,(x+y)//6,255)))
sources['alpha']=png('alpha',512,256,lambda x,y:bytes((32,85,185,y)))
for name,path in sources.items():
    for bounds in [(280,68),(280,117),(560,136),(800,600)]:
        measure(name,path,*bounds)
for w,h,n in [(1,1,1),(3,31,2),(119,68,255),(120,68,256),(121,68,257),(2048,1,256),(1,2048,256),(2048,2048,2)]:
    path=png('boundary',w,h,lambda x,y:struct.pack('<I',0xff000000+((x+w*y)%n)))
    measure('limit-'+str(n),path,w,h)
