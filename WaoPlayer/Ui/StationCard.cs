using WaoPlayer.Models;

namespace WaoPlayer.Ui;

internal sealed class StationCard : Control
{
    private readonly Station _station;
    private readonly Image? _logo;
    private bool _hover;
    private bool _favorite;

    public StationCard(Station station)
    {
        _station = station;
        _logo = Theme.LoadAssetImage(station.LogoFileName);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Size = new Size(420, 150);
        BackColor = Theme.Surface;
        TabStop = true;
    }

    public Station Station => _station;

    public bool IsFavorite
    {
        get => _favorite;
        set
        {
            if (_favorite == value)
            {
                return;
            }

            _favorite = value;
            Invalidate();
        }
    }

    public event EventHandler? StationChosen;
    public event EventHandler? FavoriteToggled;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (FavoriteBounds.Contains(e.Location))
        {
            FavoriteToggled?.Invoke(this, EventArgs.Empty);
            return;
        }

        base.OnMouseClick(e);
    }

    protected override void OnClick(EventArgs e)
    {
        if (e is MouseEventArgs mouse && FavoriteBounds.Contains(mouse.Location))
        {
            return;
        }

        StationChosen?.Invoke(this, EventArgs.Empty);
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            StationChosen?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Theme.Background);

        var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
        using var path = RoundedRect(bounds, 18);
        using var fill = new SolidBrush(_hover ? Theme.SurfaceAlt : Theme.Surface);
        using var border = new Pen(_hover ? _station.Accent : Theme.Border, _hover ? 2.4f : 1.2f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        using var accentBrush = new SolidBrush(_station.Accent);
        g.FillRectangle(accentBrush, 18, 22, 6, Height - 44);

        if (_logo is not null)
        {
            var logoWidth = Math.Min(340, Width - 70);
            var logoHeight = (int)(_logo.Height * (logoWidth / (float)_logo.Width));
            logoHeight = Math.Min(logoHeight, 78);
            logoWidth = (int)(_logo.Width * (logoHeight / (float)_logo.Height));
            var logoRect = new Rectangle(42, 24, logoWidth, logoHeight);
            g.DrawImage(_logo, logoRect);
        }
        else
        {
            TextRenderer.DrawText(g, _station.DisplayName, Theme.HeadingFont, new Point(42, 36), Theme.TextPrimary);
        }

        TextRenderer.DrawText(
            g,
            _station.StyleHint,
            Theme.SmallFont,
            new Rectangle(42, Height - 48, Width - 160, 22),
            Theme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        var favoriteText = _favorite ? "Favorit" : "Als Favorit";
        TextRenderer.DrawText(
            g,
            favoriteText,
            Theme.SmallFont,
            FavoriteBounds,
            _favorite ? _station.Accent : Theme.TextMuted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }

    private Rectangle FavoriteBounds => new(Width - 130, Height - 50, 108, 24);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logo?.Dispose();
        }

        base.Dispose(disposing);
    }

    private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
