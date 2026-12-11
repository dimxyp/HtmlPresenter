namespace HtmlPresenter.Tests;

public class DeckNotesTests
{
    const string Deck = "<html>\r\n<body>\r\n<section class=\"slide\"><h1>One</h1></section>\r\n</body>\r\n</html>\r\n";

    [Fact]
    public void AddsNotesBeforeBodyEndAndReadsThemBack()
    {
        var html = DeckNotes.Write(Deck, new Dictionary<int, string> { [1] = "Καλημέρα\nsecond line", [2] = "Two" });

        Assert.Null(DeckNotes.Read(Deck));
        Assert.Equal(new Dictionary<int, string> { [1] = "Καλημέρα\nsecond line", [2] = "Two" }, DeckNotes.Read(html));
        Assert.Contains("Καλημέρα", html);
        Assert.True(html.IndexOf("id=\"speaker-notes\"", StringComparison.Ordinal) < html.IndexOf("</body>", StringComparison.Ordinal));
        Assert.DoesNotMatch("(?<!\r)\n", html);
    }

    [Fact]
    public void ReplacesTheExistingBlockAndDropsEmptyNotes()
    {
        var first = DeckNotes.Write(Deck, new Dictionary<int, string> { [1] = "Old", [2] = "Keep" });

        var second = DeckNotes.Write(first, new Dictionary<int, string> { [1] = "New", [2] = "  " });

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(second, "speaker-notes"));
        Assert.Equal(new Dictionary<int, string> { [1] = "New" }, DeckNotes.Read(second));
    }

    [Fact]
    public void NotesCannotCloseTheScriptElement()
    {
        var note = "</script><img src=x onerror=alert(1)> <!-- & \"quotes\"";

        var html = DeckNotes.Write(Deck, new Dictionary<int, string> { [1] = note });

        Assert.DoesNotContain("</script><img", html);
        Assert.Equal(note, DeckNotes.Read(html)![1]);
        Assert.EndsWith("</body>\r\n</html>\r\n", html);
    }

    [Fact]
    public void SavingKeepsTheByteOrderMarkAndTheRestOfTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"deck-{Guid.NewGuid():N}.html");
        try
        {
            File.WriteAllText(path, Deck, new System.Text.UTF8Encoding(true));

            new DeckFile(path).SaveNotes(new Dictionary<int, string> { [1] = "Saved" });

            var bytes = File.ReadAllBytes(path);
            Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
            Assert.Equal("Saved", new DeckFile(path).ReadNotes()![1]);
            Assert.Contains("<section class=\"slide\"><h1>One</h1></section>", File.ReadAllText(path));
            Assert.False(File.Exists(path + ".presenter-tmp"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
