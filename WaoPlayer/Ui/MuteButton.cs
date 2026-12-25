using System.Drawing.Drawing2D;

namespace WaoPlayer.Ui;

internal sealed class MuteButton : Control
{
    private bool _hover;
    private bool _muted;
    private Color _accent = Color.White;

    public MuteButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        Size = new Size(36, 36);
        Cursor = Cursors.Hand;
        TabStop = true;
        BackColor = Theme.Surface;
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            Invalidate();
        }
    }

    public Color Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            Invalidate();
        }
    }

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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new RectangleF(1.5f, 1.5f, Width - 4f, Height - 4f);
        using var fill = new SolidBrush(_hover ? Theme.SurfaceAlt : Theme.Surface);
        using var border = new Pen(_muted ? Theme.Danger : _accent, 1.4f);
        g.FillEllipse(fill, rect);
        g.DrawEllipse(border, rect);

        var cx = Width / 2f;
        var cy = Height / 2f;
        var iconColor = _muted ? Theme.Danger : Theme.TextPrimary;
        using var icon = new SolidBrush(iconColor);

        var bodyLeft = cx - 8.2f;
        var bodyTop = cy - 3.2f;
        g.FillRectangle(icon, bodyLeft, bodyTop, 4.2f, 6.4f);

        PointF[] speaker =
        [
            new PointF(bodyLeft + 3.6f, cy - 3.4f),
            new PointF(cx + 1.6f, cy - 7.2f),
            new PointF(cx + 1.6f, cy + 7.2f),
            new PointF(bodyLeft + 3.6f, cy + 3.4f)
        ];
        g.FillPolygon(icon, speaker);

        using var wave = new Pen(iconColor, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        if (_muted)
        {
            g.DrawLine(wave, cx + 3.6f, cy - 4.4f, cx + 8.4f, cy + 4.4f);
            g.DrawLine(wave, cx + 8.4f, cy - 4.4f, cx + 3.6f, cy + 4.4f);
        }
        else
        {
            g.DrawArc(wave, cx + 1.2f, cy - 4.6f, 6.2f, 9.2f, -55, 110);
            g.DrawArc(wave, cx + 2.6f, cy - 7.0f, 9.0f, 14.0f, -55, 110);
        }
    }
}
