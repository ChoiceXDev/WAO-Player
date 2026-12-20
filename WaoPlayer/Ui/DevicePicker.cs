using System.Drawing.Drawing2D;

namespace WaoPlayer.Ui;

internal sealed class DevicePicker : Control
{
    private readonly List<DeviceChoice> _items = [];
    private ToolStripDropDown? _dropDown;
    private int _selectedIndex = -1;
    private bool _hover;
    private Color _accent = Theme.Border;

    public DevicePicker()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        Size = new Size(280, 32);
        Cursor = Cursors.Hand;
        TabStop = true;
        BackColor = Theme.Surface;
        Font = Theme.BodyFont;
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

    public DeviceChoice? SelectedItem =>
        _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;

    public event EventHandler? SelectedIndexChanged;

    public void SetItems(IEnumerable<DeviceChoice> items, string? selectedId)
    {
        _items.Clear();
        _items.AddRange(items);
        _selectedIndex = _items.FindIndex(item => string.Equals(item.Id, selectedId, StringComparison.Ordinal));
        if (_selectedIndex < 0 && _items.Count > 0)
        {
            _selectedIndex = 0;
        }

        Invalidate();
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

    protected override void OnClick(EventArgs e)
    {
        ShowDropDown();
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = RoundRect(bounds, 8);
        using var fill = new SolidBrush(_hover ? Theme.SurfaceAlt : Color.FromArgb(26, 26, 34));
        using var border = new Pen(_hover ? _accent : Theme.Border);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        var text = SelectedItem?.Name ?? "Kein Gerät";
        var textBounds = new Rectangle(12, 0, Width - 36, Height);
        TextRenderer.DrawText(g, text, Font, textBounds, Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var arrow = new Pen(Theme.TextMuted, 1.6f);
        var cx = Width - 16;
        var cy = Height / 2;
        Point[] arrowPoints = [new Point(cx - 5, cy - 2), new Point(cx, cy + 3), new Point(cx + 5, cy - 2)];
        g.DrawLines(arrow, arrowPoints);
    }

    private void ShowDropDown()
    {
        _dropDown?.Close();
        var list = new ListBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextPrimary,
            Font = Theme.BodyFont,
            IntegralHeight = false,
            ItemHeight = 28,
            Width = Width,
            Height = Math.Min(168, Math.Max(28, _items.Count * 28))
        };

        foreach (var item in _items)
        {
            list.Items.Add(item);
        }

        if (_selectedIndex >= 0)
        {
            list.SelectedIndex = _selectedIndex;
        }

        list.Click += (_, _) =>
        {
            if (list.SelectedIndex >= 0 && list.SelectedIndex != _selectedIndex)
            {
                _selectedIndex = list.SelectedIndex;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
            else if (list.SelectedIndex >= 0)
            {
                _selectedIndex = list.SelectedIndex;
                Invalidate();
            }

            _dropDown?.Close();
        };

        var host = new ToolStripControlHost(list)
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = false,
            Size = list.Size
        };
        _dropDown = new ToolStripDropDown
        {
            Padding = Padding.Empty,
            BackColor = Theme.Surface
        };
        _dropDown.Items.Add(host);
        _dropDown.Show(this, 0, Height);
    }

    private static GraphicsPath RoundRect(Rectangle bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2f;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal sealed record DeviceChoice(string Id, string Name)
    {
        public override string ToString() => Name;
    }
}
