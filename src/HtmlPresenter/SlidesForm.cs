using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace HtmlPresenter;

internal sealed record DeckInfo(int Count, string[] Titles, string[] Notes);

/// <summary>The window you share or project: the deck in WebView2 (the Edge engine), full screen on its screen.</summary>
internal sealed class SlidesForm : Form
{
    static readonly Lazy<string> BridgeScript = new(() =>
    {
        using var stream = typeof(SlidesForm).Assembly.GetManifestResourceStream("HtmlPresenter.bridge.js")
            ?? throw new InvalidOperationException("bridge.js is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
    Rectangle placement;
    string? deckPath;

    public event Action<DeckInfo>? DeckLoaded;
    public event Action<int>? SlideChanged;

    // No title bar in any layout, so sharing this window shows only the slides. The app positions it.
    public SlidesForm()
    {
        Text = "HTML Presenter";
        Icon = Theme.Icon;
        BackColor = Color.Black;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Controls.Add(web);
    }

    public async Task OpenAsync(string path)
    {
        var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
        var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Folder, "WebView2"), options);
        await web.EnsureCoreWebView2Async(environment);

        var core = web.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.DocumentTitleChanged += (_, _) => Text = core.DocumentTitle;
        core.WebMessageReceived += OnWebMessage;
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            OpenExternally(e.Uri);
        };
        core.NavigationStarting += (_, e) =>
        {
            if (IsDeck(e.Uri)) return;
            e.Cancel = true;
            OpenExternally(e.Uri);
        };
        await core.AddScriptToExecuteOnDocumentCreatedAsync(BridgeScript.Value);

        deckPath = new Uri(path).GetLeftPart(UriPartial.Path);
        core.Navigate(new Uri(path).AbsoluteUri);
    }

    public void Next() => Run("next()");
    public void Previous() => Run("previous()");
    public void GoTo(int index) => Run($"go({index})");
    public void Key(string key) => Run($"key({JsonSerializer.Serialize(key)})");

    /// <summary>A whole screen (full screen) or, with a single screen, the part left of the notes.</summary>
    public void Place(Rectangle bounds)
    {
        placement = bounds;
        WindowState = FormWindowState.Normal;
        Bounds = bounds;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = placement;
    }

    // Moving between screens with different scaling must not shrink or grow the window.
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Bounds = placement;
    }

    void Run(string call)
    {
        if (web.CoreWebView2 is not null) _ = web.ExecuteScriptAsync($"window.__presenter && window.__presenter.{call}");
    }

    void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var json = JsonDocument.Parse(e.WebMessageAsJson);
        var message = json.RootElement;
        switch (message.GetProperty("type").GetString())
        {
            case "deck":
                DeckLoaded?.Invoke(new DeckInfo(
                    message.GetProperty("count").GetInt32(), Strings(message, "titles"), Strings(message, "notes")));
                break;
            case "slide":
                SlideChanged?.Invoke(message.GetProperty("index").GetInt32());
                break;
        }
    }

    static string[] Strings(JsonElement message, string name) =>
        message.GetProperty(name).EnumerateArray().Select(item => item.GetString() ?? "").ToArray();

    bool IsDeck(string uri) =>
        deckPath is null || (Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.GetLeftPart(UriPartial.Path) == deckPath);

    // Links in a deck open in the normal browser, so the presentation never navigates away.
    static void OpenExternally(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || parsed.Scheme is not ("http" or "https" or "mailto")) return;
        try
        {
            Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No default browser: the link simply does nothing.
        }
    }
}
