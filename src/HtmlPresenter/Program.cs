namespace HtmlPresenter;

internal static class Program
{
    /// <summary>
    /// HtmlPresenter.exe [deck.html] [--choose-screens]. Without a deck it asks for one.
    /// Holding Shift while starting also asks again which screens to use.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => ShowError(e.Exception);

        var settings = Settings.Load();
        var chooseScreens = (Control.ModifierKeys & Keys.Shift) != 0
            || args.Any(arg => arg.Equals("--choose-screens", StringComparison.OrdinalIgnoreCase));
        var path = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal)) ?? AskForDeck(settings);
        if (path is null) return;

        path = Path.GetFullPath(path);
        if (!File.Exists(path))
        {
            ShowError(new FileNotFoundException($"The presentation was not found: {path}"));
            return;
        }
        settings.LastFolder = Path.GetDirectoryName(path);
        settings.Save();

        Application.Run(new PresenterContext(path, settings, chooseScreens));
    }

    static string? AskForDeck(Settings settings)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Choose an HTML presentation",
            Filter = "HTML presentations (*.html;*.htm)|*.html;*.htm",
            InitialDirectory = settings.LastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
    }

    public static void ShowError(Exception error) =>
        MessageBox.Show(error.Message, "HTML Presenter", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
