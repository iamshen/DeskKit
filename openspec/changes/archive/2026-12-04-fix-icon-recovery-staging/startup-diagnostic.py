"""Add failure logging to a disposable DeskKit working tree for native startup diagnosis."""
from pathlib import Path


def change(path, before, after):
    source = Path(path)
    content = source.read_text(encoding="utf-8")
    assert content.count(before) == 1, path
    source.write_text(content.replace(before, after), encoding="utf-8", newline="\n")


change("src/DeskKit.App/Program.cs",
       """            StartupDialog.ShowError(exception.Message);
            return 1;""",
       """            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskKit");
            File.WriteAllText(Path.Combine(directory, $"startup-error-{Environment.ProcessId}.txt"), exception.ToString() +
                Environment.NewLine + $"phase={exception.Data["SnapshotPhase"]}; temporaryExists={exception.Data["TemporaryExists"]}");
            StartupDialog.ShowError(exception.Message);
            return 1;""")
change("src/DeskKit.Host/Desktop/IconRecovery.cs",
       "        File.Move(temporary, path, overwrite: true);",
       """        try { File.Move(temporary, path, overwrite: true); }
        catch (IOException error)
        {
            error.Data["SnapshotPhase"] = "File.Move after FileStream.Dispose";
            error.Data["TemporaryExists"] = File.Exists(temporary);
            throw;
        }""")
