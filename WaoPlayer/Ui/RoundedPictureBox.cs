using System.Drawing.Drawing2D;

namespace WaoPlayer.Ui;

internal sealed class RoundedPictureBox : PictureBox
{
    public float CornerRadiusRatio { get; set; } = 0.05f;

    public RoundedPictureBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SizeMode = PictureBoxSizeMode.Zoom;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        pe.Graphics.Clear(BackColor);

        using var path = CreateRoundPath(ClientRectangle);
        pe.Graphics.SetClip(path);

        if (Image is not null)
        {
            var dest = GetZoomRectangle(Image.Size, ClientRectangle);
            pe.Graphics.DrawImage(Image, dest);
        }

        pe.Graphics.ResetClip();
    }

    private void UpdateRegion()
    {
        using var path = CreateRoundPath(ClientRectangle);
        Region?.Dispose();
        Region = new Region(path);
    }

    private GraphicsPath CreateRoundPath(Rectangle bounds)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 1 || bounds.Height <= 1)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var radius = Math.Max(2f, Math.Min(bounds.Width, bounds.Height) * CornerRadiusRatio);
        var diameter = radius * 2f;
        var arc = new RectangleF(bounds.X, bounds.Y, diameter, diameter);

        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Rectangle GetZoomRectangle(Size imageSize, Rectangle bounds)
    {
        if (imageSize.Width <= 0 || imageSize.Height <= 0)
        {
            return bounds;
        }

        var ratio = Math.Min(bounds.Width / (float)imageSize.Width, bounds.Height / (float)imageSize.Height);
        var width = Math.Max(1, (int)Math.Round(imageSize.Width * ratio));
        var height = Math.Max(1, (int)Math.Round(imageSize.Height * ratio));
        var x = bounds.X + (bounds.Width - width) / 2;
        var y = bounds.Y + (bounds.Height - height) / 2;
        return new Rectangle(x, y, width, height);
    }
}
