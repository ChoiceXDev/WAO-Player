namespace WaoPlayer.Ui;

internal sealed class HighlightLabel : Label
{
    public Color HighlightColor { get; set; } = Theme.TextPrimary;
    public bool HighlightEnabled { get; set; }

    public HighlightLabel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        AutoSize = false;
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var color = HighlightEnabled ? HighlightColor : ForeColor;
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        var bounds = ClientRectangle;

        if (HighlightEnabled)
        {
            var shadow = bounds;
            shadow.Offset(1, 1);
            TextRenderer.DrawText(e.Graphics, Text, Font, shadow, Color.FromArgb(140, 0, 0, 0), flags);
        }

        TextRenderer.DrawText(e.Graphics, Text, Font, bounds, color, flags);
    }
}
