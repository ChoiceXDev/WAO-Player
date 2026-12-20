using WaoPlayer.Ui;

namespace WaoPlayer;

internal sealed class ChangelogForm : Form
{
    public ChangelogForm()
    {
        Text = "Changelog";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(680, 640);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = Theme.BodyFont;

        var title = new Label
        {
            Text = "Was ist neu",
            Font = Theme.HeadingFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 18)
        };

        var list = new Panel
        {
            AutoScroll = true,
            BackColor = Theme.Surface,
            Location = new Point(24, 56),
            Size = new Size(632, 520),
            Padding = new Padding(16, 12, 16, 12),
            TabStop = false
        };

        var y = 12;
        var contentWidth = 580;
        for (var i = 0; i < Changelog.Entries.Count; i++)
        {
            var entry = Changelog.Entries[i];
            var version = new Label
            {
                Text = "Version " + entry.Version,
                Font = Theme.HeadingFont,
                ForeColor = Theme.TextPrimary,
                AutoSize = false,
                Location = new Point(16, y),
                Size = new Size(contentWidth, 28),
                BackColor = Theme.Surface
            };
            list.Controls.Add(version);
            y += 32;

            foreach (var item in entry.Items)
            {
                var line = new Label
                {
                    Text = "•  " + item,
                    Font = Theme.BodyFont,
                    ForeColor = Theme.TextPrimary,
                    AutoSize = false,
                    Location = new Point(20, y),
                    Size = new Size(contentWidth - 8, 24),
                    BackColor = Theme.Surface
                };
                list.Controls.Add(line);
                y += 24;
            }

            y += 10;
            if (i < Changelog.Entries.Count - 1)
            {
                var divider = new Panel
                {
                    BackColor = Theme.Border,
                    Location = new Point(16, y),
                    Size = new Size(contentWidth, 1)
                };
                list.Controls.Add(divider);
                y += 16;
            }
        }

        var close = new Button
        {
            Text = "Schließen",
            Size = new Size(110, 34),
            Location = new Point(546, 590)
        };
        close.FlatStyle = FlatStyle.Flat;
        close.FlatAppearance.BorderSize = 1;
        close.FlatAppearance.BorderColor = Theme.Border;
        close.BackColor = Theme.Surface;
        close.ForeColor = Theme.TextPrimary;
        close.Font = Theme.ButtonFont;
        close.Cursor = Cursors.Hand;
        close.UseMnemonic = false;
        close.Click += (_, _) => Close();

        Controls.Add(title);
        Controls.Add(list);
        Controls.Add(close);
        Shown += (_, _) => title.Focus();
    }
}
