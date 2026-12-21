import json
import sys
from pathlib import Path
p=Path(sys.argv[1])
if not p.exists():
    sys.exit()
phases=("first_idle","combined_visible","after_native_shell_menu")
for line in p.read_text(encoding="utf-8-sig").splitlines():
    r=json.loads(line)
    print(r["pair"],r["variant"],r["usable_observed_ms"],r["exit"],r["recovery_observed_ms"],bool(r["native_shell_menu"]),r.get("updated_desktop_menu"))
    for name in phases:
        x=r["page_samples"][name]
        print(name,x["working_set"], {who:[x[who]["images"].get(k,0) for k in ("shell32.dll","windows.storage.dll")]
                                      for who in ("host","guard")})
