using System.Runtime.InteropServices;

namespace HtmlPresenter;

/// <summary>A connected screen with a stable identity, so choices can be remembered per screen setup.</summary>
internal sealed record Display(Screen Screen, string Id, int Number)
{
    public Rectangle Bounds => Screen.Bounds;
    public Rectangle WorkingArea => Screen.WorkingArea;
    public string Label => $"Screen {Number}  ({Bounds.Width} x {Bounds.Height})";

    public static List<Display> All() =>
        Screen.AllScreens
            .OrderBy(screen => screen.Bounds.Left).ThenBy(screen => screen.Bounds.Top)
            .Select((screen, index) => new Display(screen, MonitorId(screen), index + 1))
            .ToList();

    public static string SetupKey(IEnumerable<Display> displays) =>
        string.Join("|", displays.Select(display => display.Id).Order(StringComparer.OrdinalIgnoreCase));

    // The monitor's device interface path contains its model and connection, unlike "\\.\DISPLAY1", which Windows may renumber.
    static string MonitorId(Screen screen)
    {
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        return EnumDisplayDevices(screen.DeviceName, 0, ref device, GetDeviceInterfaceName) && device.DeviceId.Length > 0
            ? device.DeviceId
            : $"{screen.DeviceName}:{screen.Bounds.Width}x{screen.Bounds.Height}";
    }

    const uint GetDeviceInterfaceName = 1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);
}

internal sealed record Layout(Display Slides, Display Notes)
{
    public bool SingleScreen => Slides.Id == Notes.Id;
}
