"""Compare category ink bounds in isolated fence previews."""
import json, struct, sys, tempfile, time, zlib
from importlib import import_module
from pathlib import Path

rules = import_module("rules-policy")
header = import_module("fence-header-actions")
output = Path(sys.argv[2])

def chunk(tag, data):
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))

def inspect(process, tray):
    hwnd = rules.wait_for(lambda: rules.windows(process.pid).get(("DeskKit.DesktopFence", "桌面")))
    time.sleep(.6)
    w, h, data = header.pixels(hwnd)
    scale = header.get_dpi(hwnd) / 96
    rows = []
    ink = []
    for y in range(round(76 * scale)):
        row = data[y*w*4:(y+1)*w*4]
        rows.append(b"\0" + b"".join(row[x:x+3][::-1] for x in range(0,len(row),4)))
        if round(32*scale) <= y < round(58*scale) and max(row[2::4]) >= 190:
            ink.append(y)
    image = chunk(b"IHDR",struct.pack(">IIBBBBB",w,len(rows),8,2,0,0,0))
    image += chunk(b"IDAT",zlib.compress(b"".join(rows))) + chunk(b"IEND",b"")
    (output / f"{width}.png").write_bytes(b"\x89PNG\r\n\x1a\n" + image)
    assert ink
    gaps = min(ink)-round(32*scale), round(58*scale)-1-max(ink)
    print(width, scale, gaps, flush=True)
    if "--baseline" not in sys.argv:
        assert min(gaps) >= 4*scale and abs(gaps[0]-gaps[1]) <= 4*scale, gaps

for width in (280, 360):
    with tempfile.TemporaryDirectory() as temp:
        profile = Path(temp)
        desktop = profile / "desktop"
        desktop.mkdir()
        fence = dict(id="desk",title="桌面",rect=dict(x=20,y=50,width=width,height=260),tabs=[])
        layout = dict(version=2,theme=dict(mode="dark",global_opacity=1),
                      displays=[dict(device_id="fixture",resolution=dict(width=1920,height=1080),fences=[fence])])
        (profile/"layout.json").write_text(json.dumps(layout), encoding="utf-8")
        rules.run(profile, desktop, inspect)
