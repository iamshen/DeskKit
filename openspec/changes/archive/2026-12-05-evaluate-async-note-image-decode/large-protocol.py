
"""Compare a large real image and a deliberately slow valid response with the previous direct WIC path."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import time
import zlib


def large_png(path, width, height):
    def chunk(tag, data):
        return struct.pack(">I",len(data)) + tag + data + struct.pack(">I",zlib.crc32(tag+data))
    row = b"\0" + bytes((46,80,193,0))*(width//3) + bytes((21,183,92,136))*(width//3) + bytes((224,86,45,255))*(width//3)
    z=zlib.compressobj(1)
    with path.open("xb") as out:
        out.write(b"\x89PNG\r\n\x1a\n")
        out.write(chunk(b"IHDR",struct.pack(">2I5B",width,height,8,6,0,0,0)))
        for _ in range(height):
            if part:=z.compress(row):
                out.write(chunk(b"IDAT",part))
        out.write(chunk(b"IDAT",z.flush()))
        out.write(chunk(b"IEND",b""))


def decode(app, source, flag, header_bytes, delay=0):
    env=dict(os.environ,DESKKIT_NOTE_DECODE_DELAY_MS=str(delay))
    start=time.perf_counter_ns()
    with subprocess.Popen([app,flag,source,"2048","2048"],stdin=subprocess.PIPE,stdout=subprocess.PIPE,
                        env=env,creationflags=subprocess.CREATE_NO_WINDOW) as process:
        result=process.stdout.read()
        assert process.wait(12)==0
    ms=(time.perf_counter_ns()-start)/1e6
    dims=struct.unpack_from("<ii",result)
    pixels=result[header_bytes:]
    assert len(pixels)==dims[0]*dims[1]*4 and {0,136,255}<=set(pixels[3::4])
    return dims,pixels,ms


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--direct",type=Path,required=True)
    parser.add_argument("--async-worker",type=Path,required=True)
    options=parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-large-decode-") as sample:
        source=Path(sample)/"大幅源图.png"
        large_png(source,9000,6000)
        original=source.read_bytes()
        base=decode(options.direct,source,"--diagnostic-note-image-worker",24)
        now=decode(options.async_worker,source,"--read-note-picture",8)
        slow=decode(options.async_worker,source,"--read-note-picture",8,2300)
        assert now[:2]==base[:2]==slow[:2] and slow[2]>2300 and original==source.read_bytes()
        print(f"source=9000x6000 ({len(original)} bytes) {sha256(original).hexdigest()}")
        print(f"scaled={now[0]} ({len(now[1])} bytes) {sha256(now[1]).hexdigest()}")
        print(f"whole process normal direct={base[2]:.3f} ms worker={now[2]:.3f} ms diagnostic delay 2300 ms={slow[2]:.3f} ms")


if __name__=="__main__":
    main()
