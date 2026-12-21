"""Build the release SQLite DLL in an isolated x64 MSVC staging directory."""
import ctypes as c
import hashlib
from io import BytesIO
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
from urllib.request import urlopen
from zipfile import ZipFile


HERE = Path(__file__).resolve().parent
SOURCE = "sqlite-amalgamation-3530400"
SOURCE_SHA256 = "1e71ddf93849c6a6ecf58b827c0692073d2dd7ee40196158068f7b29f422e87d"
PACKAGE_SHA256 = "6ad8e149f8ce3ed3716402b4b3a2268ebbdc7b64391b5fafed747e03bb1b9418"
OPTIONS = """DEFAULT_FOREIGN_KEYS=1 DQS=0 ENABLE_COLUMN_METADATA ENABLE_FTS3
ENABLE_FTS3_PARENTHESIS ENABLE_FTS4 ENABLE_FTS5 ENABLE_GEOPOLY ENABLE_MATH_FUNCTIONS
ENABLE_PREUPDATE_HOOK ENABLE_RTREE ENABLE_SESSION ENABLE_SNAPSHOT LIKE_DOESNT_MATCH_BLOBS""".split()


def extract_source():
    offline = os.environ.get("DESKKIT_SQLITE_SOURCE")
    if offline:
        data = Path(offline).read_bytes()
    else:
        with urlopen(f"https://sqlite.org/2026/{SOURCE}.zip", timeout=60) as response:
            data = response.read()
    if hashlib.sha256(data).hexdigest() != SOURCE_SHA256:
        raise ValueError("SQLite source archive checksum mismatch")
    with ZipFile(BytesIO(data)) as archive:
        for name in ("sqlite3.c", "sqlite3.h"):
            Path(name).write_bytes(archive.read(f"{SOURCE}/{name}"))


def exports(path):
    report = subprocess.check_output(["dumpbin", "/exports", path])
    return re.findall(rb"^\s+(\d+)\s+[A-F0-9]+\s+[A-F0-9]{8}\s+(\w+)\s*$", report, re.M)


def identity(dll):
    dll.sqlite3_sourceid.restype = c.c_char_p
    dll.sqlite3_compileoption_get.restype = c.c_char_p
    options = set()
    for i in range(1024):
        value = dll.sqlite3_compileoption_get(i)
        if value is None:
            return dll.sqlite3_sourceid(), options
        if not value.startswith(b"COMPILER="):
            options.add(value)
    raise ValueError("Invalid SQLite option list")


def resources(dll):
    # Preserve the pinned package's version and process manifest.
    api = c.WinDLL("kernel32", use_last_error=True)
    api.FindResourceW.restype = api.LoadResource.restype = api.LockResource.restype = c.c_void_p
    module = c.c_void_p(dll._handle)
    result = bytearray()
    for kind, name in ((0, 0), (16, 1), (24, 2)):
        data = b""
        if kind:
            item = c.c_void_p(api.FindResourceW(module, c.c_void_p(name), c.c_void_p(kind)))
            length = api.SizeofResource(module, item)
            address = api.LockResource(c.c_void_p(api.LoadResource(module, item)))
            if not address or length <= 0:
                raise c.WinError(c.get_last_error())
            data = c.string_at(address, length)
        result.extend(struct.pack("<IIHHHHIHHII", len(data), 32, 65535, kind, 65535, name,
                                  0, 0x30 if kind else 0, 1033 if kind else 0, 0, 0))
        result.extend(data + bytes(-len(data) % 4))
    return result


def build(package, work):
    if hashlib.sha256(package.read_bytes()).hexdigest() != PACKAGE_SHA256:
        raise ValueError("SQLite package changed. Review source, resources and build flags before release.")
    work.mkdir()
    os.chdir(work)
    extract_source()
    original = c.CDLL(str(package))
    symbols = exports(package)
    if len(symbols) != 371:
        raise ValueError("Unexpected SQLite exports")
    Path("sqlite.def").write_bytes(b"LIBRARY e_sqlite3\nEXPORTS\n" + b"".join(
        b"    " + name + b" @" + ordinal + b"\n" for ordinal, name in symbols))
    Path("package.res").write_bytes(resources(original))

    trainer = work / "trainer"
    subprocess.run(["dotnet", "publish", HERE / "Train.cs", "-c", "Release", "-r", "win-x64",
                    "--no-self-contained", "-o", trainer], check=True, cwd=HERE)
    shutil.copyfile(Path(os.environ["VCToolsInstallDir"]) / "bin/Hostx64/x64/pgort140.dll", trainer / "pgort140.dll")
    command = ["cl", "/nologo", "/LD", "/GL", "/MT", "/O1", "/guard:cf", "/GS", "/DNDEBUG",
               *("/DSQLITE_" + option for option in OPTIONS), "sqlite3.c", HERE / "compat.c", "/I.",
               "package.res", "/link", "/MANIFEST:NO", "/guard:cf", "/DEF:sqlite.def", "/LTCG",
               "/OUT:trainer/e_sqlite3.dll", "/PGD:trainer/sqlite.pgd"]
    subprocess.run([*command, "/GENPROFILE"], check=True)
    subprocess.run([trainer / "Train.exe"], cwd=trainer, check=True)
    if not any(trainer.glob("*.pgc")):
        raise RuntimeError("SQLite training counters missing")
    subprocess.run([*command, "/USEPROFILE"], check=True)
    result = work / "e_sqlite3.dll"
    shutil.copyfile(trainer / result.name, result)
    candidate = c.CDLL(str(result))
    if exports(result) != symbols or identity(candidate) != identity(original) or resources(candidate) != resources(original):
        raise ValueError("SQLite binary compatibility check failed")
    deps = subprocess.check_output(["dumpbin", "/dependents", result])
    if b"pgort" in deps.lower():
        raise ValueError("Training dependency in release DLL")
    subprocess.run([trainer / "Train.exe"], cwd=trainer, check=True)


if __name__ == "__main__":
    build(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
