using DeskKit.App;
using DeskKit.Core;
using DeskKit.Shell.ContextMenu;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

if (args.Length is < 1 or > 2 || !File.Exists(args[0]) || args.Length == 2 && args[1] != "--registry-only")
    throw new ArgumentException("Pass the product's native DeskKit.exe path and optional --registry-only.");
bool registryOnly = args.Length == 2;
string executable = Path.GetFullPath(args[0]);
string hivePath = Path.Combine(Path.GetTempPath(), $"DeskKit Desktop Menu {Guid.NewGuid():N}.hiv");
try
{
    const string desktopShell = @"DesktopBackground\Shell";
    const string groupPath = desktopShell + @"\DeskKit.DesktopMenu";
    int result = Native.RegLoadAppKeyW(hivePath, out var handle, 0x2001F, 1, 0); // KEY_READ | KEY_WRITE, REG_PROCESS_APPKEY
    if (result != 0)
        throw new Win32Exception(result);
    using var classes = RegistryKey.FromHandle(handle);
    const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    using (var run = classes.CreateSubKey(runKey))
    {
        string app = Path.Combine(Path.GetTempPath(), "示例 Portable", "DeskKit.exe");
        run.SetValue("Other", "unrelated");
        Check(!DeskKit.Shell.Desktop.LoginStartup.IsEnabled(classes, app), "Startup defaults off");
        DeskKit.Shell.Desktop.LoginStartup.SetEnabled(classes, app, true);
        Check((string?)run.GetValue("DeskKit") == $"\"{app}\"", "Quoted startup command");
        Check(DeskKit.Shell.Desktop.LoginStartup.IsEnabled(classes, app), "Read startup registration");
        DeskKit.Shell.Desktop.LoginStartup.SetEnabled(classes, executable, false);
        Check(run.GetValue("DeskKit") is not null, "Preserve other installation");
        DeskKit.Shell.Desktop.LoginStartup.SetEnabled(classes, app, false);
        Check(run.GetValue("DeskKit") is null && (string?)run.GetValue("Other") == "unrelated", "Remove only own startup value");
        Console.WriteLine("Isolated login startup registration, quoted path and removal passed.");
    }
    using var sibling = classes.CreateSubKey(desktopShell + @"\OtherVerb");
    sibling.SetValue("MUIVerb", "Unrelated entry");
    Check(!DesktopMenuRegistration.IsEnabled(classes), "Initial group state");
    Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup does not opt in");
    DesktopMenuRegistration.Disable(classes);
    Check(DesktopMenuRegistration.EnableNewInstallation(classes, executable, DesktopMenuActions.Verbs), "New install defaults on");
    Check(!DesktopMenuRegistration.EnableNewInstallation(classes, executable, DesktopMenuActions.Verbs), "Repeated install leaves the group intact");
    DesktopMenuRegistration.Disable(classes);
    using (var unowned = classes.CreateSubKey(groupPath))
    {
        unowned.SetValue("MUIVerb", "Other application");
        Reject(() => DesktopMenuRegistration.Enable(classes, executable, DesktopMenuActions.Verbs));
        Check(!DesktopMenuRegistration.EnableNewInstallation(classes, executable, DesktopMenuActions.Verbs), "New install preserves another owner");
        Reject(() => DesktopMenuRegistration.Disable(classes));
        Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup preserves an unowned group");
        Check(unowned.GetValue("MUIVerb") as string == "Other application", "Preserve an unowned group");
    }
    classes.DeleteSubKeyTree(groupPath);

    DesktopMenuVerb[] previousVerbs =
    [
        new("organize", "一键整理桌面"), new("new-fence", "新建格子"),
        new("map-folder", "映射文件夹到桌面"), new("new-note", "新建桌面便签"),
        new("toggle-visibility", "隐藏或显示桌面图标"), new("search", "快捷搜索"),
        new("settings", "设置中心"), new("exit", "退出并恢复原生桌面")
    ];
    DesktopMenuRegistration.Enable(classes, Path.Combine(Path.GetTempPath(), "DeskKit Portable", "DeskKit.exe"), previousVerbs);
    Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup preserves another DeskKit installation");
    DesktopMenuRegistration.Enable(classes, executable, previousVerbs);
    using (var disabled = classes.OpenSubKey(groupPath, writable: true)!)
    {
        disabled.SetValue("LegacyDisable", string.Empty);
        Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup honors a disabled group");
        Check(!DesktopMenuRegistration.EnableNewInstallation(classes, executable, DesktopMenuActions.Verbs), "New install preserves a disabled group");
        disabled.DeleteValue("LegacyDisable");
    }

    Check(DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup updates the reordered commands of an enabled installation");
    using (var legacy = classes.OpenSubKey(groupPath, writable: true)!)
        legacy.DeleteValue("ExtendedSubCommandsKey");
    Check(DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup repairs a missing Explorer cascade reference");
    using (var legacy = classes.OpenSubKey(groupPath, writable: true)!)
        legacy.DeleteValue("Icon");
    Check(DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Startup repairs a missing icon");
    using (var repaired = classes.OpenSubKey(groupPath)!)
        Check(repaired.GetValue("Icon") as string == $"\"{executable}\",0", "Menu uses the installed application icon");
    Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs), "Current registration remains untouched");
    Check(DesktopMenuActions.Verbs.Single(verb => verb.Name == "map-folder").Label == "映射文件夹到桌面" &&
        DesktopMenuActions.Verbs.Single(verb => verb.Name == "toggle-visibility").Label == "隐藏或显示桌面格子" &&
        DesktopMenuActions.Verbs.Single(verb => verb.Name == "exit").Label == "退出并恢复原生桌面", "Shared localized desktop action labels");
    Check(DesktopMenuRegistration.IsEnabled(classes), "Group is enabled");
    DesktopMenuRegistration.SetModern(classes, true);
    Check(DesktopMenuRegistration.IsEnabled(classes), "Modern registration keeps enabled user state");
    using (var modern = classes.OpenSubKey(groupPath)!)
        Check(modern.GetValue("ModernEnabled") is 1 && modern.GetValue("LegacyDisable") is not null,
            "Modern entry suppresses duplicate legacy registration");
    Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs),
        "Modern state with current commands remains unchanged");
    DesktopMenuRegistration.HideModern(classes);
    Check(!DesktopMenuRegistration.IsEnabled(classes), "Disabled identity has no visible menu");
    Check(!DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs),
        "Upgrade refresh respects the disabled modern menu");
    using (var hidden = classes.OpenSubKey(groupPath)!)
        Check(hidden.GetValue("ModernEnabled") is 0 && hidden.GetValue("LegacyDisable") is not null,
            "Disable hides both primary and classic variants without removing the package");
    DesktopMenuRegistration.SetModern(classes, true);
    Check(DesktopMenuRegistration.IsEnabled(classes), "Reenable restores the primary identity state");
    DesktopMenuRegistration.SetModern(classes, false);
    using (var fallback = classes.OpenSubKey(groupPath)!)
        Check(fallback.GetValue("ModernEnabled") is null && fallback.GetValue("LegacyDisable") is null,
            "Legacy fallback is available if package registration fails");
    var commands = new List<(string Arguments, DesktopMenuAction Action)>();
    using (var group = classes.OpenSubKey(groupPath) ?? throw new InvalidOperationException("Missing group"))
    using (var menu = group.OpenSubKey(@"ExtendedSubCommandsKey\Shell") ?? throw new InvalidOperationException("Missing submenu"))
    {
        Check(group.GetValue("MUIVerb") as string == "DeskKit" && group.GetValue("") is null, "Native cascade labels");
        Check(group.GetValue("ExtendedSubCommandsKey") as string == groupPath + @"\ExtendedSubCommandsKey",
            "Explorer cascade references the owned command subtree");
        string[] itemNames = menu.GetSubKeyNames();
        Array.Sort(itemNames, StringComparer.Ordinal);
        Check(itemNames.Length == DesktopMenuActions.Verbs.Count, "Only supported verbs are registered");
        for (int index = 0; index < itemNames.Length; index++)
        {
            using var item = menu.OpenSubKey(itemNames[index])!;
            using var command = item.OpenSubKey("command")!;
            var verb = DesktopMenuActions.Verbs[index];
            string arguments = $"{DesktopMenuRegistration.ActionSwitch} {verb.Name}";
            Check(itemNames[index] == $"{index + 1:D2}.{verb.Name}", "Native cascade item order");
            Check(item.GetValue("MUIVerb") as string == verb.Label, "Localized command label");
            Check((item.GetValue("CommandFlags") is 0x40) == verb.SeparatorAfter, "Menu grouping flag");
            Check(command.GetValue("") as string == $"\"{executable}\" {arguments}", "Exact quoted command line");
            Check(DesktopMenuActions.TryParse(verb.Name, out var action), "Registered verb maps to a host action");
            commands.Add((arguments, action));
        }
    }

    DesktopMenuRegistration.Disable(classes);
    DesktopMenuRegistration.Disable(classes);
    Check(!DesktopMenuRegistration.IsEnabled(classes) && classes.OpenSubKey(groupPath) is null, "Disable removes only the group");
    Check(sibling.GetValue("MUIVerb") as string == "Unrelated entry", "Preserve sibling verbs");
    Console.WriteLine($"Application hive only: enabled, updated, removed {commands.Count} verbs; preserved sibling and unowned entries.");
    if (registryOnly)
        return;

    using (var instance = SingleInstance.TryAcquire() ?? throw new InvalidOperationException("DeskKit is running. Close it before this smoke check."))
    using (var stopping = new CancellationTokenSource())
    using (var mailbox = new DesktopMenuMailbox())
    {
        int wakes = 0;
        int activations = 0;
        var pipe = new HostPipe();
        Task listener = pipe.RunAsync(() => Interlocked.Increment(ref activations), () => default, mailbox.Post, stopping.Token);
        try
        {
            if (listener.IsFaulted)
                listener.GetAwaiter().GetResult();
            Check(Run(executable, commands[0].Arguments) == 0, "Product action queued before UI attachment");
            mailbox.Attach(() => Interlocked.Increment(ref wakes) > 0);
            Check(wakes == 1 && mailbox.TryTake(out var first) && first == commands[0].Action, "Pending command wakes the UI after attachment");
            foreach (var command in commands.Skip(1))
            {
                Check(Run(executable, command.Arguments) == 0, $"Product returns successful relay for {command.Action}");
                Check(mailbox.TryTake(out var received) && received == command.Action, $"Mailbox receives {command.Action}");
            }
            Check(wakes == commands.Count, "Every product command wakes the UI");
            Check(Run(executable, "--desktop-menu-action unknown") == 2 && !mailbox.TryTake(out _), "Unsupported action rejected");
            Check(Run(executable, "--desktop-menu-action exit extra") == 2 && !mailbox.TryTake(out _), "Extra arguments rejected");
            Check(Run(executable, string.Empty) == 0 && activations == 1, "Existing duplicate-instance activation");
            var endpoint = new HostPipeEndpoint();
            Check(endpoint.RequestAsync(HostProtocol.PingRequest).GetAwaiter().GetResult() is not null, "Existing PING response");
            Check(endpoint.RequestAsync("DESKTOP 1 unknown\n"u8.ToArray()).GetAwaiter().GetResult() is null, "Unknown pipe verb receives no acknowledgement");
        }
        finally
        {
            stopping.Cancel();
            listener.GetAwaiter().GetResult();
        }
    }

    Check(Run(executable, "--desktop-menu-action exit") == 0, "Offline exit completes without mounting the desktop");
    Console.WriteLine($"Native DeskKit.exe relayed {commands.Count} verbs, kept ACTIVATE and PING, rejected invalid commands, and handled offline exit.");
    string noteArguments = commands.Single(command => command.Action == DesktopMenuAction.NewNote).Arguments;
    Check(noteArguments == "--desktop-menu-action new-note" &&
        DesktopMenuActions.Verbs.Any(verb => verb.Name == "new-note" && verb.Label == "新建桌面便签"),
        "New note uses the documented menu label and command");
    VerifyNoteCommand(executable, noteArguments);
}
finally
{
    foreach (string suffix in new[] { "", ".LOG", ".LOG1", ".LOG2" })
        File.Delete(hivePath + suffix);
}

