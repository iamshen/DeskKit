using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.App;

internal sealed partial class HostPipe
{
    private static readonly byte[] Activate = "ACTIVATE 1\n"u8.ToArray();
    private static readonly byte[] Acknowledgment = "OK 1\n"u8.ToArray();
    private const int TimeoutMilliseconds = 1000;

    private readonly string name;
    private readonly SecurityIdentifier userSid;
    private readonly uint sessionId;

    public HostPipe()
    {
        using var process = Process.GetCurrentProcess();
        using var identity = WindowsIdentity.GetCurrent();
        userSid = identity.User!;
        sessionId = (uint)process.SessionId;
        name = $"DeskKit.Host.{userSid.Value}.{sessionId}";
    }

    public async Task<bool> TryActivateAsync()
    {
        using var client = new NamedPipeClientStream(
            ".", name, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            await client.ConnectAsync(TimeoutMilliseconds).ConfigureAwait(false);
            if (!GetNamedPipeServerSessionId(client.SafePipeHandle, out uint serverSessionId) || serverSessionId != sessionId)
                return false;

            if (!userSid.Equals(client.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                return false;

            using var deadline = new CancellationTokenSource(TimeoutMilliseconds);
            await client.WriteAsync(Activate, deadline.Token).ConfigureAwait(false);
            byte[] response = new byte[Acknowledgment.Length];
            await client.ReadExactlyAsync(response, deadline.Token).ConfigureAwait(false);
            return response.AsSpan().SequenceEqual(Acknowledgment);
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException)
        {
            return false;
        }
    }

    public async Task RunAsync(Action onActivate, CancellationToken stoppingToken)
    {
        var security = new PipeSecurity();
        security.SetOwner(userSid);
        security.AddAccessRule(new PipeAccessRule(userSid, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (!stoppingToken.IsCancellationRequested)
        {
            using var server = NamedPipeServerStreamAcl.Create(
                name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 0, security);

            try
            {
                await server.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                if (!GetNamedPipeClientSessionId(server.SafePipeHandle, out uint clientSessionId) || clientSessionId != sessionId)
                    continue;

                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                deadline.CancelAfter(TimeoutMilliseconds);
                byte[] request = new byte[Activate.Length];
                await server.ReadExactlyAsync(request, deadline.Token).ConfigureAwait(false);
                if (!request.AsSpan().SequenceEqual(Activate))
                    continue;

                onActivate();
                await server.WriteAsync(Acknowledgment, deadline.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException)
            {
                // A disconnected or stalled client must not stop the activation listener.
            }
        }
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out uint sessionId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeServerSessionId(SafePipeHandle pipe, out uint sessionId);
}
