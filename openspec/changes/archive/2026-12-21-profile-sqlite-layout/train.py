"""Collect MSVC counters on a real four-window run in a disposable portable profile."""
from pathlib import Path
from importlib import import_module
import sys, shutil, json

root=Path(sys.argv[1])
sys.path.insert(0,sys.argv[2])
mounted=import_module('mounted-host-performance')
assert mounted.probe['set_dpi'](mounted.w.HANDLE(-4))
app=root/'nuget/DeskKit.exe'
cli=app.with_name('deskkit-cli.exe')
with mounted.fixture(app,cli) as (home,files):
    for name in ('pgort140.dll','e_sqlite3.dll'):
        shutil.copyfile(root/'o2'/name,home/name)
    result=mounted.measure(home,files,cli,3,terminate=False)
    (root/'training.json').write_text(json.dumps(result),encoding='utf8')
    for src in home.glob('*.pgc'):
        shutil.copyfile(src,root/'o2'/src.name)
assert list((root/'o2').glob('*.pgc'))
