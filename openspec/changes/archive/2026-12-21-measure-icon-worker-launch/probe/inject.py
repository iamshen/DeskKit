from pathlib import Path
p=Path("src/DeskKit.App/FenceIconCommand.cs")
s=p.read_text(encoding="utf8")
s=s.replace("        Process child = Process.Start(start)", """        if (Environment.GetEnvironmentVariable("ICON_DEFAULT") == "1")
        {
            start.StandardInputEncoding = null;
            start.StandardOutputEncoding = null;
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        Process child = Process.Start(start)""")
s=s.replace("        worker = child;", """        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.Error.WriteLine($"launch={bytes}");
        worker = child;""")
s=s.replace("            return await ExchangeAsync(GetWorker(), paths).ConfigureAwait(false);", """            var current = GetWorker();
            if (reused)
            {
                current.Kill();
                current.WaitForExit();
                Console.Error.WriteLine("killed-before-write");
            }
            return await ExchangeAsync(current, paths).ConfigureAwait(false);""",1)
s=s.replace("        catch (IOException) when (reused)\n        {", """        catch (IOException) when (reused)
        {
            Console.Error.WriteLine("retry");""")
p.write_text(s,encoding="utf8")
