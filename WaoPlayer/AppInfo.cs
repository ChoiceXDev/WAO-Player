using System.Reflection;

namespace WaoPlayer;

internal static class AppInfo
{
    public static string Version
    {
        get
        {
            var informational = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                var plus = informational.IndexOf('+');
                return plus >= 0 ? informational[..plus] : informational;
            }

            return Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.3";
        }
    }

    public static string ProductName => "ChoiceX - We aRe oNe - Player";
    public static string Credits => "ChoiceX";
    public static string Copyright => "© 2026 ChoiceX";
    public static string FooterText => $"{ProductName} {Version}  ·  {Credits}  ·  {Copyright}";
}
