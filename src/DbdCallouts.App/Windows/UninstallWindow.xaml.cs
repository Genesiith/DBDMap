using System.Windows;
using System.Windows.Input;
using DbdCallouts.App.Services;
using DbdCallouts.Core;

namespace DbdCallouts.App.Windows;

/// <summary>The uninstall page in a window of its own, for "Uninstall" in the Windows app list while DBDMap isn't running.</summary>
public partial class UninstallWindow : Window
{
    private readonly UninstallPage _page;
    private readonly bool _preview;

    public UninstallWindow(bool preview = false)
    {
        InitializeComponent();
        Native.ModernChrome.Apply(this);
        _preview = preview;
        _page = new UninstallPage(inApp: false, preview: preview);
        _page.Cancelled += Close;
        _page.Finished += Finish;
        PageHost.Content = _page;
    }

    public Task RunAsync() => _page.RunAsync();

    private void Finish()
    {
        if (!_preview)
        {
            try { Uninstaller.ScheduleFileDeletion(); }
            catch (Exception ex) { Log.Error("Suppression des fichiers impossible", ex); }
        }
        Close();
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (_page.IsRunning) return;
        if (_page.IsFinished) Finish();
        else Close();
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
