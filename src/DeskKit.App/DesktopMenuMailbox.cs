namespace DeskKit.App;

internal sealed class DesktopMenuMailbox : IDisposable
{
    private const int Capacity = 16;
    private readonly Queue<DesktopMenuAction> pending = new();
    private Func<bool>? wake;
    private bool closed;

    public bool Post(DesktopMenuAction action)
    {
        lock (pending)
        {
            if (closed || pending.Count >= Capacity || (wake is not null && !wake()))
                return false;
            pending.Enqueue(action);
            return true;
        }
    }

    public void Attach(Func<bool> postSignal)
    {
        lock (pending)
        {
            if (closed)
                throw new ObjectDisposedException(nameof(DesktopMenuMailbox));
            if (pending.Count != 0 && !postSignal())
                throw new InvalidOperationException("无法通知 DeskKit 处理待执行的桌面命令。");
            wake = postSignal;
        }
    }

    public bool TryTake(out DesktopMenuAction action)
    {
        lock (pending)
            return pending.TryDequeue(out action);
    }

    public void Dispose()
    {
        lock (pending)
        {
            closed = true;
            wake = null;
            pending.Clear();
        }
    }
}
