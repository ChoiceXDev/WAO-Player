namespace WaoPlayer;

internal static class Changelog
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new("1.0.0",
        [
            "Erste Version mit Senderwahl, Stream, DJ, Track, Playlist, Lautstärke und Ausgabegerät",
            "WAO-Login, Grüße und Wünsche",
            "Installer für die Weitergabe, .NET ist enthalten"
        ])
    ];
}

internal sealed record ChangelogEntry(string Version, IReadOnlyList<string> Items);
