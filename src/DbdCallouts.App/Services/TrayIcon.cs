using System.Drawing;
using System.Drawing.Drawing2D;
using DbdCallouts.Core;
using Forms = System.Windows.Forms;

namespace DbdCallouts.App.Services;

public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Icon _image;

    public TrayIcon(AppController app)
    {
        _image = LoadIcon(Forms.SystemInformation.SmallIconSize);
        var hotkeys = app.Settings.Hotkeys;
        var menu = new Forms.ContextMenuStrip
        {
            ShowImageMargin = true,
            ShowCheckMargin = false,
            BackColor = Color.FromArgb(21, 21, 24),
            ForeColor = Color.FromArgb(236, 232, 228),
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Forms.Padding(0, 4, 0, 4),
            Renderer = new DarkRenderer(),
        };

        var iconSize = (int)Math.Round(16 * menu.DeviceDpi / 96.0);
        menu.ImageScalingSize = new Size(iconSize, iconSize);
        var header = new Forms.ToolStripLabel(AppInfo.Name)
        {
            Font = new Font("Segoe UI Semibold", 10f),
            ForeColor = Color.FromArgb(215, 32, 44),
            Padding = new Forms.Padding(2, 4, 0, 5),
            Image = LoadLogo((int)Math.Round(iconSize * 1.4)),
            ImageScaling = Forms.ToolStripItemImageScaling.None,
            TextImageRelation = Forms.TextImageRelation.ImageBeforeText,
        };
        menu.Items.Add(header);
        menu.Items.Add(new Forms.ToolStripSeparator());

        var update = new Forms.ToolStripMenuItem { ForeColor = Color.FromArgb(240, 90, 96), Padding = new Forms.Padding(0, 3, 0, 3), Visible = false };
        update.Click += (_, _) => { if (app.AvailableUpdate is { } release) AppController.OpenUrl(release.Url); };
        var updateSeparator = new Forms.ToolStripSeparator { Visible = false };
        menu.Items.Add(update);
        menu.Items.Add(updateSeparator);

        Item(ActionLabels.Search, hotkeys.Search, app.OpenSearch);
        var mapOn = Check(Loc.T("Show the map", "Afficher la map"), hotkeys.ToggleOverlay);
        mapOn.Click += (_, _) => app.ToggleOverlay();
        Item(ActionLabels.EditMode, hotkeys.EditMode, app.ToggleEditMode);
        Item(ActionLabels.Redetect, hotkeys.Redetect, app.Redetect);
        menu.Items.Add(new Forms.ToolStripSeparator());

        var detection = Check(Loc.T("Automatic detection", "Détection automatique"), null);
        detection.Click += (_, _) => app.SetDetectionEnabled(detection.Checked);
        var killer = Check(Loc.T("Killer mode", "Mode Tueur"), hotkeys.ToggleRole);
        killer.Click += (_, _) => app.ToggleRole();
        var debug = Check(Loc.T("Debug mode", "Mode debug"), null);
        debug.Click += (_, _) => app.SetDebugMode(debug.Checked);
        menu.Opening += (_, _) =>
        {
            var release = app.AvailableUpdate;
            update.Visible = updateSeparator.Visible = release is not null;
            if (release is not null) update.Text = Loc.T($"Download DBDMap {release.Version.ToString(3)}", $"Télécharger DBDMap {release.Version.ToString(3)}");
            mapOn.Checked = app.MapOn;
            detection.Checked = app.Settings.Detection.Enabled;
            killer.Checked = app.Settings.Role == Core.Settings.PlayerRole.Killer;
            debug.Checked = app.Settings.DebugMode;
        };

        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(Loc.T("Settings", "Réglages"), null, app.OpenSettings).Image = Glyph('', iconSize);
        Item(Loc.T("How it works", "Comment ça marche"), null, app.OpenGuide).Image = Glyph('', iconSize);
        Item(Loc.T("Send feedback", "Donner mon avis"), null, () => AppController.OpenUrl(AppInfo.FeedbackUrl)).Image = Glyph('', iconSize);
        Item(Loc.T("Open logs folder", "Ouvrir le dossier des logs"), null, app.OpenLogsFolder);
        Item(Loc.T("Uninstall DBDMap", "Désinstaller DBDMap"), null, app.Uninstall);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(Loc.T("Quit", "Quitter"), null, app.Quit);

        _icon = new Forms.NotifyIcon
        {
            Icon = _image,
            Text = AppInfo.Name,
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) app.OpenSearch(); };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) app.OpenSettings(); };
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

    public static Icon LoadIcon(Size size)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DBDMap.ico"));
        using var stream = resource!.Stream;
        return new Icon(stream, size);
    }

    private static Bitmap LoadLogo(int size)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DBDMap-light.png"));
        using var stream = resource!.Stream;
        using var source = new Bitmap(stream);
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, size, size);
        return bitmap;
    }

    private static Bitmap Glyph(char glyph, int size)
    {
        var family = new System.Drawing.Text.InstalledFontCollection().Families.Any(f => f.Name == "Segoe Fluent Icons")
            ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font = new Font(family, size * 0.85f, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.FromArgb(240, 90, 96));
        using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph.ToString(), font, brush, new RectangleF(0, 0, size, size), format);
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
                e.TextColor = isShortcut ? Color.FromArgb(142, 140, 147) : Color.FromArgb(236, 232, 228);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using var path = Rounded(r, 5);
            using var brush = new SolidBrush(Color.FromArgb(59, 14, 18));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            using var pen = new Pen(Color.FromArgb(215, 32, 44), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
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
        public override Color MenuItemSelected => Color.FromArgb(59, 14, 18);
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuBorder => Color.FromArgb(42, 42, 48);
        public override Color ToolStripDropDownBackground => Color.FromArgb(21, 21, 24);
        public override Color SeparatorDark => Color.FromArgb(42, 42, 48);
        public override Color SeparatorLight => Color.FromArgb(21, 21, 24);
        public override Color ImageMarginGradientBegin => Color.FromArgb(21, 21, 24);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(21, 21, 24);
        public override Color ImageMarginGradientEnd => Color.FromArgb(21, 21, 24);
    }
}
