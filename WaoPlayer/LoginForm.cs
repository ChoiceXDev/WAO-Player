using WaoPlayer.Ui;

namespace WaoPlayer;

internal sealed class LoginForm : Form
{
    private readonly TextBox _emailBox = new();
    private readonly TextBox _passwordBox = new();
    private readonly CheckBox _rememberBox = new();

    public string Email => _emailBox.Text.Trim();
    public string Password => _passwordBox.Text;
    public bool RememberMe => _rememberBox.Checked;

    public LoginForm(string stationName, string? email, bool rememberMe)
    {
        Text = "ChoiceX - We aRe oNe - Player – Anmeldung";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(420, 250);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.BodyFont;

        var title = new Label
        {
            Text = $"Anmelden bei {stationName}",
            Font = Theme.HeadingFont,
            AutoSize = true,
            Location = new Point(24, 20)
        };

        var emailLabel = CreateCaption("E-Mail-Adresse", 24, 64);
        _emailBox.Location = new Point(24, 86);
        _emailBox.Size = new Size(372, 28);
        StyleTextBox(_emailBox);
        _emailBox.Text = email ?? "";

        var passwordLabel = CreateCaption("Passwort", 24, 122);
        _passwordBox.Location = new Point(24, 144);
        _passwordBox.Size = new Size(372, 28);
        _passwordBox.UseSystemPasswordChar = true;
        StyleTextBox(_passwordBox);

        _rememberBox.Text = "Angemeldet bleiben";
        _rememberBox.AutoSize = true;
        _rememberBox.Location = new Point(24, 182);
        _rememberBox.ForeColor = Theme.TextPrimary;
        _rememberBox.Checked = rememberMe;

        var ok = new Button
        {
            Text = "Anmelden",
            DialogResult = DialogResult.OK,
            Size = new Size(110, 34),
            Location = new Point(176, 204)
        };
        var cancel = new Button
        {
            Text = "Abbrechen",
            DialogResult = DialogResult.Cancel,
            Size = new Size(110, 34),
            Location = new Point(286, 204)
        };
        StyleButton(ok);
        StyleButton(cancel);

        AcceptButton = ok;
        CancelButton = cancel;

        Controls.Add(title);
        Controls.Add(emailLabel);
        Controls.Add(_emailBox);
        Controls.Add(passwordLabel);
        Controls.Add(_passwordBox);
        Controls.Add(_rememberBox);
        Controls.Add(ok);
        Controls.Add(cancel);
    }

    private static Label CreateCaption(string text, int x, int y) => new()
    {
        Text = text,
        Font = Theme.SmallFont,
        ForeColor = Theme.TextMuted,
        AutoSize = true,
        Location = new Point(x, y)
    };

    private static void StyleTextBox(TextBox box)
    {
        box.BackColor = Theme.SurfaceAlt;
        box.ForeColor = Theme.TextPrimary;
        box.BorderStyle = BorderStyle.FixedSingle;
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
}
