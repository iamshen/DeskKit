using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Core.Notes;
using DeskKit.Core.Settings;
using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed record NoteBounds(string? Display, int X, int Y, int Width, int Height);
public sealed record DesktopNote(string Id, string Title, string Markdown, string[] Images, NoteBounds Bounds,
    string ColorPreset, int FontSize, double Opacity, bool Topmost, bool Collapsed, bool EdgeAutoHide, bool Deleted);

public sealed class NoteStore(string dataDirectory)
{
    internal const string Schema = """
        CREATE TABLE IF NOT EXISTS notes (
            id TEXT PRIMARY KEY NOT NULL, title TEXT, content_markdown TEXT NOT NULL, image_paths TEXT,
            pinned_display TEXT, pos_x INTEGER NOT NULL, pos_y INTEGER NOT NULL, width INTEGER NOT NULL,
            height INTEGER NOT NULL, bg_color TEXT DEFAULT '#FEF3C7', color_preset TEXT DEFAULT 'warm_yellow',
            font_size INTEGER DEFAULT 14, opacity REAL DEFAULT 0.95, is_topmost INTEGER DEFAULT 0,
            is_collapsed INTEGER DEFAULT 0, edge_auto_hide INTEGER DEFAULT 0, is_deleted INTEGER DEFAULT 0,
            created_at INTEGER NOT NULL, updated_at INTEGER NOT NULL
        );
        """;

    private const string NoteProjection = """
        SELECT id,coalesce(title,''),content_markdown,coalesce(image_paths,'[]'),pinned_display,pos_x,pos_y,width,height,
          coalesce(color_preset,'warm_yellow'),coalesce(font_size,14),coalesce(opacity,0.95),
          coalesce(is_topmost,0),coalesce(is_collapsed,0),coalesce(edge_auto_hide,0)
        FROM notes
        """;

    private SqliteConnection Open() => WidgetDatabase.Open(dataDirectory, Schema);

    public string Create(string title, string markdown)
    {
        var id = Guid.NewGuid().ToString("N");
        var defaults = NoteDefaults.Default;
        try { defaults = NoteDefaults.Read(dataDirectory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        Change("""
            INSERT INTO notes(id,title,content_markdown,pos_x,pos_y,width,height,color_preset,font_size,created_at,updated_at)
            VALUES($id,$title,$body,80,80,320,240,$preset,$size,unixepoch(),unixepoch())
            """, id, ("$title", title), ("$body", markdown), ("$preset", defaults.ColorPreset), ("$size", defaults.FontSize));
        return id;
    }

    public bool Edit(string id, string title, string markdown) => Change(
        "UPDATE notes SET title=$title, content_markdown=$body, updated_at=unixepoch() WHERE id=$id AND coalesce(is_deleted,0)=0",
        id, ("$title", title), ("$body", markdown));

    public bool Move(string id, NoteBounds bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));
        return Change("""
            UPDATE notes SET pinned_display=$display,pos_x=$x,pos_y=$y,width=$w,height=$h,updated_at=unixepoch()
            WHERE id=$id AND coalesce(is_deleted,0)=0
            """, id, ("$display", (object?)bounds.Display ?? DBNull.Value), ("$x", bounds.X), ("$y", bounds.Y),
            ("$w", bounds.Width), ("$h", bounds.Height));
    }

    public bool SetColorPreset(string id, string preset)
    {
        if (!NoteColorPresets.Contains(preset))
            throw new ArgumentException("未知的便签配色。", nameof(preset));

        return Change("UPDATE notes SET color_preset=$preset, updated_at=unixepoch() WHERE id=$id AND coalesce(is_deleted,0)=0",
            id, ("$preset", preset));
    }

    public bool SetFontSize(string id, int size)
    {
        if (!NoteFontSizes.IsSupported(size)) throw new ArgumentOutOfRangeException(nameof(size));
        return Change("UPDATE notes SET font_size=$size, updated_at=unixepoch() WHERE id=$id AND coalesce(is_deleted,0)=0",
            id, ("$size", size));
    }

