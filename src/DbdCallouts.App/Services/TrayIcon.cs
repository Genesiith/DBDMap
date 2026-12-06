using System.Drawing;
using System.Drawing.Drawing2D;
using DbdCallouts.Core;
using Forms = System.Windows.Forms;

namespace DbdCallouts.App.Services;

public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private Icon _image;

    public TrayIcon(AppController app)
    {
        _image = LoadIcon(Forms.SystemInformation.SmallIconSize);
        var hotkeys = app.Settings.Hotkeys;
        var menu = new Forms.ContextMenuStrip
        {
            ShowImageMargin = true,
            ShowCheckMargin = false,
            BackColor = C("SurfaceColor"),
            ForeColor = C("TextColor"),
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Forms.Padding(0, 4, 0, 4),
            Renderer = new DarkRenderer(),
        };

        var iconSize = (int)Math.Round(16 * menu.DeviceDpi / 96.0);
        menu.ImageScalingSize = new Size(iconSize, iconSize);
        var header = new Forms.ToolStripLabel(AppInfo.Name)
        {
            Font = new Font("Segoe UI Semibold", 10f),
            ForeColor = C("AccentHotColor"),
            Padding = new Forms.Padding(2, 4, 0, 5),
            Image = LoadLogo((int)Math.Round(iconSize * 1.4)),
            ImageScaling = Forms.ToolStripItemImageScaling.None,
            TextImageRelation = Forms.TextImageRelation.ImageBeforeText,
        };
        menu.Items.Add(header);
        menu.Items.Add(new Forms.ToolStripSeparator());

        var update = new Forms.ToolStripMenuItem { ForeColor = C("AccentHotColor"), Padding = new Forms.Padding(0, 3, 0, 3), Visible = false };
        update.Click += (_, _) =>
        {
            if (app.UpdateReady is not null) app.InstallUpdateNow();
            else if (app.AvailableUpdate is { } release) AppController.OpenUrl(release.Url);
        };
        var updateSeparator = new Forms.ToolStripSeparator { Visible = false };
        menu.Items.Add(update);
        menu.Items.Add(updateSeparator);

        var open = Item(Loc.T("Open DBDMap", "Ouvrir DBDMap"), null, app.OpenHome);
        open.Font = new Font("Segoe UI Semibold", 9.5f);
        menu.Items.Add(new Forms.ToolStripSeparator());

        Item(ActionLabels.Search, hotkeys.Search, app.OpenSearch);
        var mapOn = Check(ActionLabels.MapOnScreen, hotkeys.ToggleOverlay);
        mapOn.Click += (_, _) => app.SetMapOn(!app.MapOn);

        menu.Opening += (_, _) =>
        {
            var release = app.AvailableUpdate;
            var ready = app.UpdateReady;
            update.Visible = updateSeparator.Visible = release is not null || ready is not null;
            if (ready is not null) update.Text = Loc.T($"Install DBDMap {ready.ToString(3)}", $"Installer DBDMap {ready.ToString(3)}");
            else if (release is not null) update.Text = Loc.T($"Download DBDMap {release.Version.ToString(3)}", $"Télécharger DBDMap {release.Version.ToString(3)}");
            mapOn.Checked = app.MapOn;
        };

        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(Loc.T("Settings", "Réglages"), null, app.OpenSettings);
        Item(Loc.T("Quit DBDMap", "Quitter DBDMap"), null, app.Quit);

        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            Text = AppInfo.Name,
            ContextMenuStrip = menu,
            Visible = true,
        };
        ThemeService.Changed += () =>
        {
            menu.BackColor = C("SurfaceColor");
            menu.ForeColor = C("TextColor");
            header.ForeColor = update.ForeColor = C("AccentHotColor");
            header.Image = LoadLogo((int)Math.Round(iconSize * 1.4));
            var old = _image;
            _image = LoadIcon(Forms.SystemInformation.SmallIconSize);
            _icon.Icon = _image;
            old.Dispose();
        };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) app.OpenHome(); };
        // Hovering the icon says what DBDMap is doing, without opening anything.
        _icon.MouseMove += (_, _) => _icon.Text = StatusText(app);
        _icon.BalloonTipClicked += (_, _) => _balloonClick?.Invoke();
        _icon.BalloonTipClosed += (_, _) => _balloonClick = null;

        Forms.ToolStripMenuItem Item(string text, string? hotkey, Action action)
        {
            var item = new Forms.ToolStripMenuItem(text) { ShortcutKeyDisplayString = Shortcut(hotkey), Padding = new Forms.Padding(0, 3, 0, 3) };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }

        Forms.ToolStripMenuItem Check(string text, string? hotkey)
        {
            var item = new Forms.ToolStripMenuItem(text)
            {
                CheckOnClick = true,
                ShortcutKeyDisplayString = Shortcut(hotkey),
                Padding = new Forms.Padding(0, 3, 0, 3),
            };
            menu.Items.Add(item);
            return item;
        }

        static string? Shortcut(string? hotkey) => string.IsNullOrWhiteSpace(hotkey) ? null : hotkey;
    }

    private Action? _balloonClick;

    public void ShowBalloon(string title, string text, Action? onClick = null)
    {
        _balloonClick = onClick;
        _icon.ShowBalloonTip(6000, title, text, Forms.ToolTipIcon.None);
    }

    public async Task SnapshotMenuAsync(string path)
    {
        var menu = _icon.ContextMenuStrip!;
        menu.Show(new Point(40, 40));
        await Task.Delay(400);
        var bounds = menu.Bounds;
        using (var bitmap = new Bitmap(bounds.Width, bounds.Height))
        {
            using (var g = Graphics.FromImage(bitmap)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
        menu.Close();
    }

    // The icon and the menu logo take the accent colour of the theme.
    public static Icon LoadIcon(Size size)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DBDMap.ico"));
        using var stream = resource!.Stream;
        var icon = new Icon(stream, size);
        if (ThemeService.AccentId == "red") return icon;
        using (icon)
        using (var bitmap = icon.ToBitmap())
        using (var recolored = ThemeService.Recolor(bitmap))
        {
            var handle = recolored.GetHicon();
            var result = (Icon)Icon.FromHandle(handle).Clone();
            DestroyIcon(handle);
            return result;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    private static Color C(string key)
    {
        var c = ThemeService.Solid(key);
        return Color.FromArgb(c.A, c.R, c.G, c.B);
    }

    private static Bitmap LoadLogo(int size)
    {
        var file = ThemeService.IsLight ? "DBDMap.png" : "DBDMap-light.png";
        var resource = System.Windows.Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/{file}"));
        using var stream = resource!.Stream;
        using var original = new Bitmap(stream);
        using var source = ThemeService.Recolor(original);
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, size, size);
        return bitmap;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _image.Dispose();
    }

    private sealed class DarkRenderer : Forms.ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            var isShortcut = e.Item is Forms.ToolStripMenuItem item && item.ShortcutKeyDisplayString == e.Text && e.Text != item.Text;
            if (e.Item is not Forms.ToolStripLabel)
                e.TextColor = isShortcut ? C("MutedColor") : C("TextColor");
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using var path = Rounded(r, 5);
            using var brush = new SolidBrush(C("AccentSoftColor"));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            using var pen = new Pen(C("AccentHotColor"), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new[]
            {
                new PointF(r.Left + r.Width * 0.2f, r.Top + r.Height * 0.55f),
                new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.75f),
                new PointF(r.Left + r.Width * 0.8f, r.Top + r.Height * 0.3f),
            });
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            var d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    private sealed class DarkColors : Forms.ProfessionalColorTable
    {
        public override Color MenuItemSelected => C("AccentSoftColor");
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuBorder => C("BorderColor");
        public override Color ToolStripDropDownBackground => C("SurfaceColor");
        public override Color SeparatorDark => C("BorderColor");
        public override Color SeparatorLight => C("SurfaceColor");
        public override Color ImageMarginGradientBegin => C("SurfaceColor");
        public override Color ImageMarginGradientMiddle => C("SurfaceColor");
        public override Color ImageMarginGradientEnd => C("SurfaceColor");
    }

    // Windows cuts the text of this tooltip at 127 characters.
    private static string StatusText(AppController app)
    {
        var status = AppStatus.Of(app);
        var text = $"DBDMap : {status.Badge}";
        if (status.MapName is { } map) text += $" ({map})";
        else if (status.Headline != status.Badge) text += $"{Environment.NewLine}{status.Headline}";
        if (!app.MapOn) text += Environment.NewLine + Core.Loc.T("Map off", "Map désactivée");
        return text.Length > 127 ? text[..127] : text;
    }
}
