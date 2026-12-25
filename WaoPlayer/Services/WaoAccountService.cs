using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WaoPlayer.Models;

namespace WaoPlayer.Services;

internal sealed class WaoAccountService : IDisposable
{
    private static readonly Regex CsrfRegex = new(
        @"""csrf\.token""\s*:\s*""(?<token>[a-f0-9]{32})""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex HiddenTokenRegex = new(
        @"<input[^>]*type=""hidden""[^>]*name=""(?<token>[a-f0-9]{32})""[^>]*value=""1""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex FormRegex = new(
        @"<form[^>]*id=""greet-wishlist-form""[^>]*>[\s\S]*?</form>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex AttrRegex = new(
        @"(?<name>[a-zA-Z_:][-a-zA-Z0-9_:.]*)\s*=\s*""(?<value>[^""]*)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly Dictionary<string, StationSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly AccountStore _store = new();
    private string? _sessionEmail;
    private string? _sessionPassword;
    private bool _sessionRememberMe;

    public bool IsLoggedIn(Station station) =>
        _sessions.TryGetValue(station.Id, out var session) && session.LoggedIn;

    public string? GetDisplayName(Station station)
    {
        if (_sessions.TryGetValue(station.Id, out var session) && !string.IsNullOrWhiteSpace(session.DisplayName))
        {
            return session.DisplayName;
        }

        return _sessions.Values.Select(item => item.DisplayName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    public SavedAccount? GetSavedAccount() => _store.Load();

    public async Task EnsureSessionAsync(Station station, CancellationToken cancellationToken)
    {
        if (IsLoggedIn(station) && Station.All.All(IsLoggedIn))
        {
            return;
        }

        var email = _sessionEmail;
        var password = _sessionPassword;
        var rememberMe = _sessionRememberMe;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            var saved = _store.Load();
            if (saved is null || !saved.RememberMe)
            {
                return;
            }

            email = saved.Email;
            password = saved.Password;
            rememberMe = true;
        }

        try
        {
            await LoginAsync(station, email, password, rememberMe, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Saved login can expire; the user can sign in again.
        }
    }

    public async Task LoginAsync(Station station, string email, string password, bool rememberMe, CancellationToken cancellationToken)
    {
        await LoginStationAsync(station, email, password, rememberMe, cancellationToken).ConfigureAwait(false);

        foreach (var other in Station.All)
        {
            if (string.Equals(other.Id, station.Id, StringComparison.OrdinalIgnoreCase) || IsLoggedIn(other))
            {
                continue;
            }

            try
            {
                await LoginStationAsync(other, email, password, rememberMe, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Die aktuelle Stage ist angemeldet; die übrigen Stages folgen beim Wechsel.
            }
        }

        _sessionEmail = email;
        _sessionPassword = password;
        _sessionRememberMe = rememberMe;
        if (rememberMe)
        {
            _store.Save(new SavedAccount(email, password, true));
        }
        else
        {
            _store.Clear();
        }
    }

    public async Task LogoutAsync(Station station, CancellationToken cancellationToken)
    {
        foreach (var current in Station.All)
        {
            await LogoutStationAsync(current, cancellationToken).ConfigureAwait(false);
        }

        _sessionEmail = null;
        _sessionPassword = null;
        _sessionRememberMe = false;
        _store.Clear();
    }

    private async Task LoginStationAsync(Station station, string email, string password, bool rememberMe, CancellationToken cancellationToken)
    {
        var session = GetOrCreateSession(station);
        session.LoggedIn = false;
        session.DisplayName = null;

        var loginHtml = await GetStringAsync(session, station.BaseUrl + "/login", cancellationToken).ConfigureAwait(false);
        var token = ExtractCsrfToken(loginHtml);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Das Anmeldeformular konnte nicht gelesen werden.");
        }

        var fields = new Dictionary<string, string>
        {
            ["username"] = email,
            ["password"] = password,
            ["option"] = "com_users",
            ["task"] = "user.login",
            ["return"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("index.php")),
            [token] = "1"
        };
        if (rememberMe)
        {
            fields["remember"] = "yes";
        }

        using var content = new FormUrlEncodedContent(fields);
        using var response = await session.Client.PostAsync(station.BaseUrl + "/login", content, cancellationToken).ConfigureAwait(false);
        var resultHtml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!LooksLoggedIn(resultHtml))
        {
            var homeHtml = await GetStringAsync(session, station.BaseUrl + "/", cancellationToken).ConfigureAwait(false);
            if (!LooksLoggedIn(homeHtml))
            {
                throw new InvalidOperationException("Anmeldung fehlgeschlagen. Bitte E-Mail und Passwort prüfen.");
            }

            resultHtml = homeHtml;
        }

        session.LoggedIn = true;
        session.DisplayName = await LoadDisplayNameAsync(session, station, cancellationToken).ConfigureAwait(false);
    }

    private async Task LogoutStationAsync(Station station, CancellationToken cancellationToken)
    {
        if (!_sessions.TryGetValue(station.Id, out var session))
        {
            return;
        }

        try
        {
            var html = await GetStringAsync(session, station.BaseUrl + "/", cancellationToken).ConfigureAwait(false);
            var token = ExtractCsrfToken(html);
            var url = station.BaseUrl + "/index.php?option=com_users&task=user.logout";
            if (!string.IsNullOrWhiteSpace(token))
            {
                url += "&" + token + "=1";
            }

            using var response = await session.Client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Local logout still proceeds.
        }

        session.LoggedIn = false;
        session.DisplayName = null;
        session.ResetClient();
    }

    public async Task<string> SendWishAsync(
        Station station,
        string artist,
        string track,
        string message,
        CancellationToken cancellationToken)
    {
        if (!IsLoggedIn(station))
        {
            throw new InvalidOperationException("Bitte zuerst mit deinen WAO-Daten anmelden.");
        }

        var session = _sessions[station.Id];
        var html = await LoadGreetHtmlAsync(session, station, cancellationToken).ConfigureAwait(false);
        var form = ParseGreetForm(station, html);
        if (form is null)
        {
            throw new InvalidOperationException("Die Gruß- und Wunschbox ist gerade nicht verfügbar.");
        }

        // The website form labels zform[dj] as Artist. Name, nickname and other
        // profile data are attached by the server from the logged-in account.
        SetField(form.Fields, "zform[dj]", artist);
        SetField(form.Fields, "zform[releasetrack]", track);
        SetField(form.Fields, "zform[text]", message);
        SetField(form.Fields, "zform[station]", station.Id);

        var token = ExtractCsrfToken(html);
        if (!string.IsNullOrWhiteSpace(token) && !form.Fields.ContainsKey(token))
        {
            form.Fields[token] = "1";
        }

        var action = form.Action;
        action += action.Contains('?', StringComparison.Ordinal) ? "&format=json" : "?format=json";

        using var content = new FormUrlEncodedContent(form.Fields);
        using var response = await session.Client.PostAsync(action, content, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ReadResultMessage(body);
    }

    public void Dispose()
    {
        foreach (var session in _sessions.Values)
        {
            session.Dispose();
        }

        _sessions.Clear();
    }

    private StationSession GetOrCreateSession(Station station)
    {
        if (_sessions.TryGetValue(station.Id, out var existing))
        {
            return existing;
        }

        var created = new StationSession();
        _sessions[station.Id] = created;
        return created;
    }

    private static async Task<string> GetStringAsync(StationSession session, string url, CancellationToken cancellationToken)
    {
        using var response = await session.Client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<string> LoadDisplayNameAsync(
        StationSession session,
        Station station,
        CancellationToken cancellationToken)
    {
        try
        {
            var profileHtml = await GetStringAsync(session, station.BaseUrl + "/mein-profil", cancellationToken).ConfigureAwait(false);
            var fromForm = ReadProfileFormName(profileHtml);
            if (!string.IsNullOrWhiteSpace(fromForm))
            {
                return fromForm;
            }

            var userId = ReadFormValue(profileHtml, "zform[userid]");
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var publicHtml = await GetStringAsync(session, station.BaseUrl + "/user/beschreibung?user=" + userId, cancellationToken).ConfigureAwait(false);
                var fromPublic = ReadPublicProfileName(publicHtml);
                if (!string.IsNullOrWhiteSpace(fromPublic))
                {
                    return fromPublic;
                }
            }

            var ownHtml = await GetStringAsync(session, station.BaseUrl + "/user/beschreibung", cancellationToken).ConfigureAwait(false);
            var fromOwn = ReadPublicProfileName(ownHtml);
            if (!string.IsNullOrWhiteSpace(fromOwn))
            {
                return fromOwn;
            }
        }
        catch
        {
            // Keep the greeting empty if the profile page cannot be read.
        }

        return "";
    }

    private static string? ReadProfileFormName(string html)
    {
        if (IsLoginPage(html))
        {
            return null;
        }

        var nickname = ReadFormValue(html, "zform[nickname]");
        var firstName = ReadFormValue(html, "zform[firstname]");
        var lastName = ReadFormValue(html, "zform[lastname]");
        return FormatDisplayName(firstName, nickname, lastName);
    }

    private static string? ReadPublicProfileName(string html)
    {
        if (IsLoginPage(html))
        {
            return null;
        }

        var nickname = "";
        var profileMatch = Regex.Match(
            html,
            @"<div\s+class=""content"">\s*<h3\s+class=""title"">\s*(?<name>[\s\S]*?)\s*</h3>",
            RegexOptions.IgnoreCase);
        if (profileMatch.Success)
        {
            nickname = CleanText(profileMatch.Groups["name"].Value);
        }

        if (!IsUsableNickname(nickname))
        {
            nickname = "";
            foreach (Match match in Regex.Matches(html, @"<h3\s+class=""title"">\s*(?<name>[\s\S]*?)\s*</h3>", RegexOptions.IgnoreCase))
            {
                var candidate = CleanText(match.Groups["name"].Value);
                if (IsUsableNickname(candidate))
                {
                    nickname = candidate;
                    break;
                }
            }
        }

        var realName = "";
        var nameMatch = Regex.Match(html, @"<h4\s+class=""dj-name"">\s*(?<name>[\s\S]*?)\s*</h4>", RegexOptions.IgnoreCase);
        if (nameMatch.Success)
        {
            realName = CleanText(nameMatch.Groups["name"].Value);
        }

        SplitRealName(realName, out var firstName, out var lastName);
        return FormatDisplayName(firstName, nickname, lastName);
    }

    private static string? FormatDisplayName(string? firstName, string? nickname, string? lastName)
    {
        firstName = firstName?.Trim() ?? "";
        nickname = nickname?.Trim() ?? "";
        lastName = lastName?.Trim() ?? "";
        var hasName = firstName.Length > 0 || lastName.Length > 0;
        var parts = new List<string>();
        if (firstName.Length > 0)
        {
            parts.Add(firstName);
        }

        if (nickname.Length > 0)
        {
            parts.Add(hasName ? $"\"{nickname}\"" : nickname);
        }

        if (lastName.Length > 0)
        {
            parts.Add(lastName);
        }

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private static void SplitRealName(string realName, out string firstName, out string lastName)
    {
        firstName = "";
        lastName = "";
        if (string.IsNullOrWhiteSpace(realName))
        {
            return;
        }

        var parts = realName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        firstName = parts[0];
        if (parts.Length > 1)
        {
            lastName = parts[1];
        }
    }

    private static string? ReadFormValue(string html, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        foreach (Match match in Regex.Matches(html, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var attrs = ReadAttributes(match.Value);
            if (attrs.TryGetValue("name", out var name) &&
                string.Equals(name, fieldName, StringComparison.OrdinalIgnoreCase))
            {
                var value = attrs.GetValueOrDefault("value") ?? "";
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }

        return null;
    }

    private static bool IsLoginPage(string html) =>
        string.IsNullOrWhiteSpace(html) ||
        html.Contains("user.login", StringComparison.OrdinalIgnoreCase) &&
        html.Contains("login-page", StringComparison.OrdinalIgnoreCase);

    private static string CleanText(string raw) =>
        WebUtility.HtmlDecode(Regex.Replace(raw, "<.*?>", "")).Trim();

    private static bool IsUsableNickname(string? nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return false;
        }

        var upper = nickname.ToUpperInvariant();
        if (upper.Contains("VOL.", StringComparison.Ordinal) ||
            upper.Contains("OUT NOW", StringComparison.Ordinal) ||
            upper.Contains("BEST OF", StringComparison.Ordinal) ||
            upper.Contains("TECHNOBASE", StringComparison.Ordinal) ||
            upper.Contains("HARDBASE", StringComparison.Ordinal) ||
            upper.Contains("HOUSETIME", StringComparison.Ordinal) ||
            upper.Contains("TRANCEBASE", StringComparison.Ordinal))
        {
            return false;
        }

        return nickname is not ("Trackliste" or "Main" or "Community" or "Shop" or "Beschreibung");
    }

    private static bool LooksLoggedIn(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return false;
        }

        if (html.Contains("greet-wishlist-form", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (html.Contains("task=user.logout", StringComparison.OrdinalIgnoreCase) ||
            html.Contains("/logout", StringComparison.OrdinalIgnoreCase) ||
            html.Contains("Abmelden", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return html.Contains("user.login", StringComparison.OrdinalIgnoreCase) == false &&
               html.Contains("modlgn-username", StringComparison.OrdinalIgnoreCase) == false &&
               html.Contains("only-for-members", StringComparison.OrdinalIgnoreCase) == false;
    }

    private static string? ExtractCsrfToken(string html)
    {
        var match = CsrfRegex.Match(html);
        if (match.Success)
        {
            return match.Groups["token"].Value;
        }

        match = HiddenTokenRegex.Match(html);
        return match.Success ? match.Groups["token"].Value : null;
    }

    private static async Task<string> LoadGreetHtmlAsync(
        StationSession session,
        Station station,
        CancellationToken cancellationToken)
    {
        foreach (var path in new[] { "/", "/grusswunsch" })
        {
            var html = await GetStringAsync(session, station.BaseUrl + path, cancellationToken).ConfigureAwait(false);
            if (html.Contains("greet-wishlist-form", StringComparison.OrdinalIgnoreCase))
            {
                return html;
            }
        }

        return "";
    }

    private static GreetForm? ParseGreetForm(Station station, string html)
    {
        var formMatch = FormRegex.Match(html);
        if (!formMatch.Success)
        {
            return null;
        }

        var formHtml = formMatch.Value;
        var openTag = formHtml[..(formHtml.IndexOf('>') + 1)];
        var attrs = ReadAttributes(openTag);
        var action = attrs.TryGetValue("data-action", out var dataAction) && !string.IsNullOrWhiteSpace(dataAction)
            ? dataAction
            : attrs.GetValueOrDefault("action") ?? "/grusswunsch";
        var control = attrs.GetValueOrDefault("data-control") ?? "";

        if (!action.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            action = station.BaseUrl + (action.StartsWith('/') ? action : "/" + action);
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match input in Regex.Matches(formHtml, @"<(input|textarea|select)\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var inputAttrs = ReadAttributes(input.Value);
            if (!inputAttrs.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var type = inputAttrs.GetValueOrDefault("type") ?? "text";
            if (type is "submit" or "button" or "image" or "file")
            {
                continue;
            }

            fields[NormalizeFieldName(name, control)] = inputAttrs.GetValueOrDefault("value") ?? "";
        }

        foreach (Match area in Regex.Matches(formHtml, @"<textarea\b[^>]*name=""(?<name>[^""]+)""[^>]*>(?<value>[\s\S]*?)</textarea>", RegexOptions.IgnoreCase))
        {
            fields[NormalizeFieldName(area.Groups["name"].Value, control)] = WebUtility.HtmlDecode(area.Groups["value"].Value).Trim();
        }

        return new GreetForm(action, fields);
    }

    private static string NormalizeFieldName(string name, string control)
    {
        if (!string.IsNullOrWhiteSpace(control) &&
            name.StartsWith(control, StringComparison.OrdinalIgnoreCase))
        {
            return "zform" + name[control.Length..];
        }

        return name;
    }

    private static void SetField(Dictionary<string, string> fields, string name, string value)
    {
        fields[name] = value;
    }

    private static Dictionary<string, string> ReadAttributes(string tag)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in AttrRegex.Matches(tag))
        {
            result[match.Groups["name"].Value] = WebUtility.HtmlDecode(match.Groups["value"].Value);
        }

        return result;
    }

    private static string ReadResultMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("messages", out var messages) && messages.ValueKind == JsonValueKind.Object)
            {
                foreach (var key in new[] { "error", "warning", "message" })
                {
                    if (messages.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0)
                    {
                        return list[0].GetString() ?? "Die Nachricht wurde verarbeitet.";
                    }
                }
            }

            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                var text = message.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }

            if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
            {
                return "Die Nachricht konnte nicht gesendet werden.";
            }
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(body) && body.Length < 240 && !body.Contains('<'))
            {
                return body.Trim();
            }
        }

        return "Dein Gruß oder Wunsch wurde gesendet.";
    }

    private sealed class StationSession : IDisposable
    {
        public CookieContainer Cookies { get; private set; } = new();
        public HttpClient Client { get; private set; }
        public bool LoggedIn { get; set; }
        public string? DisplayName { get; set; }

        public StationSession()
        {
            Client = CreateClient(Cookies);
        }

        public void ResetClient()
        {
            Client.Dispose();
            Cookies = new CookieContainer();
            Client = CreateClient(Cookies);
        }

        public void Dispose() => Client.Dispose();

        private static HttpClient CreateClient(CookieContainer cookies)
        {
            var handler = new HttpClientHandler
            {
                CookieContainer = cookies,
                AllowAutoRedirect = true,
                UseCookies = true,
                AutomaticDecompression = DecompressionMethods.All
            };
            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WeAreOne-Player/" + AppInfo.Version);
            return client;
        }
    }

    private sealed record GreetForm(string Action, Dictionary<string, string> Fields);
}

internal sealed record SavedAccount(string Email, string Password, bool RememberMe);

internal sealed class AccountStore
{
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WAO Player",
        "accounts.bin");

    public SavedAccount? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var protectedBytes = File.ReadAllBytes(_path);
            var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser));
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                Clear();
                return null;
            }

            // Alte Dateien speicherten Logins je Stage. Die werden verworfen,
            // damit sich jede Person selbst anmelden muss.
            if (!doc.RootElement.TryGetProperty("Email", out _) &&
                !doc.RootElement.TryGetProperty("email", out _))
            {
                Clear();
                return null;
            }

            return JsonSerializer.Deserialize<SavedAccount>(json);
        }
        catch
        {
            Clear();
            return null;
        }
    }

    public void Save(SavedAccount account)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var json = JsonSerializer.Serialize(account);
        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_path, protectedBytes);
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch
        {
            // Die Anmeldung bleibt lokal abgemeldet, auch wenn die Datei gesperrt ist.
        }
    }
}
