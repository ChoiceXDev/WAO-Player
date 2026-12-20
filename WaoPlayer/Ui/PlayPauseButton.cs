namespace WaoPlayer.Ui;

internal sealed class PlayPauseButton : Control
{
    private bool _hover;
    private bool _playing;
    private Color _accent = Color.White;

    public PlayPauseButton()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.StandardClick, true);
        Cursor = Cursors.Hand;
        Size = new Size(68, 68);
        TabStop = true;
    }

    public bool IsPlaying
    {
        get => _playing;
        set
        {
            _playing = value;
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
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Background);

        var rect = new Rectangle(3, 3, Width - 7, Height - 7);
        using var fill = new SolidBrush(_hover ? ControlPaint.Light(_accent) : _accent);
        g.FillEllipse(fill, rect);

        using var iconBrush = new SolidBrush(Color.FromArgb(18, 18, 22));
        if (_playing)
        {
            g.FillRectangle(iconBrush, 24, 20, 8, 28);
            g.FillRectangle(iconBrush, 38, 20, 8, 28);
        }
        else
        {
            Point[] triangle =
            [
                new Point(27, 20),
                new Point(27, 48),
                new Point(50, 34)
            ];
            g.FillPolygon(iconBrush, triangle);
        }
    }
}
