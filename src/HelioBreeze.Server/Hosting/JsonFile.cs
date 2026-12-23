using System.Text.Json;

namespace HelioBreeze.Server.Hosting;

/// <summary>Reads and writes small JSON files in the data directory atomically.</summary>
internal static class JsonFile
{
    /// <summary>Indented output for files a user may want to read.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Reads a file.</summary>
    /// <typeparam name="T">Stored type.</typeparam>
    /// <param name="path">File path.</param>
    /// <returns>The content, or default when the file does not exist.</returns>
    public static T? Read<T>(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : default;

    /// <summary>Writes a file via a temporary file, so a crash never leaves a half-written file.</summary>
    /// <typeparam name="T">Stored type.</typeparam>
    /// <param name="path">File path.</param>
    /// <param name="value">Content.</param>
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
        File.Move(temporary, path, overwrite: true);
    }
}
