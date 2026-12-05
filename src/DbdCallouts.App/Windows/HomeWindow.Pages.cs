using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DbdCallouts.App.Windows;

// Settings and "How it works" open inside this window, in place of the home view, with a back button.
public partial class HomeWindow
{
    public bool IsOnPage => PageHost.Content is not null;

    public SettingsPage OpenSettings()
    {
        if (PageHost.Content is SettingsPage open) return open;
        var page = new SettingsPage(_app);
        page.BackRequested += ShowHome;
        ShowPage(page);
        return page;
    }

    /// <summary>Uninstall, in this window. Back goes to Settings, where it was opened from.</summary>
    public void OpenUninstall()
    {
        if (PageHost.Content is UninstallPage) return;
        var page = new UninstallPage(inApp: true, prepare: _app.PrepareUninstall);
        page.Cancelled += () => OpenSettings();
        page.Finished += FinishUninstall;
        ShowPage(page);
    }

    // Once uninstalling has started, the window stays on it; closing it quits DBDMap and deletes its files.
    private bool UninstallLocked => PageHost.Content is UninstallPage { IsRunning: true } or UninstallPage { IsFinished: true };

    // The first launch page can only be left with its own buttons.
    private bool PageLocked => UninstallLocked || PageHost.Content is WelcomePage;

    /// <summary>First launch: the welcome page, without the footer links; "Continue" hands over to the caller.</summary>
    public void OpenWelcome(Action<bool> continued, Action quit)
    {
        var page = new WelcomePage(_app.Settings);
        page.Continued += languageChanged =>
        {
            PageHost.Content = null;
            Footer.Visibility = Visibility.Visible;
            continued(languageChanged);
        };
        page.QuitRequested += quit;
        ShowPage(page);
        Footer.Visibility = Visibility.Collapsed;
    }

    /// <summary>For the screenshots of the interface: back to the home view whatever the page.</summary>
    public void DropPage()
    {
        PageHost.Content = null;
        Footer.Visibility = Visibility.Visible;
        ShowHome();
        PageHost.Visibility = Visibility.Collapsed;
        MainView.Visibility = Visibility.Visible;
    }

    private void FinishUninstall()
    {
        if (PageHost.Content is UninstallPage { IsRunning: true }) return;
        try { Services.Uninstaller.ScheduleFileDeletion(); }
        catch (Exception ex) { DbdCallouts.Core.Log.Error("Suppression des fichiers impossible", ex); }
        _app.Quit();
    }

    public void OpenGuide()
    {
        if (PageHost.Content is GuidePage) return;
        var page = new GuidePage(_app.Settings);
        page.BackRequested += ShowHome;
        ShowPage(page);
    }

    /// <summary>Maps played on this PC.</summary>
    public void OpenStats()
    {
        if (PageHost.Content is StatsPage) return;
        var page = new StatsPage(_app);
        page.BackRequested += ShowHome;
        ShowPage(page);
    }

    private void ShowPage(FrameworkElement page)
    {
        if (PageLocked) return;
        LeavePage();
        if (_searching) EndSearch();
        ThemePopup.IsOpen = false;
        MainView.Visibility = Visibility.Collapsed;
        PageHost.Content = page;
        PageHost.Visibility = Visibility.Visible;
        SlideIn(PageHost, 14);
        Dispatcher.BeginInvoke(() => page.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First)),
                               System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Back to the home view (map, status and search).</summary>
    public void ShowHome()
    {
        if (!IsOnPage || PageLocked) return;
        LeavePage();
        PageHost.Content = null;
        PageHost.Visibility = Visibility.Collapsed;
        MainView.Visibility = Visibility.Visible;
        SlideIn(MainView, -14);
        // Like after a search: the window keeps the keyboard, so typing starts a new search.
        System.Windows.Input.Keyboard.ClearFocus();
        System.Windows.Input.FocusManager.SetFocusedElement(this, this);
        Refresh();
    }

    private void LeavePage()
    {
        if (PageHost.Content is SettingsPage settings) settings.Leave();
        if (PageHost.Content is StatsPage stats) stats.Leave();
    }

    // The new view comes in with a short slide and fade, from the right for a page, from the left going back.
    private static void SlideIn(FrameworkElement view, double from)
    {
        var move = new TranslateTransform(from, 0);
        view.RenderTransform = move;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var time = TimeSpan.FromMilliseconds(220);
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, time) { EasingFunction = ease });
        view.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
    }
}
