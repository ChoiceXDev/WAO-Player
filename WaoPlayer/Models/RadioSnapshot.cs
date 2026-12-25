namespace WaoPlayer.Models;

internal sealed class TrackInfo
{
    public string Artist { get; init; } = "";
    public string Title { get; init; } = "";
    public string Remix { get; init; } = "";
    public string? CoverUrl { get; init; }
    public DateTime? AirTimeLocal { get; init; }

    public string DisplayTitle
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Remix))
            {
                return Title;
            }

            return $"{Title} ({Remix})";
        }
    }

    public string DisplayLine
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Artist) && string.IsNullOrWhiteSpace(Title))
            {
                return "n. a.";
            }

            if (string.IsNullOrWhiteSpace(Artist))
            {
                return DisplayTitle;
            }

            return $"{Artist} – {DisplayTitle}";
        }
    }
}

internal sealed class ShowInfo
{
    public string DjName { get; init; } = "";
    public string ShowName { get; init; } = "";
    public string Genre { get; init; } = "";
    public DateTime StartLocal { get; init; }
    public DateTime EndLocal { get; init; }
    public string? DjImageUrl { get; init; }
    public string? DjProfileUrl { get; init; }
}

internal sealed class RadioSnapshot
{
    public bool IsLive { get; init; }
    public string StatusText { get; init; } = "Playlist";
    public string DjName { get; init; } = "";
    public string ShowName { get; init; } = "";
    public string Genre { get; init; } = "";
    public string? DjImageUrl { get; init; }
    public string? DjProfileUrl { get; init; }
    public DateTime? LiveUntilLocal { get; init; }
    public TrackInfo CurrentTrack { get; init; } = new();
    public ShowInfo? NextShow { get; init; }
    public IReadOnlyList<TrackInfo> RecentTracks { get; init; } = [];
}
