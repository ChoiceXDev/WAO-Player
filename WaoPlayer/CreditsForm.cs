using System.Diagnostics;
using WaoPlayer.Ui;

namespace WaoPlayer;

internal sealed class CreditsForm : Form
{
    public CreditsForm()
    {
        Text = "Credits";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(460, 320);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.BodyFont;

        var title = new Label
        {
            Text = $"{AppInfo.ProductName} {AppInfo.Version}",
            Font = Theme.HeadingFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 22)
        };

        var copyright = new Label
        {
            Text = "Copyright und Credits: ChoiceX (Sascha Ue.)",
            Font = Theme.BodyFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 62)
        };

        var hint = new Label
        {
            Text = "Fragen an",
            Font = Theme.SmallFont,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(24, 104)
        };

        var mail = CreateLink("Mail: info@ChoiceX.eu", "mailto:info@ChoiceX.eu", 24, 132);
        var telegram = CreateLink("Telegram: @Ch0iceX", "https://t.me/Ch0iceX", 24, 162);
        var discord = CreateLink("Discord: choicex", null, 24, 192);
        discord.LinkClicked += (_, _) =>
        {
            try
            {
                Clipboard.SetText("choicex");
                MessageBox.Show(this, "Discord-Name choicex wurde kopiert.", AppInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch
            {
                // Clipboard can fail if another process is locking it.
            }
        };

        var changelog = new Button
        {
            Text = "Changelog",
            Size = new Size(110, 34),
            Location = new Point(24, 266)
        };
        StyleButton(changelog);
        changelog.Click += (_, _) =>
        {
            using var dialog = new ChangelogForm();
            dialog.ShowDialog(this);
        };

        var close = new Button
        {
            Text = "Schließen",
            Size = new Size(110, 34),
            Location = new Point(326, 266)
        };
        StyleButton(close);
        close.Click += (_, _) => Close();

        Controls.Add(title);
        Controls.Add(copyright);
        Controls.Add(hint);
        Controls.Add(mail);
        Controls.Add(telegram);
        Controls.Add(discord);
        Controls.Add(changelog);
        Controls.Add(close);
    }

    private static LinkLabel CreateLink(string text, string? url, int x, int y)
    {
        var link = new LinkLabel
        {
            Text = text,
            AutoSize = true,
            Location = new Point(x, y),
            LinkColor = Color.FromArgb(120, 180, 255),
            ActiveLinkColor = Color.White,
            VisitedLinkColor = Color.FromArgb(120, 180, 255),
            BackColor = Color.Transparent
        };

        if (!string.IsNullOrWhiteSpace(url))
        {
            link.LinkClicked += (_, _) =>
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            };
        }

        return link;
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
