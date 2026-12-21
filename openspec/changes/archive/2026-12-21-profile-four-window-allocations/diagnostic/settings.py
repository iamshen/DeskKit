import csv, sys, collections
from pathlib import Path
for f in sorted(Path(sys.argv[1]).glob("*.csv")):
    previous={}
    count=collections.Counter()
    for row in csv.DictReader(f.open()):
        thread=int(row["thread"])
        local=int(row["local"])
        name=row["name"]
        if name=="settingsRead+":
            previous[thread]=local
        elif name=="settingsRead-":
            count[local-previous.pop(thread)]+=1
        if name=="fourIdle":
            print(f.stem,count,sum(k*v for k,v in count.items()),row["total"],row["gen0"])
            break
