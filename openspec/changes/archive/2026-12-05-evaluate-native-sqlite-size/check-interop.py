import argparse, ctypes as c, json, pathlib, sys
from collections import Counter
from struct import unpack_from

p = argparse.ArgumentParser()
p.add_argument("dll", type=pathlib.Path)
p.add_argument("db", type=pathlib.Path)
p.add_argument("operation", choices=("seed","reopen"))
p.add_argument("smoke", type=pathlib.Path)
args = p.parse_args()
sys.path.insert(0,str(args.smoke))
import working_set_pages as ws
dll = c.CDLL(str(args.dll.resolve()))
db = c.c_void_p()
assert dll.sqlite3_open(str(args.db).encode(),c.byref(db))==0
callback = c.CFUNCTYPE(c.c_int,c.c_void_p,c.c_int,c.POINTER(c.c_char_p),c.POINTER(c.c_char_p))
def execute(sql):
    rows = []
    @callback
    def read(_, n, values, columns):
        rows.append(tuple(values[i].decode() if values[i] is not None else None for i in range(n)))
        return 0
    error = c.c_char_p()
    result = dll.sqlite3_exec(db,sql.encode(),read,None,c.byref(error))
    assert result==0, (result,error.value)
    return rows
if args.operation=="seed":
    assert execute("PRAGMA journal_mode=WAL")==[("wal",)]
    execute("""BEGIN IMMEDIATE;
      CREATE TABLE notes(id INTEGER PRIMARY KEY, body TEXT);
      CREATE VIRTUAL TABLE search USING fts5(body,tokenize='trigram case_sensitive 1');
      CREATE VIRTUAL TABLE legacy USING fts4(body);
      CREATE VIRTUAL TABLE old_index USING rtree(id,x1,x2);
      CREATE TABLE reminders(note INTEGER REFERENCES notes(id), due INTEGER, delivered INTEGER);
      INSERT INTO notes VALUES(1,'prefix 漢字混 text');
      INSERT INTO search VALUES('prefix 漢字混 text');
      INSERT INTO legacy VALUES('legacy trigram');
      INSERT INTO old_index VALUES(1,2,6);
      INSERT INTO reminders VALUES(1,10,0);
      COMMIT;""")
else:
    assert execute("PRAGMA journal_mode")==[("wal",)]
    assert execute("PRAGMA integrity_check")==[("ok",)]
    assert execute("SELECT body FROM search WHERE search MATCH '漢字混'")==[("prefix 漢字混 text",)]
    assert execute("SELECT body FROM legacy WHERE legacy MATCH 'legacy'")==[("legacy trigram",)]
    assert execute("SELECT id FROM old_index WHERE x1<5 AND x2>5")==[("1",)]
    assert execute("SELECT body, due FROM notes JOIN reminders ON notes.id=reminders.note WHERE NOT delivered")==[("prefix 漢字混 text","10")]
    execute("BEGIN IMMEDIATE; UPDATE reminders SET delivered=1; ROLLBACK")
    assert execute("SELECT delivered FROM reminders")==[("0",)]
    execute("BEGIN IMMEDIATE; UPDATE reminders SET delivered=1; COMMIT")
    backup_db = c.c_void_p()
    assert dll.sqlite3_open(b":memory:",c.byref(backup_db))==0
    dll.sqlite3_backup_init.restype=c.c_void_p
    backup=c.c_void_p(dll.sqlite3_backup_init(backup_db,b"main",db,b"main"))
    assert backup.value and dll.sqlite3_backup_step(backup,-1)==101
    assert dll.sqlite3_backup_finish(backup)==0
    assert dll.sqlite3_close(backup_db)==0
for name in ("sqlite3_key","sqlite3_key_v2","sqlite3_rekey","sqlite3_rekey_v2"):
    assert getattr(dll,name)(db,None,None,0)==1
assert dll.sqlite3_close(db)==0
b=args.dll.read_bytes()
base=dll._handle
pe=unpack_from("<I",b,60)[0]
n=unpack_from("<H",b,pe+6)[0]
optional=unpack_from("<H",b,pe+20)[0]
size=unpack_from("<I",b,pe+24+56)[0]
sections={}
for i in range(n):
    start=pe+24+optional+i*40
    sec=b[start:start+8].rstrip(b"\0").decode()
    vsize,rva,flen,_=unpack_from("<IIII",b,start+8)
    sections[sec]=(rva,rva+max(vsize,flen))
items=(c.c_size_t*65536)()
assert ws.query_ws(-1,items,c.sizeof(items))
addresses=sorted((value>>12)*ws.PAGE_SIZE-base for value in items[1:items[0]+1]
                 if 0 <= (value>>12)*ws.PAGE_SIZE-base < size)
totals=Counter(next((k for k,(lo,hi) in sections.items() if lo<=a<hi),"headers") for a in addresses)
print(json.dumps(dict(dll=str(args.dll),operation=args.operation,resident_bytes=len(addresses)*ws.PAGE_SIZE,
                      section_pages=totals,rva=addresses)))