static int Run(string executable, string arguments)
{
    using var child = Start(executable, arguments);
    if (child.WaitForExit(5000))
        return child.ExitCode;
    Stop(child);
    throw new TimeoutException($"DeskKit.exe did not exit after {arguments}.");
}

static void VerifyNoteCommand(string executable, string arguments)
{
    var sandbox = Directory.CreateTempSubdirectory("DeskKit 桌面便签-");
    try
    {
        string app = Path.Combine(sandbox.FullName, "DeskKit.exe");
        File.Copy(executable, app);
        foreach (string library in Directory.EnumerateFiles(Path.GetDirectoryName(executable)!, "*.dll"))
            File.Copy(library, Path.Combine(sandbox.FullName, Path.GetFileName(library)));
        File.Create(Path.Combine(sandbox.FullName, "portable.flag")).Dispose();
        var data = sandbox.CreateSubdirectory("data");
        File.WriteAllText(Path.Combine(data.FullName, "layout.json"),
            """{"version":2,"displays":[{"device_id":"fixture","resolution":{"width":1920,"height":1080},"fences":[]}]}""");

        using (Process host = Start(app, arguments))
        {
            try
            {
                WaitForNotes(host, 1);
                Check(Run(app, arguments) == 0, "New note command relays to the existing host");
                WaitForNotes(host, 2);
                Check(Run(app, "--desktop-menu-action exit") == 0, "Desktop menu exits the active host");
                Check(host.WaitForExit(5000) && host.ExitCode == 0, "Host exits normally after adding notes");
            }
            finally { Stop(host); }
        }

        using (Process host = Start(app, string.Empty))
        {
            try
            {
                WaitForNotes(host, 2);
                Check(Run(app, "--desktop-menu-action exit") == 0 && host.WaitForExit(5000) && host.ExitCode == 0,
                    "Host reopened the two persisted notes");
            }
            finally { Stop(host); }
        }

        Console.WriteLine("Native DeskKit.exe: cold action created one note, running action created a second, restart restored both.");
    }
    finally { sandbox.Delete(recursive: true); }
}

