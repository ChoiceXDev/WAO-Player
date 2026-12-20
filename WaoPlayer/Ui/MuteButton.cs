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
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using var fill = new SolidBrush(_hover ? Theme.SurfaceAlt : Theme.Surface);
        using var border = new Pen(_muted ? Theme.Danger : _accent, 1.4f);
        g.FillEllipse(fill, rect);
        g.DrawEllipse(border, rect);

        using var icon = new SolidBrush(_muted ? Theme.Danger : Theme.TextPrimary);
        g.FillRectangle(icon, 10, 14, 5, 8);
        Point[] speaker =
        [
            new Point(14, 12),
            new Point(22, 8),
            new Point(22, 28),
            new Point(14, 24)
        ];
        g.FillPolygon(icon, speaker);

        using var wave = new Pen(_muted ? Theme.Danger : Theme.TextPrimary, 1.6f);
        if (_muted)
        {
            g.DrawLine(wave, 24, 12, 30, 24);
            g.DrawLine(wave, 30, 12, 24, 24);
        }
        else
        {
            g.DrawArc(wave, 20, 12, 8, 12, -50, 100);
            g.DrawArc(wave, 22, 9, 12, 18, -50, 100);
        }
    }
}
