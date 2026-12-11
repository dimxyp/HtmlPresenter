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

    const int ResizeBorder = 8;
    const int WmNcHitTest = 0x84;
    const int HtClient = 1;
    const int HtRight = 11;

    readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
    Rectangle placement;
    bool resizable;
    bool fullScreen;
    string? deckPath;

    public event Action<DeckInfo>? DeckLoaded;
    public event Action<int>? SlideChanged;
    public event Action<string>? CommandReceived;
    public event Action? Resized;

    public bool IsFullScreen => fullScreen;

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
        // The deck's own full screen (e.g. its F key) fills the whole screen, not just this window.
        core.ContainsFullScreenElementChanged += (_, _) => SetFullScreen(core.ContainsFullScreenElement);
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

    /// <summary>
    /// Where the slides go when not full screen: a whole screen, or with a single screen the part left of
    /// the notes. In that case the right edge can be dragged to move the split.
    /// </summary>
    public void Place(Rectangle bounds, bool resizable)
    {
        placement = bounds;
        this.resizable = resizable;
        ApplyBounds();
    }

    public void SetFullScreen(bool on)
    {
        if (fullScreen == on) return;
        fullScreen = on;
        ApplyBounds();
        if (on) FocusSlides();
        // Leaving full screen with F11 or Esc also ends the deck's own full screen, so its F key works next time.
        else if (web.CoreWebView2 is not null) _ = web.ExecuteScriptAsync("document.fullscreenElement && document.exitFullscreen()");
    }

    public void FocusSlides()
    {
        Activate();
        web.Focus();
    }

    void ApplyBounds()
    {
        WindowState = FormWindowState.Normal;
        // A thin black strip right of the slides is the resize handle of this window without a title bar.
        Padding = resizable && !fullScreen ? new Padding(0, 0, ResizeBorder, 0) : Padding.Empty;
        Bounds = fullScreen ? Screen.FromRectangle(placement).Bounds : placement;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyBounds();
    }

    // Moving between screens with different scaling must not shrink or grow the window.
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyBounds();
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        if (fullScreen || !resizable || Bounds == placement) return;
        placement = Bounds;
        Resized?.Invoke();
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WmNcHitTest || !resizable || fullScreen || m.Result != HtClient) return;
        var screenX = unchecked((short)(long)m.LParam);
        if (screenX >= Bounds.Right - ResizeBorder) m.Result = HtRight;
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
            case "command":
                CommandReceived?.Invoke(message.GetProperty("name").GetString() ?? "");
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
