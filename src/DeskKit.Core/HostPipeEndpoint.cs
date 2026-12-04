using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Core;

[SupportedOSPlatform("windows")]
public sealed class HostPipeEndpoint
{
    private readonly string name;
    private readonly SecurityIdentifier userSid;
    private readonly uint sessionId;

    public HostPipeEndpoint()
    {
        using var process = Process.GetCurrentProcess();
        using var identity = WindowsIdentity.GetCurrent();
        userSid = identity.User!;
        sessionId = (uint)process.SessionId;
        name = $"DeskKit.Host.{userSid.Value}.{sessionId}";
    }

    public NamedPipeServerStream CreateServer()
    {
        var security = new PipeSecurity();
        security.SetOwner(userSid);
        security.AddAccessRule(new PipeAccessRule(userSid, PipeAccessRights.FullControl, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 0, security);
    }

    public bool IsCurrentSessionClient(NamedPipeServerStream pipe) =>
        GetNamedPipeClientSessionId(pipe.SafePipeHandle, out uint clientSessionId) && clientSessionId == sessionId;

    public async Task<byte[]?> RequestAsync(ReadOnlyMemory<byte> request, Action<uint>? onVerifiedServer = null)
    {
        using var client = new NamedPipeClientStream(
            ".", name, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        await client.ConnectAsync(HostProtocol.TimeoutMilliseconds).ConfigureAwait(false);
        if (!GetNamedPipeServerSessionId(client.SafePipeHandle, out uint serverSessionId) || serverSessionId != sessionId ||
            !userSid.Equals(client.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
            throw new UnauthorizedAccessException("The host pipe owner or session could not be verified.");

        if (onVerifiedServer is not null && GetNamedPipeServerProcessId(client.SafePipeHandle, out uint processId))
            onVerifiedServer(processId);

        using var deadline = new CancellationTokenSource(HostProtocol.TimeoutMilliseconds);
        await client.WriteAsync(request, deadline.Token).ConfigureAwait(false);
        return await HostProtocol.ReadLineAsync(client, deadline.Token).ConfigureAwait(false);
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out uint sessionId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerSessionId(SafePipeHandle pipe, out uint sessionId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);
}
