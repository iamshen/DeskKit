using DeskKit.App;
using DeskKit.Core;
using DeskKit.Shell.ContextMenu;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

if (args.Length != 1 || !File.Exists(args[0]))
    throw new ArgumentException("Pass the product's native DeskKit.exe path.");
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
    using var sibling = classes.CreateSubKey(desktopShell + @"\OtherVerb");
    sibling.SetValue("MUIVerb", "Unrelated entry");
    Check(!DesktopMenuRegistration.IsEnabled(classes), "Initial group state");
    DesktopMenuRegistration.Disable(classes);
    using (var unowned = classes.CreateSubKey(groupPath))
    {
        unowned.SetValue("MUIVerb", "Other application");
        Reject(() => DesktopMenuRegistration.Enable(classes, executable, DesktopMenuActions.Verbs));
        Reject(() => DesktopMenuRegistration.Disable(classes));
        Check(unowned.GetValue("MUIVerb") as string == "Other application", "Preserve an unowned group");
    }
    classes.DeleteSubKeyTree(groupPath);

    DesktopMenuRegistration.Enable(classes, Path.Combine(Path.GetTempPath(), "DeskKit Portable", "DeskKit.exe"), DesktopMenuActions.Verbs);
    DesktopMenuRegistration.Enable(classes, executable, DesktopMenuActions.Verbs);
    Check(DesktopMenuRegistration.IsEnabled(classes), "Group is enabled");
    var commands = new List<(string Arguments, DesktopMenuAction Action)>();
    using (var group = classes.OpenSubKey(groupPath) ?? throw new InvalidOperationException("Missing group"))
    using (var menu = group.OpenSubKey(@"ExtendedSubCommandsKey\Shell") ?? throw new InvalidOperationException("Missing submenu"))
    {
        Check(group.GetValue("MUIVerb") as string == "DeskKit 桌匣" && group.GetValue("") is null, "Native cascade labels");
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
}
finally
{
    foreach (string suffix in new[] { "", ".LOG", ".LOG1", ".LOG2" })
        File.Delete(hivePath + suffix);
}

static int Run(string executable, string arguments)
{
    using var child = Process.Start(new ProcessStartInfo(executable, arguments)
    {
        UseShellExecute = false,
        CreateNoWindow = true
    }) ?? throw new InvalidOperationException("Could not start DeskKit.exe.");
    if (child.WaitForExit(5000))
        return child.ExitCode;
    child.Kill();
    child.WaitForExit();
    throw new TimeoutException($"DeskKit.exe did not exit after {arguments}.");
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

internal static partial class Native
{
    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int RegLoadAppKeyW(string file, out SafeRegistryHandle result, uint access, uint options, uint reserved);
}
