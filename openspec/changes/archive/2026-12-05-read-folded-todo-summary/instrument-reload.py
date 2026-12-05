from pathlib import Path
p=Path("src/DeskKit.App/TodoPanel.cs")
original=p.read_text(encoding="utf-8")
begin="    private void Reload(string? selection = null, bool revealSelected = false)\n    {\n"
end="        UpdateRowCommands();\n    }\n\n    private int SelectedTask()"
assert original.count(begin)==original.count(end)==1
original=original.replace(begin,begin+"""        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        long beforeTicks = System.Diagnostics.Stopwatch.GetTimestamp();
""")
original=original.replace(end,"""        UpdateRowCommands();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(beforeTicks).TotalMilliseconds;
        if (Environment.GetEnvironmentVariable("DESKKIT_TODO_FOLD_TIMINGS") is string log)
            File.AppendAllText(log, FormattableString.Invariant($"{allocated},{elapsed:F4}\\n"));
    }

    private int SelectedTask()""")
p.write_text(original,encoding="utf-8")
