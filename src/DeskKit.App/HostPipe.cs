using DeskKit.Core;

namespace DeskKit.App;

internal sealed class HostPipe
{
    private readonly HostPipeEndpoint endpoint = new();

    public async Task<bool> TryActivateAsync()
    {
        try
        {
            byte[]? reply = await endpoint.RequestAsync(HostProtocol.ActivateRequest).ConfigureAwait(false);
            return reply is not null && reply.AsSpan().SequenceEqual(HostProtocol.ActivationReply.Span[..^1]);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or TimeoutException or UnauthorizedAccessException or OperationCanceledException)
        {
            return false;
        }
    }

    public async Task RunAsync(Action onActivate, Func<HostWindowStatus> getStatus, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var server = endpoint.CreateServer();
            try
            {
                await server.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                if (!endpoint.IsCurrentSessionClient(server))
                    continue;

                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                deadline.CancelAfter(HostProtocol.TimeoutMilliseconds);
                byte[]? request = await HostProtocol.ReadLineAsync(server, deadline.Token).ConfigureAwait(false);
                if (request is null)
                    continue;

                if (request.AsSpan().SequenceEqual(HostProtocol.ActivateRequest.Span[..^1]))
                {
                    onActivate();
                    await server.WriteAsync(HostProtocol.ActivationReply, deadline.Token).ConfigureAwait(false);
                }
                else if (request.AsSpan().SequenceEqual(HostProtocol.PingRequest.Span[..^1]))
                {
                    await server.WriteAsync(HostProtocol.EncodeStatus(getStatus()), deadline.Token).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or OperationCanceledException)
            {
                // A disconnected, invalid or stalled client must not stop the listener.
            }
        }
    }
}
