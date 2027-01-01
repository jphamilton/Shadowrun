using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shadowrun.Assets.Catalog;

internal static class AssetJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public static void Write<T>(string path, T value)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(value, Options) + Environment.NewLine);
    }

    public static T Read<T>(string path)
    {
        T? value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        if (value is null)
        {
            throw new InvalidDataException($"Asset file is empty or invalid: {path}");
        }

        return value;
    }
}
