from pathlib import Path
p=Path("src/DeskKit.App/TrayIcon.Reminders.cs")
s=p.read_text(encoding="utf-8")
old="        _ = Task.Run(() =>\n        {\n            try"
assert old in s
s=s.replace(old,"        _ = Task.Run(() =>\n        {\n            long allocation = GC.GetAllocatedBytesForCurrentThread();\n            long start = System.Diagnostics.Stopwatch.GetTimestamp();\n            try",1)
old="            finally { Volatile.Write(ref checkingReminders, 0); }"
new="""            finally
            {
                long bytes = GC.GetAllocatedBytesForCurrentThread() - allocation;
                long end = System.Diagnostics.Stopwatch.GetTimestamp();
                Console.WriteLine($"reminder_poll bytes={bytes} elapsed_us={System.Diagnostics.Stopwatch.GetElapsedTime(start, end).TotalMicroseconds:F1}");
                Volatile.Write(ref checkingReminders, 0);
            }"""
assert old in s
p.write_text(s.replace(old,new,1),encoding="utf-8")
