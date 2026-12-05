import argparse
from hashlib import sha256
import json
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
p=argparse.ArgumentParser()
p.add_argument("base_zip",type=Path)
p.add_argument("candidate_dll",type=Path)
p.add_argument("candidate_zip",type=Path)
args=p.parse_args()
with ZipFile(args.base_zip) as original, ZipFile(args.candidate_zip,"x",ZIP_DEFLATED,compresslevel=9) as candidate:
    assert not original.testzip()
    for entry in original.namelist():
        data=args.candidate_dll.read_bytes() if entry=="e_sqlite3.dll" else original.read(entry)
        candidate.writestr(entry,data)
with ZipFile(args.base_zip) as original, ZipFile(args.candidate_zip) as candidate:
    assert original.namelist()==candidate.namelist()
    assert {n for n in candidate.namelist() if original.read(n)!=candidate.read(n)}=={"e_sqlite3.dll"}
    assert not candidate.testzip()
