using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using WaoPlayer.Models;

namespace WaoPlayer.Services;

internal sealed class RadioMetadataService : IDisposable
{
    private static readonly Regex ScheduleItemSplit = new(
        @"itemprop=""itemListElement""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ScheduleImageRegex = new(
        @"src=""(?<url>/content/cache/sendeplan/(?<id>\d+)/[^""]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex ProfileLinkRegex = new(
        @"href=""(?<url>/user/beschreibung\?user=\d+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex ProfileImageTagRegex = new(
        @"<img\b[^>]*>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ProfileArticleRegex = new(
        @"<article\b[^>]*class=""[^""]*userattribute-page[^""]*""[^>]*>[\s\S]*?</article>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly HttpClient _httpClient;
    private readonly Dictionary<string, string?> _profileImageCache = new(StringComparer.OrdinalIgnoreCase);

    public RadioMetadataService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("WAO-Player/1.2");
    }

    public async Task<RadioSnapshot> GetSnapshotAsync(Station station, CancellationToken cancellationToken)
    {
        var playTask = GetJsonAsync(station, $"/index.php?option=com_broadcast&task=current.playhistory&format=json&station={Uri.EscapeDataString(station.Id)}", cancellationToken);
        var scheduleTask = GetJsonAsync(station, "/sendeplan?format=json", cancellationToken);
        var tracksTask = GetJsonAsync(station, "/trackliste?format=json", cancellationToken);
        var htmlTask = GetHtmlAsync(station, "/sendeplan", cancellationToken);

        await Task.WhenAll(playTask, scheduleTask, tracksTask, htmlTask).ConfigureAwait(false);

        using var playDoc = await playTask.ConfigureAwait(false);
        using var scheduleDoc = await scheduleTask.ConfigureAwait(false);
        using var tracksDoc = await tracksTask.ConfigureAwait(false);
        var scheduleHtml = await htmlTask.ConfigureAwait(false);
        var htmlShows = ParseScheduleHtml(station, scheduleHtml);

        var playData = playDoc.RootElement.GetProperty("data");
        var currentTrack = ParseCurrentTrack(station, playData, tracksDoc.RootElement);
        var live = ParseLive(station, playData);
        var shows = ParseShows(station, scheduleDoc.RootElement, htmlShows);
        var nowUtc = DateTime.UtcNow;
        var currentShow = shows.FirstOrDefault(show => nowUtc >= show.StartUtc && nowUtc < show.EndUtc);
        var nextShow = shows.FirstOrDefault(show => show.StartUtc > nowUtc);
        var recent = ParseRecentTracks(station, tracksDoc.RootElement);

        var isLive = live.IsLive || currentShow is not null;
        var djName = FirstNonEmpty(live.DjName, currentShow?.DjName);
        var showName = FirstNonEmpty(live.ShowName, currentShow?.ShowName);
        var genre = currentShow?.Genre ?? "";
        var djImage = live.DjImageUrl;

        if (string.IsNullOrWhiteSpace(djImage) && currentShow is not null)
        {
            djImage = FirstNonEmpty(currentShow.DjImageUrl, currentShow.GraphicUrl);
        }

        var djProfile = FirstNonEmpty(live.ProfileUrl, currentShow?.DjProfileUrl);
        string? nextDjImage = nextShow?.DjImageUrl;
        if (nextShow is not null && string.IsNullOrWhiteSpace(nextDjImage))
        {
            nextDjImage = await ResolveProfileImageAsync(station, nextShow.DjProfileUrl, nextShow.DjName, cancellationToken).ConfigureAwait(false);
        }

        return new RadioSnapshot
        {
            IsLive = isLive && !string.IsNullOrWhiteSpace(djName),
            StatusText = isLive && !string.IsNullOrWhiteSpace(djName) ? "Live on Air" : "Playlist",
            DjName = djName,
            ShowName = showName,
            Genre = genre,
            DjImageUrl = djImage,
            DjProfileUrl = string.IsNullOrWhiteSpace(djProfile) ? null : djProfile,
            LiveUntilLocal = isLive && !string.IsNullOrWhiteSpace(djName) && currentShow is not null
                ? currentShow.EndUtc.ToLocalTime()
                : null,
            CurrentTrack = currentTrack,
            NextShow = nextShow is null
                ? null
                : new ShowInfo
                {
                    DjName = nextShow.DjName,
                    ShowName = nextShow.ShowName,
                    Genre = nextShow.Genre,
                    StartLocal = nextShow.StartUtc.ToLocalTime(),
                    EndLocal = nextShow.EndUtc.ToLocalTime(),
                    DjImageUrl = string.IsNullOrWhiteSpace(nextDjImage) ? null : nextDjImage,
                    DjProfileUrl = nextShow.DjProfileUrl
                },
            RecentTracks = recent
        };
    }

