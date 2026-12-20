using System.Text;
using System.Text.Json;
using WaoPlayer.Models;

namespace WaoPlayer.Services;

internal sealed class TwitchLiveService : IDisposable
{
    private readonly HttpClient _httpClient;

    public TwitchLiveService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("WAO-Player/1.3");
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Client-ID", "kimne78kx3ncx6brgo4mv6wki5h1ko");
    }

    public async Task<bool> IsLiveAsync(Station station, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(station.TwitchChannel))
        {
            return false;
        }

        var payload =
            "[{\"operationName\":\"UseLive\",\"variables\":{\"channelLogin\":\"" +
            station.TwitchChannel +
            "\"},\"query\":\"query UseLive($channelLogin: String!) { user(login: $channelLogin) { stream { id type } } }\"}]";

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await _httpClient.PostAsync("https://gql.twitch.tv/gql", content, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
        {
            root = root[0];
        }

        if (!root.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("user", out var user) ||
            user.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return false;
        }

        return user.TryGetProperty("stream", out var live) &&
               live.ValueKind == JsonValueKind.Object;
    }

    public void Dispose() => _httpClient.Dispose();
}
