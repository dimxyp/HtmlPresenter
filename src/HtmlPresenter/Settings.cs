using System.Text.Json;

namespace HtmlPresenter;

internal sealed class Settings
{
    public const int MinFontSize = 14;
    public const int MaxFontSize = 72;

    public int FontSize { get; set; } = 28;
    public string? LastFolder { get; set; }

    /// <summary>With a single screen: the share of its width used by the slides (the rest shows the notes).</summary>
    public double SplitRatio { get; set; } = 0.62;
    public const double MinSplit = 0.3;
    public const double MaxSplit = 0.85;

    /// <summary>Chosen screens per screen setup (key: the connected monitors).</summary>
    public Dictionary<string, ScreenChoice> Setups { get; set; } = [];

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HtmlPresenter");

    static string FilePath => Path.Combine(Folder, "settings.json");

    public static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return new Settings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}

internal sealed record ScreenChoice(string Slides, string Notes);
