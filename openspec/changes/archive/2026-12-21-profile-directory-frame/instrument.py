from pathlib import Path
if Path(".git").exists() or not Path(".isolated-directory-frame").is_file():
    raise SystemExit("Only run in a disposable checkout-index export with .isolated-directory-frame")
def edit(file, before, after):
    path = Path(file)
    s = path.read_text("utf8")
    assert s.count(before)==1, before
    path.write_text(s.replace(before,after),encoding="utf8")
def mark(file, before, phase):
    edit(file,before,'Console.WriteLine($"phase '+phase+' {System.Diagnostics.Stopwatch.GetTimestamp()}");\n            '+before)
shell = 'src/DeskKit.Shell/Desktop/DirectoryChangeMonitor.cs'
mark(shell,'foreach (DirectorySource source in sources)','armed')
mark(shell,'ready.UnionWith(pending);','timer')
mark('src/DeskKit.App/FenceSession.cs','foreach (View view in views)\n                {\n                    if (IncludesChangedSource(view.Sources, batch))','reader')
host='src/DeskKit.Host/Rendering/DesktopFenceWindow.cs'
mark(host,'Interlocked.Exchange(ref pendingItems, snapshot);','enqueue')
mark(host,'string? selectedPath = selection >= 0 ? items[selection].FullPath : null;','apply')
mark(host,'if (!UpdateLayeredWindow(Hwnd, 0, null, &size, dc, &source, 0, ref blend, 2))','drawn')
edit('tests/smoke/fence-refresh.py','self.records = []','self.records = []\n        self.phases = []')
edit('tests/smoke/fence-refresh.py','if match := frame_line.fullmatch(line.strip()):','if line.startswith("phase "):\n                _, key, tick = line.split()\n                self.phases.append((key,int(tick)))\n            elif match := frame_line.fullmatch(line.strip()):')
edit('tests/smoke/installed-desktop-performance.py','name_ms = probe.milliseconds(started, name_seen)','observations["phases"] = [(k,t) for k,t in view.phases if started <= t <= cleared]\n                name_ms = probe.milliseconds(started, name_seen)')
