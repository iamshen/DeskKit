from pathlib import Path
from struct import pack
import argparse

from importlib.util import module_from_spec, spec_from_file_location

p = argparse.ArgumentParser()
p.add_argument("base_dll", type=Path)
p.add_argument("output", type=Path)
args = p.parse_args()

spec = spec_from_file_location("sqlite_resources", Path(__file__).with_name("check-resources.py"))
reader = module_from_spec(spec)
spec.loader.exec_module(reader)

def entry(resource_type, name, language, data):
    header = pack("<IIHHHHIHHII", len(data), 32, 65535, resource_type, 65535, name,
                  0, 0x30 if data else 0, language, 0, 0)
    return header + data + bytes(-len(data) % 4)

encoded = entry(0, 0, 0, b"")
for (kind, name, language), (codepage, payload) in reader.resources(args.base_dll).items():
    assert codepage == 0
    encoded += entry(kind, name, language, payload)
args.output.write_bytes(encoded)