    public async Task<Image?> LoadImageAsync(string? url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        try
        {
            var bytes = await _httpClient.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
            using var stream = new MemoryStream(bytes);
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch
        {
            return null;
        }
    }

    private async Task<JsonDocument> GetJsonAsync(Station station, string relativeUrl, CancellationToken cancellationToken)
    {
        var url = station.BaseUrl + relativeUrl;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> ResolveProfileImageAsync(
        Station station,
        string? profileUrl,
        string djName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(profileUrl))
        {
            return null;
        }

        if (_profileImageCache.TryGetValue(profileUrl, out var cached))
        {
            return cached;
        }

        var html = await GetHtmlAsync(station, profileUrl.StartsWith(station.BaseUrl, StringComparison.OrdinalIgnoreCase)
            ? profileUrl[station.BaseUrl.Length..]
            : profileUrl, cancellationToken).ConfigureAwait(false);

        var image = ExtractProfileImage(station, html, djName);
        _profileImageCache[profileUrl] = image;
        return image;
    }

    private static string? ExtractProfileImage(Station station, string html, string djName)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var article = ProfileArticleRegex.Match(html);
        var searchHtml = article.Success ? article.Value : html;

        string? portrait = null;
        string? fallback = null;
        foreach (Match match in ProfileImageTagRegex.Matches(searchHtml))
        {
            var tag = match.Value;
            var src = ReadHtmlAttribute(tag, "src");
            var alt = ReadHtmlAttribute(tag, "alt");
            if (string.IsNullOrWhiteSpace(src))
            {
                continue;
            }

            var decodedSrc = System.Net.WebUtility.HtmlDecode(src);
            var width = ReadHtmlAttribute(tag, "width");
            var isPortrait = string.Equals(width, "290", StringComparison.Ordinal);
            var isLiveWidget = string.Equals(width, "100", StringComparison.Ordinal);
            var looksLikeProfile =
                decodedSrc.Contains("userattribute", StringComparison.OrdinalIgnoreCase) ||
                decodedSrc.Contains("com_image", StringComparison.OrdinalIgnoreCase) ||
                decodedSrc.Contains("benutzer", StringComparison.OrdinalIgnoreCase) ||
                isPortrait;

            if (!looksLikeProfile || isLiveWidget)
            {
                continue;
            }

            var absolute = ToAbsoluteUrl(station, decodedSrc);
            if (NamesMatch(alt, djName))
            {
                return absolute;
            }

            if (isPortrait)
            {
                portrait ??= absolute;
            }

            fallback ??= absolute;
        }

        return portrait ?? fallback;
    }

    private static bool NamesMatch(string left, string right)
    {
        var normalizedLeft = NormalizeName(left);
        var normalizedRight = NormalizeName(right);
        return normalizedLeft.Length > 0 &&
               string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        return Regex.Replace(System.Net.WebUtility.HtmlDecode(value).Trim(), @"\s+", "");
    }

    private static string ReadHtmlAttribute(string tag, string name)
    {
        var match = Regex.Match(tag, name + @"\s*=\s*""(?<value>[^""]*)""", RegexOptions.IgnoreCase);
        return match.Success ? System.Net.WebUtility.HtmlDecode(match.Groups["value"].Value) : "";
    }