    public bool SetOpacity(string id, double opacity)
    {
        if (!double.IsFinite(opacity) || opacity is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(opacity));

        return Change("UPDATE notes SET opacity=$opacity, updated_at=unixepoch() WHERE id=$id AND coalesce(is_deleted,0)=0",
            id, ("$opacity", opacity));
    }

    public bool SetTopmost(string id, bool topmost) => Change(
        "UPDATE notes SET is_topmost=$topmost,updated_at=unixepoch() WHERE id=$id AND coalesce(is_deleted,0)=0",
        id, ("$topmost", topmost));

    public bool SetRollup(string id, bool collapsed, bool edgeAutoHide) => Change("""
        UPDATE notes SET is_collapsed=$collapsed,edge_auto_hide=$edge,updated_at=unixepoch()
        WHERE id=$id AND coalesce(is_deleted,0)=0
        """, id, ("$collapsed", collapsed), ("$edge", edgeAutoHide));

    public bool SetDeleted(string id, bool deleted) => Change(
        "UPDATE notes SET is_deleted=$deleted,updated_at=unixepoch() WHERE id=$id", id, ("$deleted", deleted));

    public static bool IsImageExtension(string extension) => extension.ToLowerInvariant() is
        ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".webp";

    public string AttachImage(string id, Stream original, string extension) =>
        AttachImage(id, original, extension, afterCopy: null);

    public string AttachImage(string id, Stream original, string extension, Action? afterCopy)
    {
        extension = extension.ToLowerInvariant();
        if (!IsImageExtension(extension))
            throw new ArgumentException("不支持的图片扩展名。", nameof(extension));
        string name = Guid.NewGuid().ToString("N") + extension;
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(dataDirectory, "images")).FullName, name);
        string relative = "images/" + name;
        var image = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (image)
            {
                original.CopyTo(image);
                // The caller can release its source before the durable flush and database write.
                afterCopy?.Invoke();
                image.Flush(true);
            }
            if (!Change("""
                UPDATE notes SET image_paths=json_insert(coalesce(image_paths,'[]'),'$[#]',$image),updated_at=unixepoch()
                WHERE id=$id AND coalesce(is_deleted,0)=0
                """, id, ("$image", relative)))
                throw new InvalidOperationException("找不到可添加图片的便签。");
            return relative;
        }
        catch { File.Delete(path); throw; }
    }

    private bool Change(string sql, string id, params (string Name, object Value)[] values)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$id", id);
        foreach (var (name, value) in values)
            cmd.Parameters.AddWithValue(name, value);
        return cmd.ExecuteNonQuery() == 1;
    }

    public DesktopNote? FindActive(string id)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = NoteProjection + " WHERE id=$id AND coalesce(is_deleted,0)=0";
        cmd.Parameters.AddWithValue("$id", id);
        using var rows = cmd.ExecuteReader();
        return rows.Read() ? ReadNote(rows, deleted: false) : null;
    }

    public IReadOnlyList<DesktopNote> List(bool deleted = false)
    {
        using var connection = Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = NoteProjection + " WHERE coalesce(is_deleted,0)=$deleted ORDER BY created_at,id";
        cmd.Parameters.AddWithValue("$deleted", deleted);
        using var rows = cmd.ExecuteReader();
        List<DesktopNote> notes = [];
        while (rows.Read())
            notes.Add(ReadNote(rows, deleted));
        return notes;
    }

    private static DesktopNote ReadNote(SqliteDataReader row, bool deleted)
    {
        var bounds = new NoteBounds(row.IsDBNull(4) ? null : row.GetString(4), row.GetInt32(5), row.GetInt32(6),
            row.GetInt32(7), row.GetInt32(8));
        return new(row.GetString(0), row.GetString(1), row.GetString(2),
            JsonSerializer.Deserialize(row.GetString(3), NoteJson.Default.StringArray) ?? [], bounds,
            row.GetString(9), row.GetInt32(10), row.GetDouble(11), row.GetBoolean(12), row.GetBoolean(13), row.GetBoolean(14), deleted);
    }
}

[JsonSerializable(typeof(string[]))]
internal partial class NoteJson : JsonSerializerContext;
