"""Exercise the production worker with both endpoints owned by this test process."""
import hashlib
import runpy
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

png = runpy.run_path('openspec/changes/archive/2026-12-05-evaluate-async-note-image-decode/large-protocol.py')['large_png']
with tempfile.TemporaryDirectory() as folder:
    image = Path(folder)/'图片 源.png'
    png(image, 600, 400)
    for action in ['disconnect', 'read', 'broken-output', 'read']:
        with subprocess.Popen([sys.argv[1], '--read-note-picture', image, '120', '80'],
                              creationflags=subprocess.CREATE_NO_WINDOW,
                              stdin=subprocess.PIPE, stdout=subprocess.PIPE) as child:
            width, height = struct.unpack('<ii', child.stdout.read(8))
            assert (width, height) == (120, 80)
            if action == 'disconnect':
                child.stdin.close()
                assert child.wait(5) == 1
            elif action == 'broken-output':
                child.stdout.close()
                assert child.wait(5) in (0,1)
            else:
                data = child.stdout.read()
                assert child.wait(5) == 0 and len(data) == width * height * 4
                print(hashlib.sha256(data).hexdigest())
            print(action, child.returncode)
