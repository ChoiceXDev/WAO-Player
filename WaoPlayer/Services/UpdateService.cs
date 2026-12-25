using System.Diagnostics;
using System.Text.Json;

namespace WaoPlayer.Services;

internal sealed class UpdateInfo
{
    public required string Version { get; init; }
    public required string DownloadUrl { get; init; }
    public required string AssetName { get; init; }
    public string ReleaseName { get; init; } = "";
}

internal sealed class UpdateService : IDisposable
{
    private static readonly string[] SetupPrefixes = ["ChoiceX-We-aRe-oNe-Player-Setup", "We-aRe-oNe-Player-Setup", "WAO-Player-Setup"];

    private readonly HttpClient _httpClient;
    private readonly UpdateConfig _config;

    public UpdateService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("WeAreOne-Player/" + AppInfo.Version);
        _config = UpdateConfig.Load();
    }

    public async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken)
    {
        if (!_config.IsConfigured)
        {
            return null;
        }

        var url = $"https://api.github.com/repos/{_config.Owner}/{_config.Repo}/releases/latest";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "" : "";
        var version = NormalizeVersion(tag);
        if (string.IsNullOrWhiteSpace(version) || !IsNewer(version, AppInfo.Version))
        {
            return null;
        }

        var asset = FindSetupAsset(root);
        if (asset is null)
        {
            return null;
        }

        return new UpdateInfo
        {
            Version = version,
            DownloadUrl = asset.Value.Url,
            AssetName = asset.Value.Name,
            ReleaseName = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? version : version
        };
    }

    public async Task DownloadAndRestartAsync(UpdateInfo update, CancellationToken cancellationToken)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "WaoPlayerUpdate");
        Directory.CreateDirectory(tempRoot);
        var setupPath = Path.Combine(tempRoot, update.AssetName);

        using (var response = await _httpClient.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = File.Create(setupPath);
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }

        // The installer relaunches the player after a silent install.
        Process.Start(new ProcessStartInfo
        {
            FileName = setupPath,
            Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
            UseShellExecute = true,
            WorkingDirectory = tempRoot
        });

        Application.Exit();
    }

    public void Dispose() => _httpClient.Dispose();

    private static (string Name, string Url)? FindSetupAsset(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? "" : "";
            if (SetupPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) &&
                name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                asset.TryGetProperty("browser_download_url", out var urlEl) &&
                urlEl.GetString() is { Length: > 0 } url)
            {
                return (name, url);
            }
        }

        return null;
    }

    private static string NormalizeVersion(string tag)
    {
        var value = tag.Trim();
        if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            value = value[1..];
        }

        return value;
    }

    private static bool IsNewer(string latest, string current)
    {
        if (!Version.TryParse(NormalizeVersion(latest), out var latestVersion) ||
            !Version.TryParse(NormalizeVersion(current), out var currentVersion))
        {
            return false;
        }

        return latestVersion > currentVersion;
    }
}

internal sealed class UpdateConfig
{
    public string Owner { get; init; } = "";
    public string Repo { get; init; } = "";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Owner) && !string.IsNullOrWhiteSpace(Repo);

    public static UpdateConfig Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "update-config.json");
        if (!File.Exists(path))
        {
            return new UpdateConfig();
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<UpdateConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new UpdateConfig();
        }
        catch
        {
            return new UpdateConfig();
        }
    }
}
