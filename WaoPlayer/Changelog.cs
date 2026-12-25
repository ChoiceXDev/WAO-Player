namespace WaoPlayer;

internal static class Changelog
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new("1.0.2",
        [
            "Bei Nächste Show wird wieder das richtige DJ-Bild angezeigt."
        ])
    ];
}

internal sealed record ChangelogEntry(string Version, IReadOnlyList<string> Items);
