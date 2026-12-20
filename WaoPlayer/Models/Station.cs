namespace WaoPlayer.Models;

internal sealed class Station
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Host { get; init; }
    public required string StreamUrl { get; init; }
    public required Color Accent { get; init; }
    public required string LogoFileName { get; init; }
    public required string StyleHint { get; init; }
    public required string TwitchChannel { get; init; }

    public string BaseUrl => $"https://{Host}";
    public string TwitchUrl => $"https://www.twitch.tv/{TwitchChannel}";

    public static IReadOnlyList<Station> All { get; } =
    [
        new Station
        {
            Id = "technobase.fm",
            DisplayName = "TechnoBase.FM",
            Host = "www.technobase.fm",
            StreamUrl = "https://listen.technobase.fm/tunein-mp3",
            Accent = Color.FromArgb(0xFF, 0xC6, 0x00),
            LogoFileName = "logo-technobase.fm.png",
            StyleHint = "HandsUp / Dance / Hypertechno",
            TwitchChannel = "technobase_fm"
        },
        new Station
        {
            Id = "housetime.fm",
            DisplayName = "HouseTime.FM",
            Host = "www.housetime.fm",
            StreamUrl = "https://listen.housetime.fm/tunein-mp3",
            Accent = Color.FromArgb(0xEC, 0x19, 0xCC),
            LogoFileName = "logo-housetime.fm.png",
            StyleHint = "EDM / Bigroom / House",
            TwitchChannel = "housetimefm"
        },
        new Station
        {
            Id = "hardbase.fm",
            DisplayName = "HardBase.FM",
            Host = "www.hardbase.fm",
            StreamUrl = "https://listen.hardbase.fm/tunein-mp3",
            Accent = Color.FromArgb(0x2A, 0x83, 0xFD),
            LogoFileName = "logo-hardbase.fm.png",
            StyleHint = "Euphoric / Raw / Early",
            TwitchChannel = "hardbasefm"
        },
        new Station
        {
            Id = "trancebase.fm",
            DisplayName = "TranceBase.FM",
            Host = "www.trancebase.fm",
            StreamUrl = "https://listen.trancebase.fm/tunein-mp3",
            Accent = Color.FromArgb(0x20, 0xD6, 0x17),
            LogoFileName = "logo-trancebase.fm.png",
            StyleHint = "Uplifting / Progressive / Hard Trance",
            TwitchChannel = "trancebasefm"
        }
    ];
}
