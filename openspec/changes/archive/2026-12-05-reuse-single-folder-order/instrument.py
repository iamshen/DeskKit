from pathlib import Path
import sys
p=Path("src/DeskKit.App/Program.cs")
s=p.read_text(encoding="utf8")
begin="        if (IconRecovery.TryRunWatchdog"
assert s.count(begin)==1 and "FolderOrderProbe" not in s
p.write_text(s.replace(begin,'        if (args.Length >= 7 && args[0] == "--folder-order-probe") return FolderOrderProbe.Run(args);\n'+begin)+"\n"+Path(sys.argv[1]).read_text(encoding="utf8"),encoding="utf8")
