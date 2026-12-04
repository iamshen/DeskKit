using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.Cli;

internal static class NoteCommand
{
    internal const string Usage = "deskkit-cli --note <数据目录> add <标题> <正文> | edit <ID> <标题> <正文> | list [trash] | attach <ID> <图片> | move <ID> <屏幕> <x> <y> <宽> <高> | trash/restore <ID>";

    internal static int Run(string[] args)
    {
        try
        {
            if (args.Length >= 3)
            {
                var store = new NoteStore(args[1]);
                switch (args)
                {
                    case [_, _, "add", var title, var text]:
                        Console.WriteLine(store.Create(title, text));
                        return 0;
                    case [_, _, "edit", var id, var title, var text]:
                        return store.Edit(id, title, text) ? 0 : 2;
                    case [_, _, "list"] or [_, _, "list", "trash"]:
                        Console.WriteLine(JsonSerializer.Serialize(store.List(args.Length == 4), NoteReport.Default.IReadOnlyListDesktopNote));
                        return 0;
                    case [_, _, "attach", var id, var path]:
                        using (var input = File.OpenRead(path))
                            Console.WriteLine(store.AttachImage(id, input, Path.GetExtension(path)));
                        return 0;
                    case [_, _, "move", var id, var display, var x, var y, var w, var h]
                        when int.TryParse(x, out var left) && int.TryParse(y, out var top) &&
                             int.TryParse(w, out var width) && int.TryParse(h, out var height):
                        return store.Move(id, new(display, left, top, width, height)) ? 0 : 2;
                    case [_, _, "trash" or "restore", var id]:
                        return store.SetDeleted(id, args[2] == "trash") ? 0 : 2;
                }
            }
            Console.Error.WriteLine(Usage);
            return 1;
        }
        catch (Exception error) when (error is IOException or SqliteException or JsonException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}

[JsonSerializable(typeof(IReadOnlyList<DesktopNote>))]
internal partial class NoteReport : JsonSerializerContext;
