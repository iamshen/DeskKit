"""Use a real SQLite query error during a queued date change."""
from contextlib import closing
import argparse
from datetime import date,timedelta
import json
import sqlite3
from pathlib import Path
import subprocess
import tempfile
import time
from importlib import import_module
from calendar_window import child,is_window,owned,send,text

shared=import_module("calendar-phase")
host=shared.host

def command(panel,day):
    index=next(i for i in range(100,142) if text(child(panel,i)).startswith(day.isoformat()))
    assert host.post(panel,0x111,index,0)

def trial(app,cli,work):
    shared.harness["seed"](work,cli,6000)
    busy=date.today()+timedelta(days=2)
    quiet=busy-timedelta(days=1)
    with subprocess.Popen([app,"--preview-calendar",work]) as proc:
        try:
            tray=owned(proc,"DeskKit.Tray")
            calendar=host.show_panel(proc,tray,10,"桌面月历")
            daily=child(calendar,6)
            caption=child(calendar,5)
            command(calendar,busy)
            host.wait_for(lambda:"更新" in text(caption),"No active daily task to interrupt")
            with closing(sqlite3.connect(work/"deskkit.db")) as db,db:
                db.execute("ALTER TABLE calendar_events RENAME TO fixture_backup")
                db.execute("CREATE TABLE calendar_events(probe INTEGER)")
            command(calendar,quiet)
            error=owned(proc,"#32770","月历操作失败",descendants=True)
            time.sleep(.2) # The modal pumps the same timer that previously repopulated stale rows.
            observed=dict(title=text(caption),rows=send(daily,0x18B,0,0))
            if observed["rows"]:
                observed["old_entry_length"]=send(daily,0x18A,0,0)
            with closing(sqlite3.connect(work/"deskkit.db")) as db,db:
                db.execute("DROP TABLE calendar_events")
                db.execute("ALTER TABLE fixture_backup RENAME TO calendar_events")
            assert host.post(error,0x10,0,0)
            host.wait_for(lambda:not is_window(error),"Could not dismiss query error dialog")
            command(calendar,busy)
            host.wait_for(lambda:send(daily,0x18B,0,0)==6001 and "更新" not in text(caption),
                "Correct date did not reload after restoring SQLite")
            final=dict(**observed,recovered_rows=send(daily,0x18B,0,0),
                expected_empty_title=f"{quiet.month}月{quiet.day}日日程")
            assert host.post(tray,0x111,2,0) and proc.wait(5)==0
            return final
        finally:
            if proc.poll() is None:
                proc.kill()
                proc.wait()
def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--before",type=Path,required=True)
    p.add_argument("--after",type=Path,required=True)
    p.add_argument("--cli",type=Path,required=True)
    p.add_argument("--out",type=Path,required=True)
    a=p.parse_args()
    with tempfile.TemporaryDirectory(prefix="DeskKit-calendar-day-error-") as work:
        root=Path(work)
        result={}
        for mode,app in (("before",a.before),("after",a.after)):
            folder=root/mode
            folder.mkdir()
            result[mode]=trial(app,a.cli,folder)
        assert result["before"]["rows"]>0 and result["before"]["recovered_rows"]==6001,result
        assert result["after"]["rows"]==0 and result["after"]["recovered_rows"]==6001,result
        assert result["after"]["title"]==result["after"]["expected_empty_title"],result
        a.out.write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        print("PASS: query error dialog, zero stale rows and successful reload")
if __name__=="__main__":
    main()
