using System.Net;
using System.Text.RegularExpressions;
using WaoPlayer.Models;

namespace WaoPlayer.Services;

internal sealed class TrackSearchService : IDisposable
{
    private static readonly Regex SuggestRegex = new(
        @"<div\s+class=""autosuggest""\s+data-artist=""(?<artist>[^""]*)"">(?<title>[\s\S]*?)</div>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly HttpClient _httpClient;

    public TrackSearchService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("WAO-Player/1.3");
    }

    public async Task<IReadOnlyList<TrackSuggestion>> SearchAsync(Station station, string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 3)
        {
            return [];
        }

        var url = station.BaseUrl +
                  "/index.php?option=com_broadcast&task=manager.release.searchTrack&title=" +
                  Uri.EscapeDataString(query.Trim()) +
                  "&format=raw";

        using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return [];
        }

        var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var results = new List<TrackSuggestion>();
        foreach (Match match in SuggestRegex.Matches(html))
        {
            var artist = WebUtility.HtmlDecode(match.Groups["artist"].Value).Trim();
            var title = WebUtility.HtmlDecode(Regex.Replace(match.Groups["title"].Value, "<.*?>", "")).Trim();
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
            {
                continue;
            }

            results.Add(new TrackSuggestion(artist, title));
        }

        return results;
    }

    public void Dispose() => _httpClient.Dispose();
}

internal sealed record TrackSuggestion(string Artist, string Title)
{
    public string Display => string.IsNullOrWhiteSpace(Artist) ? Title : $"{Artist} - {Title}";
}
