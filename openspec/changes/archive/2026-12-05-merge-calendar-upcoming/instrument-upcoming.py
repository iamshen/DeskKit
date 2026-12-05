"""Temporarily instrument RefreshUpcoming in a disposable source tree."""
from pathlib import Path

panel = Path("src/DeskKit.App/CalendarPanel.Upcoming.cs")
source = panel.read_text(encoding="utf-8")
signature = "    private void RefreshUpcoming()\n    {\n"
head, separator, body_and_tail = source.partition(signature)
assert separator
body, separator, tail = body_and_tail.partition("\n    }\n\n    private static ")
assert separator

start = """        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        long beforeTicks = System.Diagnostics.Stopwatch.GetTimestamp();
"""
stop = """
        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(beforeTicks).TotalMilliseconds;
        if (Environment.GetEnvironmentVariable("DESKKIT_UPCOMING_TIMINGS") is string log)
            File.AppendAllText(log, FormattableString.Invariant($"{allocated},{elapsed:F4}\\n"));"""
panel.write_text(head + signature + start + body + stop + separator + tail, encoding="utf-8")
