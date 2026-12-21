import csv
import subprocess
from pathlib import Path

app = Path(__file__).parent / "pub" / "Launch.exe"
with open(Path(__file__).parent / "results.csv", "w", newline="") as output:
    writer = csv.writer(output)
    writer.writerow(["console", "idle_children", "pipes", "encoding", "variables", "iteration", "launch_bytes", "handles"])
    for count in (0, 24):
        running = []
        try:
            for _ in range(count):
                running.append(subprocess.Popen([app, "wait"], stdin=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW))
            for extra in (0, 96):
                for mode in ("00", "10", "01", "11"):
                    encodings = ["default"]
                    if mode != "00":
                        encodings.extend(["utf8", "latin"])
                    if mode == "11":
                        encodings.extend(["input", "output"])
                    for encoding in encodings:
                        for launch,flags in (("attached",0), ("detached",subprocess.DETACHED_PROCESS),
                                             ("hidden",subprocess.CREATE_NO_WINDOW)):
                            rows = subprocess.check_output([app, mode, encoding, str(extra), "8"],
                                                           text=True, creationflags=flags)
                            for row in csv.reader(rows.splitlines()):
                                writer.writerow([launch, count, *row])
                        output.flush()
            assert all(child.poll() is None for child in running)
        finally:
            for child in running:
                child.stdin.close()
                assert child.wait(5) == 0
