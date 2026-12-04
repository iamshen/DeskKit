from pathlib import Path

def modify(path, replacements):
    path = Path(path)
    text = path.read_text(encoding="utf-8-sig")
    for before, after in replacements:
        assert before in text, (path, before)
        text = text.replace(before, after, 1)
    path.write_text(text, encoding="utf-8")

Path("src/DeskKit.Host/StartupFrameProbe.cs").write_text("""
using System.Diagnostics;

namespace DeskKit.Host;

public static class StartupFrameProbe
{
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("DESKKIT_DIAG_STARTUP") == "1";

    public static void Mark(string phase, bool worker = false)
    {
        if (Enabled)
            (worker ? Console.Error : Console.Out).WriteLine($"startup_phase {phase} tick={Stopwatch.GetTimestamp()}");
    }
}
""".lstrip(), encoding="utf-8")

program = "src/DeskKit.App/Program.cs"
modify(program, [
    ("using System.Diagnostics;", "using System.Diagnostics;\nusing DeskKit.Host;"),
    ("            using var instance = SingleInstance.TryAcquire();",
     '            StartupFrameProbe.Mark("before_instance");\n            using var instance = SingleInstance.TryAcquire();\n            StartupFrameProbe.Mark("after_instance");'),
    ("            var paths = PathResolver.Initialize();",
     '            var paths = PathResolver.Initialize();\n            StartupFrameProbe.Mark("after_paths");'),
    ("            ApplyWidgetImport(paths.DataDirectory);",
     '            ApplyWidgetImport(paths.DataDirectory);\n            StartupFrameProbe.Mark("after_import");'),
    ("                if (conflicts.Length != 0)", '                StartupFrameProbe.Mark("after_conflicts");\n                if (conflicts.Length != 0)'),
    ("                    int result = DesktopManager.Run(hwnd =>\n                    {",
     '                    int result = DesktopManager.Run(hwnd =>\n                    {\n                        StartupFrameProbe.Mark("desktop_callback");'),
    ("                        var desktop = new MountedDesktop", '                        StartupFrameProbe.Mark("before_mounted_desktop");\n                        var desktop = new MountedDesktop'),
    ("        fences = new FenceSession(hwnd, dataDirectory, measure ? [] : null, traceFrames: measure);",
     '        StartupFrameProbe.Mark("before_fences");\n        fences = new FenceSession(hwnd, dataDirectory, measure ? [] : null, traceFrames: measure);\n        StartupFrameProbe.Mark("after_fences");'),
    ("                UpdateIconOwnership();\n                notes.Restore(tray.Handle);\n                widgetSync.Start();",
     '                StartupFrameProbe.Mark("before_guard");\n                UpdateIconOwnership();\n                StartupFrameProbe.Mark("after_guard");\n                notes.Restore(tray.Handle);\n                StartupFrameProbe.Mark("after_notes");\n                widgetSync.Start();\n                StartupFrameProbe.Mark("after_sync_start");'),
])
modify("src/DeskKit.Host/Desktop/DesktopManager.cs", [
    ("        Layer? target = Locate();",
     '        StartupFrameProbe.Mark("before_explorer");\n        Layer? target = Locate();\n        StartupFrameProbe.Mark("after_explorer");'),
])
modify("src/DeskKit.App/FenceSession.cs", [
    ("using DeskKit.Core.Desktop;", "using DeskKit.Core.Desktop;\nusing DeskKit.Host;"),
    ("        layout = LayoutStore.Load(this.dataDirectory);",
     '        layout = LayoutStore.Load(this.dataDirectory);\n        StartupFrameProbe.Mark("after_layout");'),
    ("        FenceMonitor[] monitors = FenceMonitors.Read();",
     '        FenceMonitor[] monitors = FenceMonitors.Read();\n        StartupFrameProbe.Mark("after_monitor_geometry");'),
    ("            var window = new DesktopFenceWindow(host,",
     '            var entries = ReadViewItems(roots, placement);\n            StartupFrameProbe.Mark("after_file_enumeration");\n            var window = new DesktopFenceWindow(host,'),
    ("                ReadViewItems(roots, placement), Appearance", "                entries, Appearance"),
])
render = "src/DeskKit.Host/Rendering/DesktopFenceWindow.cs"
modify(render, [
    ("    private void Render(bool waitForIcons = false)\n    {",
     '    private void Render(bool waitForIcons = false)\n    {\n        if (waitForIcons) StartupFrameProbe.Mark("before_fence_render");'),
    ("        Task? pending = icons.Use(items, first, last);",
     '        Task? pending = icons.Use(items, first, last);\n        if (waitForIcons) StartupFrameProbe.Mark("after_start_icon_request");'),
    ("        drawing!.Prepare(dc, width, height, dpi);\n        icons.Complete(waitForIcons);",
     '        drawing!.Prepare(dc, width, height, dpi);\n        if (waitForIcons) StartupFrameProbe.Mark("before_wait_on_icons");\n        icons.Complete(waitForIcons);\n        if (waitForIcons) StartupFrameProbe.Mark("after_wait_on_icons");'),
])
modify("src/DeskKit.App/FenceIconCommand.cs", [
    ("using System.Diagnostics;", "using System.Diagnostics;\nusing DeskKit.Host;"),
    ("        return worker = Process.Start(start) ?? throw new IOException",
     '        StartupFrameProbe.Mark("before_start_icon_process");\n        Process? child = Process.Start(start);\n        StartupFrameProbe.Mark("after_start_icon_process");\n        return worker = child ?? throw new IOException'),
    ("        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));",
     '        StartupFrameProbe.Mark("before_icon_exchange");\n        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));'),
    ("                writer.Flush();\n                // The worker reads",
     '                writer.Flush();\n                StartupFrameProbe.Mark("icon_request_flushed");\n                // The worker reads'),
    ("                return ReadResponse(child.StandardOutput.BaseStream, paths);",
     '                var response = ReadResponse(child.StandardOutput.BaseStream, paths);\n                StartupFrameProbe.Mark("icon_reply_complete");\n                return response;'),
    ('            throw new TimeoutException("读取文件图标超时。");',
     '            StartupFrameProbe.Mark("icon_exchange_timeout");\n            throw new TimeoutException("读取文件图标超时。");'),
    ("    internal static int RunWorker()\n    {\n        try\n        {",
     '    internal static int RunWorker()\n    {\n        StartupFrameProbe.Mark("icon_worker_entry", worker: true);\n        if (Environment.GetEnvironmentVariable("DESKKIT_DIAG_DELAY_ICONS") == "2300")\n            Thread.Sleep(2300);\n        try\n        {'),
    ("            using var decoder = new FenceIconDecoder();",
     '            using var decoder = new FenceIconDecoder();\n            StartupFrameProbe.Mark("icon_worker_decoder_ready", worker: true);'),
])
