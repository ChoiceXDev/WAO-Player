namespace WaoPlayer;

internal static class Changelog
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new("1.0.3",
        [
            "Die WAO-Anmeldung gilt für alle vier Stages.",
            "Gespeicherte Logins aus älteren Versionen werden entfernt, jede Person meldet sich selbst an."
        ]),
        new("1.0.2",
        [
            "Bei Nächste Show wird wieder das richtige DJ-Bild angezeigt."
        ])
    ];
}

internal sealed record ChangelogEntry(string Version, IReadOnlyList<string> Items);
