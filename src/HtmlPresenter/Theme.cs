using System.Runtime.InteropServices;

namespace HtmlPresenter;

/// <summary>The black theme shared by the app's windows, and its icon (drawn by tools\make-icon.ps1).</summary>
internal static class Theme
{
    public static readonly Color Background = Color.Black;
    public static readonly Color Surface = Color.FromArgb(14, 14, 16);
    public static readonly Color ButtonFill = Color.FromArgb(28, 28, 32);
    public static readonly Color ButtonHover = Color.FromArgb(44, 44, 50);
    public static readonly Color Border = Color.FromArgb(52, 52, 58);
    public static readonly Color Accent = Color.FromArgb(80, 180, 255);
    public static readonly Color Text = Color.FromArgb(236, 236, 240);
    public static readonly Color Muted = Color.FromArgb(150, 150, 160);
    public static readonly Color Error = Color.FromArgb(255, 107, 122);

    public static Icon Icon { get; } = LoadIcon();

    /// <summary>Black title bar (Windows 11) or dark title bar (Windows 10).</summary>
    public static void UseDarkTitleBar(Form form)
    {
        var on = 1;
        DwmSetWindowAttribute(form.Handle, UseImmersiveDarkMode, ref on, sizeof(int));
        var black = 0;
        DwmSetWindowAttribute(form.Handle, CaptionColor, ref black, sizeof(int));
    }

    /// <summary>Dark scroll bars for standard controls such as a multiline TextBox.</summary>
    public static void UseDarkScrollBars(Control control) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);

    static Icon LoadIcon()
    {
        using var stream = typeof(Theme).Assembly.GetManifestResourceStream("HtmlPresenter.app.ico")
            ?? throw new InvalidOperationException("app.ico is missing from the build.");
        return new Icon(stream);
    }

    const int UseImmersiveDarkMode = 20;
    const int CaptionColor = 35;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr window, string appName, string? idList);
}
