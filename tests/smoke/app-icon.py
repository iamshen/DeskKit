"""Read the published PE as data, without launching or registering DeskKit."""
import ctypes as c
from pathlib import Path
import struct
import sys

kernel = c.WinDLL("kernel32", use_last_error=True)
kernel.LoadLibraryExW.restype = c.c_void_p
for symbol in ("FindResourceW", "LoadResource", "LockResource"):
    getattr(kernel, symbol).restype = c.c_void_p

def resource(kind, index):
    ref = c.c_void_p(kernel.FindResourceW(module, index, kind))
    assert ref.value, (kind, index)
    count = kernel.SizeofResource(module, ref)
    block = c.c_void_p(kernel.LoadResource(module, ref))
    data = kernel.LockResource(block)
    assert data and count
    return c.string_at(data, count)

original = Path("src/DeskKit.App/Assets/DeskKit.ico").read_bytes()
module = c.c_void_p(kernel.LoadLibraryExW(str(Path(sys.argv[1]).resolve()), None, 2))
assert module.value
try:
    group = resource(14, 32512)
    assert group[:6] == original[:6]
    for i, size in enumerate((16,20,24,32,40,48,64,96,128,256)):
        width, height, _, _, _, depth, length, offset = struct.unpack_from("<BBBBHHII", original, 6+i*16)
        assert (width or 256) == (height or 256) == size and depth == 32
        index, = struct.unpack_from("<H", group, 6+i*14+12)
        frame = resource(3, index)
        assert frame == original[offset:offset+length]
        if size <= 64:
            assert struct.unpack_from("<III", frame) == (40,size,2*size)
        else:
            assert frame.startswith(b"\x89PNG")
    print("PASS: native application group 32512 matches all ten DeskKit icon frames")
finally:
    kernel.FreeLibrary(module)
