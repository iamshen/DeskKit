using DeskKit.Search;
using System.Diagnostics;
var elapsed = Stopwatch.StartNew();
using var index = new LocalFileIndex(args[0], args[1..], CancellationToken.None);
Console.WriteLine(elapsed.Elapsed.TotalMilliseconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