static Process Start(string executable, string arguments) =>
    Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = false, CreateNoWindow = true })
        ?? throw new InvalidOperationException("Could not start DeskKit.exe.");

static void Stop(Process process)
{
    if (process.HasExited)
        return;

    process.Kill();
    process.WaitForExit();
}

static void WaitForNotes(Process process, int expected)
{
    var elapsed = Stopwatch.StartNew();
    while (!process.HasExited && elapsed.Elapsed < TimeSpan.FromSeconds(5))
    {
        if (Native.CountNotes((uint)process.Id) == expected)
            return;
        Thread.Sleep(20);
    }
    throw new TimeoutException($"Expected {expected} native note windows.");
}

static void Check(bool condition, string verification)
{
    if (!condition)
        throw new InvalidOperationException(verification);
}

static void Reject(Action action)
{
    try { action(); }
    catch (InvalidOperationException) { return; }
    throw new InvalidOperationException("The registry operation must reject a group without the DeskKit owner marker.");
}

internal static unsafe partial class Native
{
    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegLoadAppKeyW(string file, out SafeRegistryHandle result, uint access, uint options, uint reserved);

    internal static int CountNotes(uint owner)
    {
        var windows = new Notes { Owner = owner };
        EnumWindows(&CountRoot, (nint)(&windows));
        return windows.Count;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int CountRoot(nint window, nint context)
    {
        CountNote(window, (Notes*)context);
        EnumChildWindows(window, &CountNoteWindow, context);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int CountNoteWindow(nint window, nint context)
    {
        CountNote(window, (Notes*)context);
        return 1;
    }

    private static void CountNote(nint window, Notes* notes)
    {
        GetWindowThreadProcessId(window, out uint owner);
        if (owner != notes->Owner || !IsWindowVisible(window))
            return;
        char* name = stackalloc char[64];
        int length = GetClassNameW(window, name, 64);
        if (new ReadOnlySpan<char>(name, length).SequenceEqual("DeskKit.Note"))
            notes->Count++;
    }

    private struct Notes
    {
        public uint Owner;
        public int Count;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(delegate* unmanaged[Stdcall]<nint, nint, int> callback, nint context);
    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, delegate* unmanaged[Stdcall]<nint, nint, int> callback, nint context);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint owner);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, char* name, int capacity);
}
