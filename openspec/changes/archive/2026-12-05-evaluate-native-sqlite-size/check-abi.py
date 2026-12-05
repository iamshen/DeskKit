import argparse
import ctypes
from pathlib import Path
import re
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("baseline", type=Path)
parser.add_argument("candidate", type=Path)
args = parser.parse_args()

def compile_info(path):
    dll = ctypes.CDLL(str(path.resolve()))
    dll.sqlite3_sourceid.restype = ctypes.c_char_p
    dll.sqlite3_compileoption_get.argtypes = (ctypes.c_int,)
    dll.sqlite3_compileoption_get.restype = ctypes.c_char_p
    options = set()
    for index in range(1024):
        option = dll.sqlite3_compileoption_get(index)
        if option is None:
            break
        options.add(option.decode())
    else:
        raise RuntimeError("SQLite compile option list was not terminated")
    return dll.sqlite3_sourceid(), options

def exports(path):
    report = subprocess.check_output(["dumpbin.exe", "/exports", path]).decode("ascii", errors="replace")
    return [(int(ordinal), name) for ordinal, name in re.findall(
        r"^\s+(\d+)\s+[A-F0-9]+\s+[A-F0-9]{8}\s+(\w+)\s*$", report, re.M)]

control_id, control_options = compile_info(args.baseline)
candidate_id, candidate_options = compile_info(args.candidate)
assert control_id == candidate_id
differences = control_options ^ candidate_options
assert all(option.startswith("COMPILER=") for option in differences), differences
control = exports(args.baseline)
assert len(control) == 371 and control == exports(args.candidate)
print("sourceid", control_id.decode())
print("compile option differences", sorted(differences))
print("export names and ordinal matches", len(control))
