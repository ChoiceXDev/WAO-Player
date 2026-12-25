using System.Diagnostics;
using WaoPlayer.Models;
using WaoPlayer.Services;
using WaoPlayer.Ui;

namespace WaoPlayer;

internal sealed class MainForm : Form
{
    private readonly AudioPlayerService _audio = new();
    private readonly RadioMetadataService _metadata = new();
    private readonly UpdateService _updates = new();
    private readonly WaoAccountService _accounts = new();
    private readonly TrackSearchService _trackSearch = new();
    private readonly TwitchLiveService _twitch = new();
    private readonly PlayerSettings _settings = PlayerSettings.Load();
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 15000 };
    private readonly Panel _selectView = new();
    private readonly Panel _playerView = new() { Visible = false };
    private readonly SnowOverlay _snowOverlay;
    private readonly PictureBox _headerLogo = new();
    private readonly PictureBox _stationLogo = new();
    private readonly Label _greetingLabel = new();
    private readonly Label _liveUntilLabel = new();
    private readonly Button _twitchButton = new();
    private readonly CheckBox _selectSnowBox = new();
    private readonly CheckBox _playerSnowBox = new();
    private readonly HighlightLabel _djNameLabel = new();
    private readonly Label _showNameLabel = new();
    private readonly Label _genreLabel = new();
    private readonly RoundedPictureBox _djImage = new();
    private readonly Panel _djCard = new();
    private readonly Panel _trackCard = new();
    private readonly Panel _nextCard = new();
    private readonly Panel _historyCard = new();
    private readonly Panel _controlBar = new();
    private readonly Label _trackCaption = new();
    private readonly Label _nextCaption = new();
    private readonly Label _historyCaption = new();
    private readonly Label _volumeCaption = new();
    private readonly Label _deviceCaption = new();
    private readonly RoundedPictureBox _coverImage = new();
    private readonly Label _trackArtistLabel = new();
    private readonly Label _trackTitleLabel = new();
    private readonly RoundedPictureBox _nextShowImage = new();
    private readonly Label _nextShowTimeLabel = new();
    private readonly HighlightLabel _nextShowDjLabel = new();
    private readonly Label _nextShowTitleLabel = new();
    private readonly Label _nextShowGenreLabel = new();
    private readonly FlowLayoutPanel _historyList = new();
    private readonly PlayPauseButton _playButton = new();
    private readonly MuteButton _muteButton = new();
    private readonly VolumeSlider _volumeBar = new();
    private readonly DevicePicker _devicePicker = new();
    private readonly Label _volumeValueLabel = new();
    private readonly Button _switchButton = new();
    private readonly Button _loginButton = new();
    private readonly Button _wishButton = new();
    private readonly Label _footerLabel = new();
    private readonly Label _updateLabel = new();
    private readonly List<StationCard> _stationCards = [];
    private readonly Image? _appLogo;

    private Station? _currentStation;
    private CancellationTokenSource? _metadataCts;
    private bool _updatingDevices;
    private string? _currentDjProfileUrl;
    private string? _nextDjProfileUrl;
    private UpdateInfo? _pendingUpdate;

    public MainForm()
    {
        Text = "ChoiceX - We aRe oNe - Player";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 820);
        Size = new Size(1040, 840);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.BodyFont;
        DoubleBuffered = true;
        _snowOverlay = new SnowOverlay(this);

        _appLogo = Theme.LoadAssetImage("wao-player-logo.png");
        var icon = Theme.LoadAppIcon();
        if (icon is not null)
        {
            Icon = icon;
        }

        BuildSelectView();
        BuildPlayerView();
        BuildChrome();
        Controls.Add(_playerView);
        Controls.Add(_selectView);
        Controls.Add(_footerLabel);
        Controls.Add(_updateLabel);
        ApplySnowfall(_settings.SnowfallEnabled, false);

        _audio.PlaybackFailed += (_, ex) => BeginInvoke(() =>
        {
            _playButton.IsPlaying = false;
            MessageBox.Show(this, "Der Stream konnte nicht gestartet werden.\n" + ex.Message, "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });

        _refreshTimer.Tick += async (_, _) => await RefreshMetadataAsync();
        Shown += (_, _) => ApplySnowfall(_settings.SnowfallEnabled, false);
        Load += async (_, _) =>
        {
            LoadDevices();
            await StartFavoriteIfSetAsync();
            await CheckForUpdatesAsync();
        };
        FormClosed += (_, _) =>
        {
            _settings.SnowfallEnabled = _playerSnowBox.Checked;
            _settings.Save();
            Cleanup();
        };
        Resize += (_, _) => LayoutViews();
        LayoutViews();
    }

    private void BuildSelectView()
    {
        _selectView.BackColor = Theme.Background;
        _selectView.Padding = new Padding(36);

        var title = new Label
        {
            Text = "We aRe oNe",
            Font = Theme.TitleFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(36, 28)
        };

        var subtitle = new Label
        {
            Text = "Wähle deinen Sender",
            Font = Theme.BodyFont,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(38, 72)
        };

        _headerLogo.SizeMode = PictureBoxSizeMode.Zoom;
        _headerLogo.Size = new Size(84, 84);
        _headerLogo.Image = _appLogo;
        _headerLogo.BackColor = Color.Transparent;

        _selectSnowBox.Text = "Schneefall";
        _selectSnowBox.AutoSize = true;
        _selectSnowBox.ForeColor = Theme.TextMuted;
        _selectSnowBox.BackColor = Theme.Background;
        _selectSnowBox.Checked = _settings.SnowfallEnabled;
        _selectSnowBox.CheckedChanged += (_, _) =>
        {
            if (!_updatingSnow)
            {
                ApplySnowfall(_selectSnowBox.Checked, true);
            }
        };

        _selectView.Controls.Add(title);
        _selectView.Controls.Add(subtitle);
        _selectView.Controls.Add(_headerLogo);
        _selectView.Controls.Add(_selectSnowBox);

        foreach (var station in Station.All)
        {
            var card = new StationCard(station)
            {
                IsFavorite = string.Equals(_settings.FavoriteStationId, station.Id, StringComparison.OrdinalIgnoreCase)
            };
            card.StationChosen += async (_, _) => await StartStationAsync(card.Station);
            card.FavoriteToggled += (_, _) => ToggleFavorite(card.Station);
            _stationCards.Add(card);
            _selectView.Controls.Add(card);
        }
    }

    private void BuildPlayerView()
    {
        _playerView.BackColor = Theme.Background;
        _playerView.Padding = new Padding(28);

        _stationLogo.SizeMode = PictureBoxSizeMode.Zoom;
        _stationLogo.Size = new Size(260, 58);
        _stationLogo.BackColor = Color.Transparent;

        _greetingLabel.AutoSize = true;
        _greetingLabel.Font = Theme.BodyFont;
        _greetingLabel.ForeColor = Theme.TextPrimary;
        _greetingLabel.BackColor = Color.Transparent;
        _greetingLabel.TextAlign = ContentAlignment.MiddleLeft;
        _greetingLabel.Visible = false;

        _liveUntilLabel.AutoSize = false;
        _liveUntilLabel.Font = Theme.SmallFont;
        _liveUntilLabel.ForeColor = Theme.TextMuted;
        _liveUntilLabel.BackColor = Theme.Surface;
        _liveUntilLabel.TextAlign = ContentAlignment.MiddleRight;
        _liveUntilLabel.Visible = false;

        StyleGhostButton(_twitchButton, "Twitch LIVE");
        _twitchButton.Visible = false;
        _twitchButton.Click += (_, _) => OpenTwitch();

        _playerSnowBox.Text = "Schneefall";
        _playerSnowBox.AutoSize = true;
        _playerSnowBox.ForeColor = Theme.TextMuted;
        _playerSnowBox.BackColor = Theme.Background;
        _playerSnowBox.Checked = _settings.SnowfallEnabled;
        _playerSnowBox.CheckedChanged += (_, _) =>
        {
            if (!_updatingSnow)
            {
                ApplySnowfall(_playerSnowBox.Checked, true);
            }
        };

        StyleGhostButton(_switchButton, "Stage");
        _switchButton.Click += (_, _) => ShowStationSelect();
        StyleGhostButton(_loginButton, "Anmelden");
        _loginButton.Click += async (_, _) => await ToggleLoginAsync();
        StyleGhostButton(_wishButton, "Grüße & Wünsche");
        _wishButton.Click += async (_, _) => await OpenWishFormAsync();

        _djCard.BackColor = Theme.Surface;
        _djCard.Padding = new Padding(18);

        _djImage.Size = new Size(108, 108);
        _djImage.BackColor = Theme.SurfaceAlt;

        _djNameLabel.Font = Theme.HeadingFont;
        _djNameLabel.ForeColor = Theme.TextPrimary;
        _djNameLabel.BackColor = Theme.Surface;
        _djNameLabel.Click += (_, _) => OpenDjProfile(_currentDjProfileUrl);
        _showNameLabel.Font = Theme.BodyFont;
        _showNameLabel.ForeColor = Theme.TextPrimary;
        _showNameLabel.AutoSize = false;
        _genreLabel.Font = Theme.SmallFont;
        _genreLabel.ForeColor = Theme.TextMuted;
        _genreLabel.AutoSize = false;

        _djCard.Controls.Add(_djImage);
        _djCard.Controls.Add(_djNameLabel);
        _djCard.Controls.Add(_showNameLabel);
        _djCard.Controls.Add(_genreLabel);
        _djCard.Controls.Add(_liveUntilLabel);
        _djCard.Controls.Add(_twitchButton);

        _trackCard.BackColor = Theme.Surface;
        _coverImage.Size = new Size(92, 92);
        _coverImage.BackColor = Theme.SurfaceAlt;
        _trackArtistLabel.Font = Theme.SmallFont;
        _trackArtistLabel.ForeColor = Theme.TextMuted;
        _trackArtistLabel.AutoSize = false;
        _trackTitleLabel.Font = Theme.HeadingFont;
        _trackTitleLabel.ForeColor = Theme.TextPrimary;
        _trackTitleLabel.AutoSize = false;
        StyleCaption(_trackCaption, "Aktueller Track");
        _trackCard.Controls.Add(_trackCaption);
        _trackCard.Controls.Add(_coverImage);
        _trackCard.Controls.Add(_trackArtistLabel);
        _trackCard.Controls.Add(_trackTitleLabel);

        _nextCard.BackColor = Theme.Surface;
        StyleCaption(_nextCaption, "Nächste Show");
        _nextShowImage.BackColor = Theme.SurfaceAlt;
        _nextShowTimeLabel.Font = Theme.HeadingFont;
        _nextShowTimeLabel.AutoSize = false;
        _nextShowTimeLabel.TextAlign = ContentAlignment.MiddleLeft;
        _nextShowTimeLabel.BackColor = Theme.Surface;
        _nextShowDjLabel.Font = Theme.HeadingFont;
        _nextShowDjLabel.BackColor = Theme.Surface;
        _nextShowDjLabel.Click += (_, _) => OpenDjProfile(_nextDjProfileUrl);
        _nextShowTitleLabel.Font = Theme.BodyFont;
        _nextShowTitleLabel.ForeColor = Theme.TextPrimary;
        _nextShowTitleLabel.AutoSize = true;
        _nextShowGenreLabel.Font = Theme.SmallFont;
        _nextShowGenreLabel.ForeColor = Theme.TextMuted;
        _nextShowGenreLabel.AutoSize = true;
        _nextCard.Controls.Add(_nextCaption);
        _nextCard.Controls.Add(_nextShowImage);
        _nextCard.Controls.Add(_nextShowTimeLabel);
        _nextCard.Controls.Add(_nextShowDjLabel);
        _nextCard.Controls.Add(_nextShowTitleLabel);
        _nextCard.Controls.Add(_nextShowGenreLabel);

        _historyCard.BackColor = Theme.Surface;
        StyleCaption(_historyCaption, "Zuletzt gespielt");
        _historyList.FlowDirection = FlowDirection.TopDown;
        _historyList.WrapContents = false;
        _historyList.AutoScroll = false;
        _historyList.BackColor = Theme.Surface;
        _historyList.ForeColor = Theme.TextPrimary;
        _historyCard.Controls.Add(_historyCaption);
        _historyCard.Controls.Add(_historyList);

        _controlBar.BackColor = Theme.Surface;

        _playButton.Click += (_, _) => TogglePlayback();
        _muteButton.Click += (_, _) => ToggleMute();

        _volumeBar.Minimum = 0;
        _volumeBar.Maximum = 100;
        _volumeBar.Value = Math.Clamp(_settings.VolumePercent, 0, 100);
        _volumeBar.BackColor = Theme.Surface;
        _volumeBar.ValueChanged += (_, _) =>
        {
            if (_settings.Muted)
            {
                _settings.Muted = false;
                _muteButton.Muted = false;
            }

            ApplyOutputVolume();
            _volumeValueLabel.Text = $"{_volumeBar.Value}%";
            PersistVolume();
        };

        _volumeValueLabel.AutoSize = true;
        _volumeValueLabel.ForeColor = Theme.TextMuted;
        _volumeValueLabel.Text = $"{_volumeBar.Value}%";
        _muteButton.Muted = _settings.Muted;
        ApplyOutputVolume();

        _devicePicker.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingDevices)
            {
                return;
            }

            if (_devicePicker.SelectedItem is DevicePicker.DeviceChoice item)
            {
                _audio.SetOutputDevice(item.Id);
                _settings.OutputDeviceId = item.Id;
                _settings.Save();
            }
        };

        StyleCaption(_volumeCaption, "Lautstärke");
        StyleCaption(_deviceCaption, "Lautsprecher");
        _controlBar.Controls.Add(_playButton);
        _controlBar.Controls.Add(_muteButton);
        _controlBar.Controls.Add(_volumeCaption);
        _controlBar.Controls.Add(_volumeBar);
        _controlBar.Controls.Add(_volumeValueLabel);
        _controlBar.Controls.Add(_deviceCaption);
        _controlBar.Controls.Add(_devicePicker);

        _playerView.Controls.Add(_stationLogo);
        _playerView.Controls.Add(_greetingLabel);
        _playerView.Controls.Add(_playerSnowBox);
        _playerView.Controls.Add(_loginButton);
        _playerView.Controls.Add(_wishButton);
        _playerView.Controls.Add(_switchButton);
        _playerView.Controls.Add(_djCard);
        _playerView.Controls.Add(_trackCard);
        _playerView.Controls.Add(_nextCard);
        _playerView.Controls.Add(_historyCard);
        _playerView.Controls.Add(_controlBar);
    }

    private void BuildChrome()
    {
        _footerLabel.AutoSize = false;
        _footerLabel.Font = Theme.SmallFont;
        _footerLabel.ForeColor = Theme.TextMuted;
        _footerLabel.TextAlign = ContentAlignment.MiddleRight;
        _footerLabel.BackColor = Theme.Background;
        _footerLabel.Text = AppInfo.FooterText;
        _footerLabel.Cursor = Cursors.Hand;
        _footerLabel.MouseDown += (_, e) =>
        {
            if (e.Clicks >= 2)
            {
                ShowCredits();
            }
        };

        _updateLabel.AutoSize = false;
        _updateLabel.Font = Theme.SmallFont;
        _updateLabel.ForeColor = Theme.TextPrimary;
        _updateLabel.TextAlign = ContentAlignment.MiddleLeft;
        _updateLabel.BackColor = Theme.Background;
        _updateLabel.Cursor = Cursors.Hand;
        _updateLabel.Visible = false;
        _updateLabel.Click += async (_, _) => await InstallPendingUpdateAsync();
    }

    private void LayoutViews()
    {
        var viewHeight = Math.Max(200, ClientSize.Height - 30);
        _selectView.Bounds = new Rectangle(0, 0, ClientSize.Width, viewHeight);
        _playerView.Bounds = new Rectangle(0, 0, ClientSize.Width, viewHeight);

        _headerLogo.Location = new Point(_selectView.Width - 120, 24);
        _selectSnowBox.Location = new Point(38, 96);

        var cardWidth = Math.Max(360, (_selectView.ClientSize.Width - 96) / 2);
        var cardHeight = 150;
        var startY = 132;
        for (var i = 0; i < _stationCards.Count; i++)
        {
            var col = i % 2;
            var row = i / 2;
            _stationCards[i].Size = new Size(cardWidth, cardHeight);
            _stationCards[i].Location = new Point(36 + col * (cardWidth + 24), startY + row * (cardHeight + 20));
        }

        var width = _playerView.ClientSize.Width;
        _stationLogo.Location = new Point(28, 18);

        const int buttonHeight = 36;
        const int headerTop = 22;
        var greetingVisible = _greetingLabel.Visible && !string.IsNullOrWhiteSpace(_greetingLabel.Text);
        var snowHeight = Math.Max(_playerSnowBox.PreferredSize.Height, Math.Max(_playerSnowBox.Height, 20));
        var greetingHeight = greetingVisible ? Math.Max(_greetingLabel.PreferredSize.Height, 18) : 0;
        var stackHeight = greetingVisible ? snowHeight + 2 + greetingHeight : Math.Max(snowHeight, buttonHeight);
        var stackTop = headerTop;
        var buttonTop = stackTop + Math.Max(0, (stackHeight - buttonHeight) / 2);

        _switchButton.Size = new Size(110, buttonHeight);
        _switchButton.Location = new Point(width - 138, buttonTop);
        _loginButton.Size = new Size(120, buttonHeight);
        _loginButton.Location = new Point(width - 268, buttonTop);
        _wishButton.Size = new Size(168, buttonHeight);
        _wishButton.Location = new Point(width - 446, buttonTop);

        var greetingWidth = greetingVisible ? _greetingLabel.PreferredSize.Width : 0;
        var stackWidth = Math.Max(_playerSnowBox.Width, greetingWidth);
        var areaLeft = _stationLogo.Right + 12;
        var areaRight = _wishButton.Left - 12;
        var stackLeft = areaLeft + Math.Max(0, (areaRight - areaLeft - stackWidth) / 2);
        var snowLeft = stackLeft + Math.Max(0, (stackWidth - _playerSnowBox.Width) / 2);
        _playerSnowBox.Location = new Point(snowLeft, stackTop);
        if (greetingVisible)
        {
            var greetingLeft = stackLeft + Math.Max(0, (stackWidth - greetingWidth) / 2);
            _greetingLabel.Location = new Point(greetingLeft, _playerSnowBox.Top + snowHeight + 2);
        }

        var headerBottom = Math.Max(buttonTop + buttonHeight, stackTop + stackHeight);
        headerBottom = Math.Max(headerBottom, _stationLogo.Bottom);
        _djCard.Location = new Point(28, headerBottom + 12);
        _djCard.Size = new Size(width - 56, 140);
        LayoutDjCard();

        _trackCard.Location = new Point(28, _djCard.Bottom + 16);
        _trackCard.Size = new Size((width - 68) / 2, 156);
        _nextCard.Location = new Point(_trackCard.Right + 12, _trackCard.Top);
        _nextCard.Size = new Size(width - 28 - _nextCard.Left, 156);

        _historyCard.Location = new Point(28, _trackCard.Bottom + 12);
        _historyCard.Size = new Size(width - 56, 176);

        _controlBar.Location = new Point(28, _historyCard.Bottom + 12);
        _controlBar.Size = new Size(width - 56, 78);

        LayoutTrackCard();
        LayoutNextCard();
        LayoutHistoryCard();
        LayoutControlBar();
        LayoutChrome();
    }

    private void LayoutChrome()
    {
        _footerLabel.Size = new Size(Math.Max(280, ClientSize.Width - 360), 22);
        _footerLabel.Location = new Point(ClientSize.Width - _footerLabel.Width - 16, ClientSize.Height - 26);
        _updateLabel.Size = new Size(320, 22);
        _updateLabel.Location = new Point(16, ClientSize.Height - 26);
    }

    private void LayoutDjCard()
    {
        _djImage.Location = new Point(18, 16);
        var textLeft = _djImage.Visible ? 144 : 22;
        var liveUntilSpace = _liveUntilLabel.Visible ? 150 : 20;
        var twitchSpace = _twitchButton.Visible ? 140 : 20;
        var textWidth = _djCard.Width - textLeft - Math.Max(liveUntilSpace, twitchSpace);
        _djNameLabel.Location = new Point(textLeft, 24);
        _djNameLabel.Size = new Size(textWidth, 30);
        _showNameLabel.Location = new Point(textLeft, 58);
        _showNameLabel.Size = new Size(_djCard.Width - textLeft - twitchSpace, 26);
        _genreLabel.Location = new Point(textLeft, 88);
        _genreLabel.Size = new Size(_djCard.Width - textLeft - twitchSpace, 24);
        _liveUntilLabel.Size = new Size(140, 22);
        _liveUntilLabel.Location = new Point(_djCard.Width - 158, 16);
        _twitchButton.Size = new Size(120, 34);
        _twitchButton.Location = new Point(_djCard.Width - 140, 52);
    }

    private void LayoutTrackCard()
    {
        _trackCaption.Location = new Point(16, 12);
        _coverImage.Location = new Point(16, 42);
        _trackArtistLabel.Location = new Point(122, 52);
        _trackArtistLabel.Size = new Size(Math.Max(80, _trackCard.Width - 140), 22);
        _trackTitleLabel.Location = new Point(122, 78);
        _trackTitleLabel.Size = new Size(Math.Max(80, _trackCard.Width - 140), 56);
    }

    private void LayoutNextCard()
    {
        _nextCaption.Location = new Point(16, 12);
        var hasImage = _nextShowImage.Visible;
        _nextShowImage.Location = new Point(16, 42);
        _nextShowImage.Size = new Size(96, 96);
        var textLeft = hasImage ? 124 : 16;
        var textWidth = Math.Max(80, _nextCard.Width - textLeft - 16);
        var timeWidth = 8;
        if (!string.IsNullOrWhiteSpace(_nextShowTimeLabel.Text))
        {
            timeWidth = TextRenderer.MeasureText(_nextShowTimeLabel.Text, _nextShowTimeLabel.Font).Width + 4;
        }

        timeWidth = Math.Min(Math.Max(timeWidth, 8), Math.Max(80, textWidth - 80));
        _nextShowTimeLabel.Location = new Point(textLeft, 42);
        _nextShowTimeLabel.Size = new Size(timeWidth, 28);
        _nextShowDjLabel.Location = new Point(textLeft + timeWidth + 8, 42);
        _nextShowDjLabel.Size = new Size(Math.Max(60, textWidth - timeWidth - 8), 28);

        _nextShowTitleLabel.Location = new Point(textLeft, 76);
        _nextShowTitleLabel.MaximumSize = new Size(Math.Max(80, textWidth - 90), 26);
        _nextShowGenreLabel.Location = new Point(_nextShowTitleLabel.Right + 6, 80);
    }

    private void LayoutHistoryCard()
    {
        _historyCaption.Location = new Point(16, 12);
        _historyList.Location = new Point(12, 40);
        _historyList.Size = new Size(_historyCard.Width - 24, _historyCard.Height - 52);
        _historyList.HorizontalScroll.Enabled = false;
        _historyList.HorizontalScroll.Visible = false;
        _historyList.VerticalScroll.Enabled = false;
        _historyList.VerticalScroll.Visible = false;
        foreach (Control row in _historyList.Controls)
        {
            row.Width = Math.Max(120, _historyList.ClientSize.Width - 8);
        }
    }

    private void LayoutControlBar()
    {
        _playButton.Location = new Point(16, 6);
        _muteButton.Location = new Point(92, 22);
        _volumeCaption.Location = new Point(140, 10);
        _volumeBar.Location = new Point(136, 32);
        _volumeBar.Size = new Size(200, 28);
        _volumeValueLabel.Location = new Point(342, 36);
        _deviceCaption.Location = new Point(400, 10);
        _devicePicker.Location = new Point(400, 30);
        _devicePicker.Size = new Size(Math.Max(220, _controlBar.Width - 420), 32);
    }

    private async Task StartFavoriteIfSetAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.FavoriteStationId))
        {
            return;
        }

        var favorite = Station.All.FirstOrDefault(station =>
            string.Equals(station.Id, _settings.FavoriteStationId, StringComparison.OrdinalIgnoreCase));
        if (favorite is not null)
        {
            await StartStationAsync(favorite);
        }
    }

    private void ToggleFavorite(Station station)
    {
        if (string.Equals(_settings.FavoriteStationId, station.Id, StringComparison.OrdinalIgnoreCase))
        {
            _settings.FavoriteStationId = null;
        }
        else
        {
            _settings.FavoriteStationId = station.Id;
        }

        _settings.Save();
        foreach (var card in _stationCards)
        {
            card.IsFavorite = string.Equals(_settings.FavoriteStationId, card.Station.Id, StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task StartStationAsync(Station station)
    {
        if (_currentStation is not null &&
            string.Equals(_currentStation.Id, station.Id, StringComparison.OrdinalIgnoreCase))
        {
            _selectView.Visible = false;
            _playerView.Visible = true;
            LayoutViews();
            return;
        }

        _currentStation = station;
        ApplyAccent(station);
        _stationLogo.Image?.Dispose();
        _stationLogo.Image = Theme.LoadAssetImage(station.LogoFileName);
        _selectView.Visible = false;
        _playerView.Visible = true;
        _playButton.IsPlaying = true;
        _twitchButton.Visible = false;
        LayoutViews();

        _audio.Play(station.StreamUrl);
        _refreshTimer.Start();
        await _accounts.EnsureSessionAsync(station, CancellationToken.None);
        UpdateAccountUi();
        await RefreshMetadataAsync();
    }

    private void ShowStationSelect()
    {
        _playerView.Visible = false;
        _selectView.Visible = true;
    }

    private void TogglePlayback()
    {
        if (_currentStation is null)
        {
            return;
        }

        if (_audio.IsPlaying)
        {
            _audio.Pause();
            _playButton.IsPlaying = false;
        }
        else
        {
            _audio.Play(_currentStation.StreamUrl);
            _playButton.IsPlaying = true;
        }
    }

    private async Task RefreshMetadataAsync()
    {
        if (_currentStation is null)
        {
            return;
        }

        _metadataCts?.Cancel();
        _metadataCts = new CancellationTokenSource();
        var token = _metadataCts.Token;
        var station = _currentStation;

        try
        {
            var snapshot = await _metadata.GetSnapshotAsync(station, token);
            if (token.IsCancellationRequested || _currentStation != station)
            {
                return;
            }

            await ApplySnapshotAsync(snapshot, token);
            await RefreshTwitchAsync(station, token);
        }
        catch (OperationCanceledException)
        {
            // Ignored.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private async Task ApplySnapshotAsync(RadioSnapshot snapshot, CancellationToken token)
    {
        _playButton.IsPlaying = _audio.IsPlaying;
        var accent = _currentStation?.Accent ?? Theme.TextPrimary;
        _djImage.Visible = snapshot.IsLive;
        if (snapshot.IsLive)
        {
            _currentDjProfileUrl = snapshot.DjProfileUrl;
            _djNameLabel.Text = snapshot.DjName;
            _djNameLabel.HighlightEnabled = true;
            _djNameLabel.HighlightColor = accent;
            _djNameLabel.Cursor = string.IsNullOrWhiteSpace(snapshot.DjProfileUrl) ? Cursors.Default : Cursors.Hand;
            _showNameLabel.Text = snapshot.ShowName;
            _genreLabel.Text = snapshot.Genre;
            _liveUntilLabel.Visible = snapshot.LiveUntilLocal is not null;
            _liveUntilLabel.Text = snapshot.LiveUntilLocal is DateTime liveUntil
                ? $"Live bis {liveUntil:HH:mm}"
                : "";
            _liveUntilLabel.ForeColor = accent;
            var djBitmap = await _metadata.LoadImageAsync(snapshot.DjImageUrl, token);
            if (!token.IsCancellationRequested)
            {
                ReplaceImage(_djImage, djBitmap);
            }
            else
            {
                djBitmap?.Dispose();
            }
        }
        else
        {
            _currentDjProfileUrl = null;
            _djNameLabel.Text = "Playlist";
            _djNameLabel.HighlightEnabled = false;
            _djNameLabel.ForeColor = Theme.TextPrimary;
            _djNameLabel.Cursor = Cursors.Default;
            _showNameLabel.Text = "Aktuell ist kein DJ live";
            _genreLabel.Text = _currentStation?.StyleHint ?? "";
            _liveUntilLabel.Visible = false;
            _liveUntilLabel.Text = "";
            ReplaceImage(_djImage, null);
        }

        _djNameLabel.Invalidate();
        LayoutDjCard();

        _trackArtistLabel.Text = string.IsNullOrWhiteSpace(snapshot.CurrentTrack.Artist) ? "n. a." : snapshot.CurrentTrack.Artist;
        _trackTitleLabel.Text = string.IsNullOrWhiteSpace(snapshot.CurrentTrack.DisplayTitle) ? "n. a." : snapshot.CurrentTrack.DisplayTitle;
        var cover = await _metadata.LoadImageAsync(snapshot.CurrentTrack.CoverUrl, token);
        if (!token.IsCancellationRequested)
        {
            ReplaceImage(_coverImage, cover);
        }
        else
        {
            cover?.Dispose();
        }

        if (snapshot.NextShow is null)
        {
            _nextDjProfileUrl = null;
            _nextShowImage.Visible = false;
            ReplaceImage(_nextShowImage, null);
            _nextShowTimeLabel.Text = "";
            _nextShowDjLabel.Text = "";
            _nextShowDjLabel.HighlightEnabled = false;
            _nextShowTitleLabel.Text = "Keine weitere Show geplant";
            _nextShowGenreLabel.Text = "";
        }
        else
        {
            _nextDjProfileUrl = snapshot.NextShow.DjProfileUrl;
            _nextShowTimeLabel.ForeColor = accent;
            _nextShowTimeLabel.Text = $"{snapshot.NextShow.StartLocal:HH:mm} - {snapshot.NextShow.EndLocal:HH:mm}";
            LayoutNextCard();
            _nextShowDjLabel.Text = snapshot.NextShow.DjName;
            _nextShowDjLabel.HighlightEnabled = !string.IsNullOrWhiteSpace(snapshot.NextShow.DjName);
            _nextShowDjLabel.HighlightColor = accent;
            _nextShowDjLabel.Cursor = string.IsNullOrWhiteSpace(snapshot.NextShow.DjProfileUrl) ? Cursors.Default : Cursors.Hand;
            _nextShowTitleLabel.Text = snapshot.NextShow.ShowName;
            _nextShowGenreLabel.Text = string.IsNullOrWhiteSpace(snapshot.NextShow.Genre)
                ? ""
                : $"({snapshot.NextShow.Genre})";

            var djImage = await _metadata.LoadImageAsync(snapshot.NextShow.DjImageUrl, token);
            if (!token.IsCancellationRequested)
            {
                _nextShowImage.Visible = djImage is not null;
                ReplaceImage(_nextShowImage, djImage);
            }
            else
            {
                djImage?.Dispose();
            }
        }

        _nextShowDjLabel.Invalidate();
        LayoutNextCard();
        RenderHistory(snapshot.RecentTracks);
        LayoutHistoryCard();
    }

    private async Task ToggleLoginAsync()
    {
        if (_currentStation is null)
        {
            return;
        }

        if (_accounts.IsLoggedIn(_currentStation))
        {
            await _accounts.LogoutAsync(_currentStation, CancellationToken.None);
            UpdateAccountUi();
            return;
        }

        var saved = _accounts.GetSavedAccount();
        using var dialog = new LoginForm("We aRe oNe", saved?.Email, saved?.RememberMe ?? false);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(dialog.Email) || string.IsNullOrWhiteSpace(dialog.Password))
        {
            MessageBox.Show(this, "Bitte E-Mail-Adresse und Passwort eingeben.", "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            UseWaitCursor = true;
            await _accounts.LoginAsync(_currentStation, dialog.Email, dialog.Password, dialog.RememberMe, CancellationToken.None);
            UpdateAccountUi();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task OpenWishFormAsync()
    {
        if (_currentStation is null)
        {
            return;
        }

        if (!_accounts.IsLoggedIn(_currentStation))
        {
            MessageBox.Show(this, "Bitte zuerst mit deinen WAO-Daten anmelden.", "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new WishForm(
            _currentStation.DisplayName,
            _accounts.GetDisplayName(_currentStation) ?? "",
            _currentStation,
            _trackSearch);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(dialog.Message) &&
            string.IsNullOrWhiteSpace(dialog.Track) &&
            string.IsNullOrWhiteSpace(dialog.Artist))
        {
            MessageBox.Show(this, "Bitte gib einen Gruß oder einen Musikwunsch ein.", "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            UseWaitCursor = true;
            var result = await _accounts.SendWishAsync(
                _currentStation,
                dialog.Artist,
                dialog.Track,
                dialog.Message,
                CancellationToken.None);
            MessageBox.Show(this, result, "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void UpdateAccountUi()
    {
        var loggedIn = _currentStation is not null && _accounts.IsLoggedIn(_currentStation);
        _loginButton.Text = loggedIn ? "Abmelden" : "Anmelden";
        _wishButton.Enabled = true;
        if (_currentStation is not null)
        {
            _loginButton.FlatAppearance.BorderColor = _currentStation.Accent;
            _loginButton.ForeColor = _currentStation.Accent;
            _wishButton.FlatAppearance.BorderColor = loggedIn ? _currentStation.Accent : Theme.Border;
            _wishButton.ForeColor = loggedIn ? _currentStation.Accent : Theme.TextMuted;
        }

        var nickname = _currentStation is null ? null : _accounts.GetDisplayName(_currentStation);
        _greetingLabel.Visible = loggedIn && !string.IsNullOrWhiteSpace(nickname);
        _greetingLabel.Text = _greetingLabel.Visible ? BuildGreeting(nickname!) : "";
        if (_currentStation is not null)
        {
            _greetingLabel.ForeColor = _currentStation.Accent;
        }

        LayoutViews();
    }

    private static string BuildGreeting(string nickname)
    {
        var hour = DateTime.Now.Hour;
        var hello = hour switch
        {
            >= 5 and < 11 => "Guten Morgen",
            >= 11 and < 14 => "Mahlzeit",
            >= 14 and < 18 => "Hallo",
            >= 18 and < 22 => "Guten Abend",
            _ => "Hey"
        };
        return $"{hello} {nickname}";
    }

    private async Task RefreshTwitchAsync(Station station, CancellationToken token)
    {
        var live = false;
        try
        {
            live = await _twitch.IsLiveAsync(station, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }

        if (token.IsCancellationRequested || _currentStation != station || IsDisposed)
        {
            return;
        }

        _twitchButton.Visible = live;
        if (live)
        {
            _twitchButton.FlatAppearance.BorderColor = Color.FromArgb(145, 70, 255);
            _twitchButton.ForeColor = Color.FromArgb(191, 148, 255);
        }

        LayoutDjCard();
    }

    private void OpenTwitch()
    {
        if (_currentStation is null)
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = _currentStation.TwitchUrl,
            UseShellExecute = true
        });
    }

    private bool _updatingSnow;

    private void ApplySnowfall(bool enabled, bool persist)
    {
        _updatingSnow = true;
        _selectSnowBox.Checked = enabled;
        _playerSnowBox.Checked = enabled;
        _updatingSnow = false;
        _snowOverlay.SetEnabled(enabled);

        if (persist)
        {
            _settings.SnowfallEnabled = enabled;
            _settings.Save();
        }
    }

    private void ShowCredits()
    {
        using var dialog = new CreditsForm();
        dialog.ShowDialog(this);
    }

    private void OpenDjProfile(string? profileUrl)
    {
        if (string.IsNullOrWhiteSpace(profileUrl))
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "Möchtest du das DJ-Profil im Browser öffnen?",
            "ChoiceX - We aRe oNe - Player",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result != DialogResult.Yes)
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = profileUrl,
            UseShellExecute = true
        });
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var update = await _updates.CheckForUpdateAsync(CancellationToken.None);
            if (update is null || IsDisposed)
            {
                return;
            }

            _pendingUpdate = update;
            _updateLabel.Text = $"Update {update.Version} verfügbar – jetzt installieren";
            _updateLabel.ForeColor = _currentStation?.Accent ?? Theme.TextPrimary;
            _updateLabel.Visible = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private async Task InstallPendingUpdateAsync()
    {
        if (_pendingUpdate is null)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            $"Version {_pendingUpdate.Version} ist verfügbar. Jetzt herunterladen und installieren?",
            "ChoiceX - We aRe oNe - Player",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result != DialogResult.Yes)
        {
            return;
        }

        try
        {
            _updateLabel.Text = "Update wird heruntergeladen…";
            await _updates.DownloadAndRestartAsync(_pendingUpdate, CancellationToken.None);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Das Update konnte nicht installiert werden.\n" + ex.Message, "ChoiceX - We aRe oNe - Player", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _updateLabel.Text = $"Update {_pendingUpdate.Version} verfügbar – jetzt installieren";
        }
    }

    private void RenderHistory(IReadOnlyList<TrackInfo> tracks)
    {
        _historyList.SuspendLayout();
        foreach (Control control in _historyList.Controls)
        {
            control.Dispose();
        }

        _historyList.Controls.Clear();

        if (tracks.Count == 0)
        {
            _historyList.Controls.Add(new Label
            {
                Text = "Noch keine Tracks geladen",
                ForeColor = Theme.TextMuted,
                AutoSize = true,
                Padding = new Padding(8)
            });
        }

        foreach (var track in tracks)
        {
            var time = track.AirTimeLocal?.ToString("HH:mm") ?? "--:--";
            var row = new Label
            {
                AutoSize = false,
                Height = 24,
                Width = Math.Max(200, _historyList.ClientSize.Width - 8),
                ForeColor = Theme.TextPrimary,
                BackColor = Theme.Surface,
                Text = $"{time}    {track.DisplayLine}",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };
            _historyList.Controls.Add(row);
        }

        _historyList.ResumeLayout();
    }

    private void LoadDevices()
    {
        _updatingDevices = true;
        var items = new List<DevicePicker.DeviceChoice>();
        string? selectedId = null;
        foreach (var device in _audio.GetOutputDevices())
        {
            items.Add(new DevicePicker.DeviceChoice(device.Id, device.IsDefault ? $"{device.Name} (Standard)" : device.Name));
            if (device.IsDefault)
            {
                selectedId = device.Id;
            }
        }

        if (!string.IsNullOrWhiteSpace(_settings.OutputDeviceId) &&
            items.Any(item => string.Equals(item.Id, _settings.OutputDeviceId, StringComparison.Ordinal)))
        {
            selectedId = _settings.OutputDeviceId;
        }

        _devicePicker.SetItems(items, selectedId);
        if (_devicePicker.SelectedItem is DevicePicker.DeviceChoice selected)
        {
            _audio.SetOutputDevice(selected.Id);
        }

        _updatingDevices = false;
    }

    private void ToggleMute()
    {
        _settings.Muted = !_settings.Muted;
        _muteButton.Muted = _settings.Muted;
        ApplyOutputVolume();
        PersistVolume();
    }

    private void ApplyOutputVolume()
    {
        _audio.Volume = _settings.Muted ? 0f : _volumeBar.Value / 100f;
    }

    private void PersistVolume()
    {
        _settings.VolumePercent = _volumeBar.Value;
        _settings.Save();
    }

    private void ApplyAccent(Station station)
    {
        _playButton.Accent = station.Accent;
        _muteButton.Accent = station.Accent;
        _volumeBar.Accent = station.Accent;
        _devicePicker.Accent = station.Accent;
        _switchButton.FlatAppearance.BorderColor = station.Accent;
        _switchButton.ForeColor = station.Accent;
        _nextShowTimeLabel.ForeColor = station.Accent;
        _djNameLabel.HighlightColor = station.Accent;
        _nextShowDjLabel.HighlightColor = station.Accent;
        UpdateAccountUi();
        if (_updateLabel.Visible)
        {
            _updateLabel.ForeColor = station.Accent;
        }
    }

    private static void StyleCaption(Label label, string text)
    {
        label.Text = text;
        label.Font = Theme.SmallFont;
        label.ForeColor = Theme.TextMuted;
        label.AutoSize = true;
        label.BackColor = Color.Transparent;
    }

    private static void StyleGhostButton(Button button, string text)
    {
        button.Text = text;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Theme.Border;
        button.BackColor = Theme.Surface;
        button.ForeColor = Theme.TextPrimary;
        button.Font = Theme.ButtonFont;
        button.Cursor = Cursors.Hand;
        button.UseMnemonic = false;
    }

    private static void ReplaceImage(PictureBox box, Image? image)
    {
        var old = box.Image;
        box.Image = image;
        old?.Dispose();
        box.Invalidate();
    }

    private void Cleanup()
    {
        _refreshTimer.Stop();
        _metadataCts?.Cancel();
        _audio.Dispose();
        _metadata.Dispose();
        _updates.Dispose();
        _accounts.Dispose();
        _trackSearch.Dispose();
        _twitch.Dispose();
        _snowOverlay.Dispose();
        _appLogo?.Dispose();
    }
}
