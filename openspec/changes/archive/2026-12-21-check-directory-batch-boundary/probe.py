"""Run the published watch CLI in a new private directory for each pair."""
import csv
import json
from pathlib import Path
import queue
import subprocess
import sys
import tempfile
from threading import Thread
import time


def read(stream, messages):
    for line in stream:
        messages.put((time.perf_counter_ns(), json.loads(line)))


def run(cli, delay):
    with tempfile.TemporaryDirectory(prefix="DeskKit-batch-") as root:
        a, b = Path(root, "a"), Path(root, "b")
        with subprocess.Popen([cli, "--watch-directory", root], stdout=subprocess.PIPE,
                              creationflags=subprocess.CREATE_NO_WINDOW) as child:
            messages = queue.Queue()
            reader = Thread(target=read, args=(child.stdout, messages), daemon=True)
            reader.start()
            try:
                _, initial = messages.get(timeout=5)
                assert initial["type"] == "snapshot" and not initial["entries"]
                start = time.perf_counter_ns()
                a.mkdir()
                time.sleep(delay / 1000)
                b.mkdir()
                elapsed = time.perf_counter_ns() - start
                frames = []
                while True:
                    try:
                        tick, frame = messages.get(timeout=.25 if frames else 2)
                    except queue.Empty:
                        break
                    assert frame["type"] == "changed"
                    names = "".join(sorted(e["name"] for e in frame["entries"]))
                    frames.append((tick - start, names))
                assert frames and frames[-1][1] == "ab"
                split = elapsed < 100_000_000 and frames[0][1] == "a" and len(frames) > 1
                return delay, elapsed, len(frames), frames[0][0], frames[0][1], frames[-1][0], split
            finally:
                if child.poll() is None:
                    child.terminate()
                child.wait(timeout=5)
                reader.join(timeout=2)
                assert not reader.is_alive()


out = csv.writer(sys.stdout, lineterminator="\n")
out.writerow("delay_ms elapsed_ns batches first_ns first_names last_ns early_split".split())
for delay in [50, 150] + [98] * 40:
    out.writerow(run(sys.argv[1], delay))
    sys.stdout.flush()
