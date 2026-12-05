using DeskKit.Widgets;

string directory = Path.Combine(Path.GetTempPath(), "DeskKitAttachmentProbe", Guid.NewGuid().ToString("N"));
try
{
    var store = new NoteStore(directory);
    string id = store.Create("Fixture", "");
    byte[] original = [1, 9, 23, 255];

    using var callerStream = new MemoryStream(original, writable: false);
    string first = store.AttachImage(id, callerStream, ".PNG");
    Check(callerStream.CanRead && callerStream.Position == original.Length, "Store took ownership of the CLI source");
    Check(first.EndsWith(".png", StringComparison.Ordinal) && File.ReadAllBytes(Path.Combine(directory, first))
        .SequenceEqual(original), "Original bytes or file extension changed");

    var ownedByWindow = new MemoryStream(original, writable: false);
    int completionCount = 0;
    string second = store.AttachImage(id, ownedByWindow, ".png", () =>
    {
        completionCount++;
        Check(ownedByWindow.Position == original.Length, "The source was released before copying all bytes");
        Check(store.FindActive(id)?.Images.SequenceEqual(new[] { first }) == true, "The transaction was visible before source release");
        ownedByWindow.Dispose();
    });
    Check(completionCount == 1 && !ownedByWindow.CanRead, "Source release did not run exactly once");
    Check(store.FindActive(id)?.Images.SequenceEqual(new[] { first, second }) == true, "Appended image order changed");

    using var badSource = new InterruptedSource();
    bool copied = false;
    try
    {
        store.AttachImage(id, badSource, ".png", () => copied = true);
        throw new InvalidOperationException("Expected an interrupted copy");
    }
    catch (IOException error) when (error.Message == "fixture copy interrupted") { }
    Check(!copied && badSource.CanRead, "An interrupted copy published completion or disposed its caller stream");
    Check(Directory.GetFiles(Path.Combine(directory, "images")).Length == 2 &&
        store.FindActive(id)?.Images.SequenceEqual(new[] { first, second }) == true,
        "An interrupted copy left a partial image or updated the database");
    Console.WriteLine("PASS: CLI caller source remains open, callback runs after all bytes and before SQLite, partial file removed");
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class InterruptedSource : MemoryStream
{
    public override void CopyTo(Stream destination, int bufferSize)
    {
        destination.WriteByte(0x89);
        throw new IOException("fixture copy interrupted");
    }
}
