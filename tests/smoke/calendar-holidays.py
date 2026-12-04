"""Check both published annual schedules against date names in the AOT calendar."""
from datetime import date, timedelta
import subprocess
import tempfile

from calendar_window import child, count_cell_color, owned, publish, root, send, text

exe = root / "DeskKit.App" / publish / "DeskKit.exe"
rest = set()
for start, days in [("20260101",3), ("20260215",9), ("20260404",3), ("20260501",5),
                    ("20260619",3), ("20260925",3), ("20261001",7), ("20270101",3),
                    ("20270205",9), ("20270403",3), ("20270501",5), ("20270609",1),
                    ("20270915",1), ("20271001",7)]:
    rest.update(date.fromisoformat(start) + timedelta(days=i) for i in range(days))
term_names = "小寒 大寒 立春 雨水 惊蛰 春分 清明 谷雨 立夏 小满 芒种 夏至 小暑 大暑 立秋 处暑 白露 秋分 寒露 霜降 立冬 小雪 大雪 冬至".split()
terms = {}
for year, days in [(2026, [5,20,4,18,5,20,5,20,5,21,5,21,7,23,7,23,7,23,8,23,7,22,7,22]),
                   (2027, [5,20,4,19,6,21,5,20,6,21,6,21,7,23,8,23,8,23,8,23,7,22,7,22])]:
    terms.update((date(year, i // 2 + 1, d), term_names[i]) for i, d in enumerate(days))
work = {date.fromisoformat(d) for d in "20260104 20260214 20260228 20260509 20260920 20261010 20270131 20270214 20270508 20270926 20271009".split()}
with tempfile.TemporaryDirectory(prefix="DeskKit-holidays-") as data:
    proc = subprocess.Popen([exe, "--preview-calendar", data])
    try:
        tray = owned(proc, "DeskKit.Tray")
        send(tray, 0x111, 10, 0)
        panel = owned(proc, "#32770", "桌面月历")
        moves = (date.today().year - 2026) * 12 + date.today().month - 1
        for _ in range(abs(moves)):
            send(child(panel, 1 if moves > 0 else 2), 0xf5, 0, 0)
        seen = set()
        for month in range(24):
            for i in range(100, 142):
                button = child(panel, i)
                name = text(button)
                day = date.fromisoformat(name[:10])
                if day.year != 2026 + month // 12 or day.month != month % 12 + 1:
                    continue
                assert ("放假休息" in name) == (day in rest), name
                assert ("调休上班" in name) == (day in work), name
                if day in (date(2026, 10, 1), date(2026, 10, 10)):
                    predicate = (lambda r,g,b: g - r > 60 and g > b) if day in rest else (lambda r,g,b: r - g > 60 and r - b > 60)
                    pixels = count_cell_color(button, predicate)
                    assert pixels > 4, (day, pixels)
                    print(day, "semantic-color pixels:", pixels)
                matched_terms = set(name.split()).intersection(term_names)
                assert matched_terms == ({terms[day]} if day in terms else set()), name
                seen.add(day)
            send(child(panel, 2), 0xf5, 0, 0)
        assert len(seen) == 730
        send(tray, 0x111, 2, 0)
        assert proc.wait(timeout=5) == 0
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait()
print("PASS: 730 dates,", len(rest), "holiday dates,", len(work), "adjusted working dates")
