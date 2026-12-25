namespace WaoPlayer;

internal static class Changelog
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } = [];
}

internal sealed record ChangelogEntry(string Version, IReadOnlyList<string> Items);
