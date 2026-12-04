using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.Cli;

internal static class TodoCommand
{
    public const string Usage = "deskkit-cli --todo <数据目录> add <清单> <内容> | list <清单> | done/open <ID>";

    public static int Run(string[] args)
    {
        try
        {
            if (args.Length >= 4)
            {
                var store = new TodoStore(args[1]);
                switch (args)
                {
                    case [_, _, "add", var list, var content]:
                        Console.WriteLine(store.Add(list, content));
                        return 0;
                    case [_, _, "list", var group]:
                        Console.WriteLine(JsonSerializer.Serialize(store.List(group), TodoJson.Default.IReadOnlyListTodoItem));
                        return 0;
                    case [_, _, "done" or "open", var id]:
                        return store.SetCompleted(id, args[2] == "done") ? 0 : 2;
                }
            }
            Console.Error.WriteLine(Usage);
            return 1;
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}

[JsonSerializable(typeof(IReadOnlyList<TodoItem>))]
internal partial class TodoJson : JsonSerializerContext;
