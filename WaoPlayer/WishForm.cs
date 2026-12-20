using WaoPlayer.Models;
using WaoPlayer.Services;
using WaoPlayer.Ui;

namespace WaoPlayer;

internal sealed class WishForm : Form
{
    private readonly TextBox _trackBox = new();
    private readonly TextBox _artistBox = new();
    private readonly TextBox _messageBox = new();
    private readonly ListBox _suggestList = new();
    private readonly Station _station;
    private readonly TrackSearchService _search;
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 280 };
    private CancellationTokenSource? _searchCts;
    private TextBox? _activeBox;
    private bool _applyingSuggestion;

    public string Artist => _artistBox.Text.Trim();
    public string Track => _trackBox.Text.Trim();
    public string Message => _messageBox.Text.Trim();

    public WishForm(string stationName, string nickname, Station station, TrackSearchService search)
    {
        _station = station;
        _search = search;

        Text = "Grüße & Wünsche";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(460, 390);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.BodyFont;

        var title = new Label
        {
            Text = $"Gruß oder Wunsch an {stationName}",
            Font = Theme.HeadingFont,
            AutoSize = true,
            Location = new Point(24, 18)
        };

        var fromLabel = new Label
        {
            Text = "Von",
            Font = Theme.SmallFont,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(24, 56)
        };
        var nicknameLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(nickname) ? "Angemeldet" : nickname,
            Font = Theme.BodyFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = false,
            Location = new Point(24, 76),
            Size = new Size(412, 24)
        };

        AddField("Artist", _artistBox, 24, 108, 412, 28);
        AddField("Tracktitel", _trackBox, 24, 162, 412, 28);
        AddField("Nachricht", _messageBox, 24, 216, 412, 70);
        _messageBox.Multiline = true;

        _suggestList.Visible = false;
        _suggestList.BackColor = Theme.SurfaceAlt;
        _suggestList.ForeColor = Theme.TextPrimary;
        _suggestList.BorderStyle = BorderStyle.FixedSingle;
        _suggestList.IntegralHeight = false;
        _suggestList.Height = 110;
        _suggestList.Click += (_, _) => ApplySuggestion();
        _suggestList.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ApplySuggestion();
                e.Handled = true;
            }
        };

        _trackBox.TextChanged += (_, _) => QueueSearch(_trackBox);
        _artistBox.TextChanged += (_, _) => QueueSearch(_artistBox);
        _trackBox.Leave += (_, _) => HideSuggestionsLater();
        _artistBox.Leave += (_, _) => HideSuggestionsLater();
        _searchTimer.Tick += async (_, _) =>
        {
            _searchTimer.Stop();
            await RunSearchAsync();
        };

        var send = new Button
        {
            Text = "Senden",
            DialogResult = DialogResult.OK,
            Size = new Size(110, 34),
            Location = new Point(216, 340)
        };
        var cancel = new Button
        {
            Text = "Abbrechen",
            DialogResult = DialogResult.Cancel,
            Size = new Size(110, 34),
            Location = new Point(326, 340)
        };
        StyleButton(send);
        StyleButton(cancel);
        AcceptButton = send;
        CancelButton = cancel;

        Controls.Add(title);
        Controls.Add(fromLabel);
        Controls.Add(nicknameLabel);
        Controls.Add(_suggestList);
        Controls.Add(send);
        Controls.Add(cancel);
        _suggestList.BringToFront();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _searchTimer.Dispose();
            _searchCts?.Cancel();
            _searchCts?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void AddField(string caption, TextBox box, int x, int y, int width, int height)
    {
        Controls.Add(new Label
        {
            Text = caption,
            Font = Theme.SmallFont,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(x, y)
        });
        box.Location = new Point(x, y + 20);
        box.Size = new Size(width, height);
        box.BackColor = Theme.SurfaceAlt;
        box.ForeColor = Theme.TextPrimary;
        box.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(box);
    }

    private void QueueSearch(TextBox box)
    {
        if (_applyingSuggestion)
        {
            return;
        }

        _activeBox = box;
        _searchTimer.Stop();
        if (box.Text.Trim().Length < 3)
        {
            _suggestList.Visible = false;
            return;
        }

        _searchTimer.Start();
    }

    private async Task RunSearchAsync()
    {
        if (_activeBox is null)
        {
            return;
        }

        var query = _activeBox.Text.Trim();
        if (query.Length < 3)
        {
            _suggestList.Visible = false;
            return;
        }

        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        try
        {
            var results = await _search.SearchAsync(_station, query, token);
            if (token.IsCancellationRequested || IsDisposed)
            {
                return;
            }

            _suggestList.Items.Clear();
            if (_activeBox == _artistBox)
            {
                foreach (var artist in results
                             .Select(item => item.Artist)
                             .Where(artist => artist.Contains(query, StringComparison.OrdinalIgnoreCase))
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .Take(12))
                {
                    _suggestList.Items.Add(new SuggestItem(artist, artist, ""));
                }
            }
            else
            {
                foreach (var item in results.Take(12))
                {
                    _suggestList.Items.Add(new SuggestItem(item.Display, item.Artist, item.Title));
                }
            }

            if (_suggestList.Items.Count == 0)
            {
                _suggestList.Visible = false;
                return;
            }

            _suggestList.Location = new Point(_activeBox.Left, _activeBox.Bottom + 2);
            _suggestList.Width = _activeBox.Width;
            _suggestList.Visible = true;
            _suggestList.BringToFront();
        }
        catch (OperationCanceledException)
        {
            // Ignored.
        }
        catch
        {
            _suggestList.Visible = false;
        }
    }

    private void ApplySuggestion()
    {
        if (_suggestList.SelectedItem is not SuggestItem item)
        {
            return;
        }

        _applyingSuggestion = true;
        if (_activeBox == _artistBox)
        {
            _artistBox.Text = item.Artist;
        }
        else
        {
            _trackBox.Text = item.Title;
            if (string.IsNullOrWhiteSpace(_artistBox.Text) && !string.IsNullOrWhiteSpace(item.Artist))
            {
                _artistBox.Text = item.Artist;
            }
        }

        _applyingSuggestion = false;
        _suggestList.Visible = false;
        _activeBox?.Focus();
    }

    private async void HideSuggestionsLater()
    {
        await Task.Delay(180);
        if (!_suggestList.Focused)
        {
            _suggestList.Visible = false;
        }
    }

    private static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Theme.Border;
        button.BackColor = Theme.Surface;
        button.ForeColor = Theme.TextPrimary;
        button.Font = Theme.ButtonFont;
        button.Cursor = Cursors.Hand;
    }

    private sealed record SuggestItem(string Text, string Artist, string Title)
    {
        public override string ToString() => Text;
    }
}
