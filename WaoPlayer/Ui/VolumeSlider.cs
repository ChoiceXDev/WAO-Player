using System.Drawing.Drawing2D;

namespace WaoPlayer.Ui;

internal sealed class VolumeSlider : Control
{
    private int _value = 70;
    private bool _dragging;
    private Color _accent = Color.White;

    public VolumeSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        Size = new Size(220, 28);
        Cursor = Cursors.Hand;
        TabStop = true;
        BackColor = Theme.Surface;
    }

    public int Minimum { get; set; }
    public int Maximum { get; set; } = 100;

    public int Value
    {
        get => _value;
        set
        {
            var next = Math.Clamp(value, Minimum, Maximum);
            if (_value == next)
            {
                return;
            }

            _value = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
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

    public event EventHandler? ValueChanged;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var track = TrackBounds();
        using var trackPath = RoundRect(track, track.Height / 2f);
        using var trackBrush = new SolidBrush(Theme.SurfaceAlt);
        g.FillPath(trackBrush, trackPath);

        var fillWidth = Math.Max(track.Height, (int)Math.Round(track.Width * Ratio()));
        var fill = new Rectangle(track.X, track.Y, Math.Min(track.Width, fillWidth), track.Height);
        using var fillPath = RoundRect(fill, fill.Height / 2f);
        using var fillBrush = new SolidBrush(_accent);
        g.FillPath(fillBrush, fillPath);

        var thumb = ThumbBounds();
        using var thumbBrush = new SolidBrush(Color.White);
        using var thumbBorder = new Pen(_accent, 2f);
        g.FillEllipse(thumbBrush, thumb);
        g.DrawEllipse(thumbBorder, thumb);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            Capture = true;
            SetValueFromX(e.X);
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            SetValueFromX(e.X);
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        Capture = false;
        base.OnMouseUp(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Left or Keys.Down)
        {
            Value -= 1;
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Right or Keys.Up)
        {
            Value += 1;
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    private void SetValueFromX(int x)
    {
        var track = TrackBounds();
        var ratio = track.Width <= 0 ? 0 : (x - track.X) / (float)track.Width;
        Value = Minimum + (int)Math.Round(Math.Clamp(ratio, 0f, 1f) * (Maximum - Minimum));
    }

    private float Ratio()
    {
        var span = Math.Max(1, Maximum - Minimum);
        return (_value - Minimum) / (float)span;
    }

    private Rectangle TrackBounds()
    {
        var y = Height / 2 - 3;
        return new Rectangle(8, y, Math.Max(16, Width - 16), 6);
    }

    private Rectangle ThumbBounds()
    {
        var track = TrackBounds();
        var x = track.X + (int)Math.Round(track.Width * Ratio()) - 8;
        return new Rectangle(x, Height / 2 - 8, 16, 16);
    }

    private static GraphicsPath RoundRect(Rectangle bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(1f, radius * 2f);
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
