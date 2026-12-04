"""Compare literal substring queries using the shipped SQLite on a generated file index."""
import ctypes as c
import json
from pathlib import Path
import sys
import tempfile
from time import perf_counter_ns

dll = c.CDLL(str(Path(sys.argv[1]).resolve()))
callback = c.CFUNCTYPE(c.c_int, c.c_void_p, c.c_int, c.POINTER(c.c_char_p), c.POINTER(c.c_char_p))
dll.sqlite3_open.argtypes = [c.c_char_p, c.POINTER(c.c_void_p)]
dll.sqlite3_exec.argtypes = [c.c_void_p, c.c_char_p, callback, c.c_void_p, c.c_void_p]
dll.sqlite3_errmsg.argtypes = [c.c_void_p]
dll.sqlite3_errmsg.restype = c.c_char_p
dll.sqlite3_close.argtypes = [c.c_void_p]
db = c.c_void_p()


def sql(statement):
    rows = []
    @callback
    def collect(_, count, values, names):
        rows.append(values[0].decode())
        return 0
    if dll.sqlite3_exec(db, statement.encode(), collect, None, None):
        raise RuntimeError(dll.sqlite3_errmsg(db).decode())
    return rows


with tempfile.TemporaryDirectory() as folder:
    assert dll.sqlite3_open(str(Path(folder)/"index.db").encode(), c.byref(db)) == 0
    try:
        source = next(p for p in Path(__file__).resolve().parents if (p / "src").is_dir())
        code = (source / "src/DeskKit.Search/LocalFileIndex.cs").read_text(encoding="utf-8")
        schema = code.split('private const string Schema = """', 1)[1].split('"""', 1)[0]
        sql(schema)
        sql("""WITH RECURSIVE digits(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM digits WHERE i<100000)
            INSERT INTO indexed_files(file_path,file_name,extension,is_directory)
            SELECT '/fixture/'||i, CASE WHEN i%97=0 THEN '甲目录'
                WHEN i%109=0 THEN '报告.TXT' ELSE printf('DATA-%06d.PDF',i) END,
                CASE WHEN i%97=0 THEN '' WHEN i%109=0 THEN '.TXT' ELSE '.PDF' END,i%97=0 FROM digits""")
        for term in ("甲", "报告", "PD", "无匹", "%", "A"):
            expected = None
            for pair in range(4):
                for table in (("search_index", "indexed_files") if pair % 2 == 0 else ("indexed_files", "search_index")):
                    query = f"""SELECT file_path FROM {table}
                        WHERE instr(file_name,'{term}')>0 OR instr(extension,'{term}')>0
                        ORDER BY file_name,file_path LIMIT 12"""
                    start = perf_counter_ns()
                    rows = sql(query)
                    elapsed = (perf_counter_ns()-start)/1e6
                    if expected is None:
                        expected = rows
                    assert rows == expected
                    if pair:
                        print(json.dumps(dict(term=term, pair=pair, source=table, hits=len(rows),
                                              ms=round(elapsed, 3)),ensure_ascii=False))
    finally:
        assert dll.sqlite3_close(db) == 0
