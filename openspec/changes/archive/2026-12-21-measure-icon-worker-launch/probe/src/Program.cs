using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

const string unicodePath = @"C:\示例📁\file-常用.txt";
if (args[0] == "child")
{
    if (args[1][0] == '1')
    {
        using var reader = new BinaryReader(Console.OpenStandardInput());
        if (reader.ReadInt32() != 1 || reader.ReadString() != unicodePath)
            return 5;
    }
    if (args[1][1] == '1')
    {
        using var writer = new BinaryWriter(Console.OpenStandardOutput());
        writer.Write(0xFF001234u);
    }
    return 0;
}
if (args[0] == "wait")
{
    Console.OpenStandardInput().ReadByte();
    return 0;
}

string executable = Environment.ProcessPath!;
string mode = args[0];
int extraVariables = int.Parse(args[2]);
int repeats = int.Parse(args[3]);
for (int index = 0; index < extraVariables; index++)
    Environment.SetEnvironmentVariable($"DESKKIT_PROBE_{index}", new string('x', 128));

Encoding? encoding = args[1] switch
{
    "utf8" or "input" or "output" => new UTF8Encoding(false),
    "latin" => Encoding.Latin1,
    "default" => null,
    _ => throw new ArgumentException()
};
bool input = mode[0] == '1', output = mode[1] == '1';
int variables = Environment.GetEnvironmentVariables().Count;
var samples = new long[repeats];
var handles = new uint[repeats];
for (int i = 0; i < repeats; i++)
{
    var info = new ProcessStartInfo(executable)
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardInput = input,
        RedirectStandardOutput = output,
        StandardInputEncoding = input && args[1] != "output" ? encoding : null,
        StandardOutputEncoding = output && args[1] != "input" ? encoding : null
    };
    info.ArgumentList.Add("child");
    info.ArgumentList.Add(mode);
    long initial = GC.GetAllocatedBytesForCurrentThread();
    using (Process process = Process.Start(info)!)
    {
        samples[i] = GC.GetAllocatedBytesForCurrentThread() - initial;
        if (input)
        {
            using var stream = process.StandardInput;
            using var writer = new BinaryWriter(stream.BaseStream, Encoding.UTF8, true);
            writer.Write(1);
            writer.Write(unicodePath);
        }
        if (output)
        {
            using var stream = process.StandardOutput;
            using var reader = new BinaryReader(stream.BaseStream, Encoding.UTF8, true);
            if (reader.ReadUInt32() != 0xFF001234u)
                throw new InvalidDataException();
        }
        if (!process.WaitForExit(5000) || process.ExitCode != 0)
            throw new InvalidOperationException();
    }
    if (!GetProcessHandleCount(-1, out handles[i]))
        throw new InvalidOperationException();
}
for (int i = 0; i < repeats; i++)
    Console.WriteLine($"{mode},{args[1]},{variables},{i},{samples[i]},{handles[i]}");
return 0;

[DllImport("kernel32")]
static extern bool GetProcessHandleCount(nint handle, out uint count);
