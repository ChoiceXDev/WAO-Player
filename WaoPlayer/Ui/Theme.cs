namespace WaoPlayer.Ui;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(12, 12, 16);
    public static readonly Color Surface = Color.FromArgb(22, 22, 28);
    public static readonly Color SurfaceAlt = Color.FromArgb(30, 30, 38);
    public static readonly Color Border = Color.FromArgb(48, 48, 60);
    public static readonly Color TextPrimary = Color.FromArgb(245, 245, 248);
    public static readonly Color TextMuted = Color.FromArgb(164, 164, 176);
    public static readonly Color Danger = Color.FromArgb(255, 92, 92);

    public static Font TitleFont { get; } = new("Segoe UI Semibold", 22f, FontStyle.Bold);
    public static Font HeadingFont { get; } = new("Segoe UI Semibold", 13f, FontStyle.Bold);
    public static Font BodyFont { get; } = new("Segoe UI", 10.5f, FontStyle.Regular);
    public static Font SmallFont { get; } = new("Segoe UI", 9f, FontStyle.Regular);
    public static Font ButtonFont { get; } = new("Segoe UI Semibold", 10f, FontStyle.Bold);

    public static string AssetsDirectory
    {
        get
        {
            var besideBase = Path.Combine(AppContext.BaseDirectory, "Assets");
            if (Directory.Exists(besideBase))
            {
                return besideBase;
            }

            var exeDir = Path.GetDirectoryName(Environment.ProcessPath);
            if (!string.IsNullOrWhiteSpace(exeDir))
            {
                var besideExe = Path.Combine(exeDir, "Assets");
                if (Directory.Exists(besideExe))
                {
                    return besideExe;
                }
            }

            return besideBase;
        }
    }

    public static Image? LoadAssetImage(string fileName)
    {
        var path = Path.Combine(AssetsDirectory, fileName);
        if (!File.Exists(path))
        {
            return null;
        }

        using var stream = File.OpenRead(path);
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    public static Icon? LoadAppIcon()
    {
        var path = Path.Combine(AssetsDirectory, "wao-player.ico");
        if (File.Exists(path))
        {
            return new Icon(path);
        }

        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
            {
                return Icon.ExtractAssociatedIcon(exe);
            }
        }
        catch
        {
            // Fallback icon is optional.
        }

        return null;
    }
}
