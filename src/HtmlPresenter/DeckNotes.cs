using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HtmlPresenter;

/// <summary>
/// Speaker notes live inside the deck as an inert JSON block that browsers never display:
/// <c>&lt;script type="application/json" id="speaker-notes"&gt;{ "1": "...", "2": "..." }&lt;/script&gt;</c>.
/// Keys are 1-based slide numbers.
/// </summary>
internal static class DeckNotes
{
    const string OpenTag = "<script type=\"application/json\" id=\"speaker-notes\">";

    static readonly Regex Block = new(
        @"<script\s+type=""application/json""\s+id=""speaker-notes""\s*>(.*?)</script\s*>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);

    static readonly Regex BodyEnd = new(@"</body\s*>", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);

    static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Returns the stored notes, or null when the deck has no notes block yet.</summary>
    public static Dictionary<int, string>? Read(string html)
    {
        var match = Block.Match(html);
        if (!match.Success) return null;

        var notes = new Dictionary<int, string>();
        var json = match.Groups[1].Value.Trim();
        if (json.Length == 0) return notes;

        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [])
        {
            if (int.TryParse(key, out var slide) && slide > 0) notes[slide] = value;
        }
        return notes;
    }

    /// <summary>Replaces the notes block, or adds it just before &lt;/body&gt;.</summary>
    public static string Write(string html, IReadOnlyDictionary<int, string> notes)
    {
        var newline = html.Contains("\r\n") ? "\r\n" : "\n";
        var entries = notes
            .Where(note => note.Key > 0 && !string.IsNullOrWhiteSpace(note.Value))
            .OrderBy(note => note.Key)
            .Select(note => $"  \"{note.Key}\": {Encode(note.Value.Replace("\r\n", "\n"))}")
            .ToList();
        var json = entries.Count == 0 ? "{}" : "{" + newline + string.Join("," + newline, entries) + newline + "}";
        var block = OpenTag + newline + json + newline + "</script>";

        var match = Block.Match(html);
        if (match.Success) return string.Concat(html.AsSpan(0, match.Index), block, html.AsSpan(match.Index + match.Length));

        var body = BodyEnd.Match(html);
        var insertAt = body.Success ? body.Index : html.Length;
        return string.Concat(html.AsSpan(0, insertAt), block, newline, html.AsSpan(insertAt));
    }

    // Keeps non-Latin text readable in the file; escaping "<" means a note can never close the <script> element.
    static string Encode(string text) => JsonSerializer.Serialize(text, Readable).Replace("<", "\\u003c");
}

/// <summary>Reads and atomically rewrites the notes block of a deck file, keeping its encoding and line endings.</summary>
internal sealed class DeckFile(string path)
{
    public string Path { get; } = path;

    public Dictionary<int, string>? ReadNotes() => DeckNotes.Read(ReadText(out _));

    public void SaveNotes(IReadOnlyDictionary<int, string> notes)
    {
        var html = ReadText(out var encoding);
        var updated = DeckNotes.Write(html, notes);
        if (updated == html) return;

        var temp = Path + ".presenter-tmp";
        File.WriteAllText(temp, updated, encoding);
        File.Move(temp, Path, overwrite: true);
    }

    string ReadText(out Encoding encoding)
    {
        var bytes = File.ReadAllBytes(Path);
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        encoding = new UTF8Encoding(bom);
        return encoding.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
    }
}