    private async Task<string> GetHtmlAsync(Station station, string relativeUrl, CancellationToken cancellationToken)
    {
        try
        {
            var url = relativeUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? relativeUrl
                : station.BaseUrl + relativeUrl;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("text/html");
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return "";
            }

            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return "";
        }
    }

    private static TrackInfo ParseCurrentTrack(Station station, JsonElement playData, JsonElement tracksRoot)
    {
        var title = GetString(playData, "title");
        var artist = GetString(playData, "artist");
        var remix = GetString(playData, "remix");
        string? cover = null;

        if (tracksRoot.TryGetProperty("data", out var data) &&
            data.TryGetProperty("items", out var items) &&
            items.ValueKind == JsonValueKind.Array &&
            items.GetArrayLength() > 0)
        {
            cover = ExtractTrackCover(station, items[0]);
        }

        if (string.IsNullOrWhiteSpace(cover))
        {
            cover = station.BaseUrl + "/images/site/weareone_fire_220_220.jpg";
        }

        return new TrackInfo
        {
            Title = title,
            Artist = artist,
            Remix = remix,
            CoverUrl = cover
        };
    }

    private static LiveInfo ParseLive(Station station, JsonElement playData)
    {
        if (!playData.TryGetProperty("liveBroadcast", out var live) || live.ValueKind != JsonValueKind.Object)
        {
            return new LiveInfo(false, "", "", null, null);
        }

        var onAir = live.TryGetProperty("onAir", out var onAirEl) && onAirEl.ValueKind == JsonValueKind.True;
        var imageSrc = GetString(live, "imageSrc");
        var profileLink = GetString(live, "profileLink");
        return new LiveInfo(
            onAir,
            GetString(live, "nickName"),
            GetString(live, "showName"),
            ToAbsoluteUrl(station, imageSrc),
            ToAbsoluteUrl(station, profileLink));
    }

    private static List<ParsedShow> ParseShows(
        Station station,
        JsonElement scheduleRoot,
        IReadOnlyDictionary<int, HtmlShowArt> htmlShows)
    {
        var result = new List<ParsedShow>();
        if (!scheduleRoot.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (!TryParseUtc(GetString(item, "startDate"), out var start) ||
                !TryParseUtc(GetString(item, "endDate"), out var end))
            {
                continue;
            }

            var id = GetInt(item, "id");
            htmlShows.TryGetValue(id, out var htmlArt);

            var djName = "";
            string? djImage = null;
            string? djScheduleImage = null;
            if (item.TryGetProperty("dj", out var dj) && dj.ValueKind == JsonValueKind.Object)
            {
                djName = GetString(dj, "title");
                djImage = ToAbsoluteUrl(station, ExtractDjProfileImage(dj));
                djScheduleImage = ToAbsoluteUrl(station, ExtractScheduleImage(dj));
            }

            var genre = "";
            if (item.TryGetProperty("category", out var category) && category.ValueKind == JsonValueKind.Object)
            {
                genre = GetString(category, "title");
            }

            var jsonGraphic = FirstNonEmpty(
                ToAbsoluteUrl(station, ExtractImagePath(item, "image2")),
                ToAbsoluteUrl(station, ExtractImagePath(item, "image")),
                ToAbsoluteUrl(station, ResolveShowScheduleImage(item, djScheduleImage)),
                djScheduleImage);

            var graphic = FirstNonEmpty(jsonGraphic, htmlArt?.GraphicUrl);
            var graphicFallback = htmlArt?.GraphicUrl;
            if (string.Equals(graphic, graphicFallback, StringComparison.OrdinalIgnoreCase))
            {
                graphicFallback = null;
            }
            var profile = htmlArt?.ProfileUrl;

            result.Add(new ParsedShow(
                id,
                GetString(item, "title"),
                djName,
                genre,
                start,
                end,
                djImage,
                string.IsNullOrWhiteSpace(graphic) ? null : graphic,
                graphicFallback,
                profile));
        }

        return result
            .OrderBy(show => show.StartUtc)
            .ToList();
    }

    private static Dictionary<int, HtmlShowArt> ParseScheduleHtml(Station station, string html)
    {
        var result = new Dictionary<int, HtmlShowArt>();
        if (string.IsNullOrWhiteSpace(html))
        {
            return result;
        }

        var blocks = ScheduleItemSplit.Split(html);
        foreach (var block in blocks.Skip(1))
        {
            var imageMatch = ScheduleImageRegex.Match(block);
            if (!imageMatch.Success || !int.TryParse(imageMatch.Groups["id"].Value, out var id))
            {
                continue;
            }

            var profileMatch = ProfileLinkRegex.Match(block);
            result[id] = new HtmlShowArt(
                ToAbsoluteUrl(station, imageMatch.Groups["url"].Value),
                profileMatch.Success ? ToAbsoluteUrl(station, profileMatch.Groups["url"].Value) : null);
        }

        return result;
    }

    private static IReadOnlyList<TrackInfo> ParseRecentTracks(Station station, JsonElement tracksRoot)
    {
        var tracks = new List<TrackInfo>();
        if (!tracksRoot.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
        {
            return tracks;
        }

        var skipFirst = items.GetArrayLength() > 0;
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            if (skipFirst && index == 0)
            {
                index++;
                continue;
            }

            DateTime? airLocal = null;
            if (TryParseUtc(GetString(item, "airtime"), out var airUtc))
            {
                airLocal = airUtc.ToLocalTime();
            }

            tracks.Add(new TrackInfo
            {
                Title = GetString(item, "title"),
                Artist = GetString(item, "artist"),
                Remix = GetString(item, "remix"),
                CoverUrl = ExtractTrackCover(station, item),
                AirTimeLocal = airLocal
            });

            if (tracks.Count == 5)
            {
                break;
            }

            index++;
        }

        return tracks;
    }

    private static string? ExtractTrackCover(Station station, JsonElement item)
    {
        if (!item.TryGetProperty("releaseid", out var release) || release.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var path = ExtractImagePath(release, "image");
        return ToAbsoluteUrl(station, path);
    }

    private static string? ResolveShowScheduleImage(JsonElement item, string? djScheduleImage)
    {
        var raw = ExtractImagePath(item, "scheduleImage");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return djScheduleImage;
        }

        if (raw is "scheduleImage1" or "scheduleImage2" or "scheduleImage" or "image")
        {
            return djScheduleImage;
        }

        return LooksLikeImagePath(raw) ? raw : djScheduleImage;
    }

    private static bool LooksLikeImagePath(string value)
    {
        return value.Contains('/') ||
               value.Contains('\\') ||
               value.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("{", StringComparison.Ordinal);
    }

    private static string? ExtractDjProfileImage(JsonElement dj)
    {
        return ExtractImagePath(dj, "image");
    }

    private static string? ExtractScheduleImage(JsonElement dj)
    {
        foreach (var key in new[] { "scheduleImage1", "scheduleImage2", "scheduleImage" })
        {
            var path = ExtractImagePath(dj, key);
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }
        }

        return null;
    }

    private static string? ExtractImagePath(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var image) || image.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (image.ValueKind == JsonValueKind.Object)
        {
            var cropped = GetString(image, "cropped");
            return string.IsNullOrWhiteSpace(cropped) ? GetString(image, "path") : cropped;
        }

        if (image.ValueKind == JsonValueKind.True || image.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        if (image.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var raw = image.GetString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (raw.StartsWith("{", StringComparison.Ordinal))
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                var cropped = GetString(doc.RootElement, "cropped");
                return string.IsNullOrWhiteSpace(cropped) ? GetString(doc.RootElement, "path") : cropped;
            }
            catch
            {
                return null;
            }
        }

        return raw;
    }

    private static string? ToAbsoluteUrl(Station station, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        if (!path.StartsWith('/'))
        {
            path = "/" + path;
        }

        return station.BaseUrl + path;
    }

    private static bool TryParseUtc(string value, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc))
        {
            return true;
        }

        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc);
    }

    private static string GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
    }

    private static int GetInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        return int.TryParse(value.ToString(), out var parsed) ? parsed : 0;
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return "";
    }

    public void Dispose() => _httpClient.Dispose();

    private readonly record struct LiveInfo(bool IsLive, string DjName, string ShowName, string? DjImageUrl, string? ProfileUrl);

    private sealed record HtmlShowArt(string? GraphicUrl, string? ProfileUrl);

    private sealed record ParsedShow(
        int Id,
        string ShowName,
        string DjName,
        string Genre,
        DateTime StartUtc,
        DateTime EndUtc,
        string? DjImageUrl,
        string? GraphicUrl,
        string? GraphicFallbackUrl,
        string? DjProfileUrl);
}
