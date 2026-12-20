namespace WaoPlayer.Ui;

internal sealed class SnowOverlay : Form
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    private readonly List<Flake> _flakes = [];
    private readonly Random _random = new();
    private readonly Form _owner;

    public SnowOverlay(Form owner)
    {
        _owner = owner;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        ControlBox = false;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        DoubleBuffered = true;

        _timer.Tick += (_, _) =>
        {
            Step();
            Invalidate();
        };

        owner.Move += (_, _) => FollowOwner();
        owner.Resize += (_, _) => FollowOwner();
        owner.VisibleChanged += (_, _) => FollowOwner();
        owner.FormClosed += (_, _) => Close();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x20; // WS_EX_TRANSPARENT
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
            return cp;
        }
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            FollowOwner();
            if (!Visible)
            {
                Show(_owner);
            }

            EnsureFlakes();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            Hide();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.Magenta);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        foreach (var flake in _flakes)
        {
            using var brush = new SolidBrush(Color.FromArgb(255, 245, 248, 255));
            e.Graphics.FillEllipse(brush, flake.X, flake.Y, flake.Size, flake.Size);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void FollowOwner()
    {
        if (_owner.IsDisposed)
        {
            return;
        }

        var screen = _owner.RectangleToScreen(_owner.ClientRectangle);
        Bounds = screen;
        if (Visible)
        {
            EnsureFlakes();
        }
    }

    private void EnsureFlakes()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        var target = Math.Clamp(Width / 28, 28, 70);
        while (_flakes.Count < target)
        {
            _flakes.Add(CreateFlake(true));
        }

        while (_flakes.Count > target)
        {
            _flakes.RemoveAt(_flakes.Count - 1);
        }
    }

    private void Step()
    {
        for (var i = 0; i < _flakes.Count; i++)
        {
            var flake = _flakes[i];
            flake.Y += flake.Speed;
            flake.X += flake.Drift;
            if (flake.Y > Height + 4 || flake.X < -6 || flake.X > Width + 6)
            {
                _flakes[i] = CreateFlake(false);
            }
        }
    }

    private Flake CreateFlake(bool anywhere)
    {
        return new Flake
        {
            X = _random.Next(Math.Max(1, Width)),
            Y = anywhere ? _random.Next(Math.Max(1, Height)) : -_random.Next(8, 40),
            Size = _random.Next(2, 5),
            Speed = 0.6f + (float)_random.NextDouble() * 1.4f,
            Drift = -0.4f + (float)_random.NextDouble() * 0.8f,
            Alpha = _random.Next(90, 180)
        };
    }

    private sealed class Flake
    {
        public float X { get; set; }
        public float Y { get; set; }
        public int Size { get; set; }
        public float Speed { get; set; }
        public float Drift { get; set; }
        public int Alpha { get; set; }
    }
}
