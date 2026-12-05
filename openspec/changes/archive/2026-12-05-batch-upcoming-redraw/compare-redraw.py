import json,runpy
from pathlib import Path
from sys import argv
trial=runpy.run_path(str(Path('openspec/changes/archive/2026-12-05-merge-calendar-upcoming/upcoming-window-probe.py')))['trial']
base, candidate, cli, out=map(Path,argv[1:])
with out.open('x',encoding='utf-8') as f:
    for count in (3,6000):
        for pair,order in enumerate(((base,candidate),(candidate,base)),1):
            for app in order:
                row=trial(app,cli,count,1,diagnostic=False)
                print(json.dumps(dict(pair=pair,variant='baseline' if app==base else 'candidate',size=count,**row)),file=f,flush=True)
