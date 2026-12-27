using System.Threading;
using System.Windows;
using KeyGuard.Models;
using KeyGuard.Services;
using KeyGuard.Views;
using Microsoft.Win32;
using WpfApp = System.Windows.Application;

namespace KeyGuard;

public partial class App : WpfApp
{
    private const string MutexName = @"Local\KeyGuard_SingleInstance_Mutex";
    private const string ShowEventName = @"Local\KeyGuard_ShowWindow_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _waitHandle;

    private SettingsService _settingsService = null!;
    private AppSettings _settings = null!;
    private InputLockService _lockService = null!;
    private TrayService _trayService = null!;
    private ToastWindow _toastWindow = null!;
    private MainWindow _mainWindow = null!;
    private readonly List<BlackoutWindow> _blackoutWindows = [];
    private bool _exiting = false;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Signal the running instance to show its window
            try
            {
                using var evt = EventWaitHandle.OpenExisting(ShowEventName);
                evt.Set();
            }
            catch { }
            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _waitHandle = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => Dispatcher.BeginInvoke(ShowMainWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        AppDomain.CurrentDomain.ProcessExit += (_, _) => EmergencyCleanup();
        DispatcherUnhandledException += (_, args) =>
        {
            EmergencyCleanup();
            args.Handled = true;
        };

        _settingsService = new SettingsService();
        _settings = _settingsService.Load();

        Strings.ApplyLanguage(_settings.Language);
        ThemeService.ApplyTheme(_settings.ThemeMode);

        _toastWindow = new ToastWindow();

        _lockService = new InputLockService(() => _settings, Dispatcher);
        _lockService.StateChanged += OnLockStateChanged;
        _lockService.ScreenBlackoutChanged += OnScreenBlackoutChanged;
        _lockService.NotificationRequested += OnNotificationRequested;

        _trayService = new TrayService(
            () => _settings,
            _lockService,
            ShowMainWindow,
            ExitApplication);
        _trayService.ApplyMenuTheme(ThemeService.IsDark);

        _mainWindow = new MainWindow(_settings, _settingsService, _lockService, _trayService, _toastWindow, ExitApplication);
        MainWindow = _mainWindow;

        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;

        bool startInTray = e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        if (!startInTray)
        {
            _mainWindow.Show();
            ThemeService.ApplyWindowChromeEffects(_mainWindow);
        }

        if (_settings.LockOnStartup)
        {
            _lockService.StartLock();
        }
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _settings.ThemeMode == "System")
        {
            Dispatcher.BeginInvoke(() =>
            {
                ThemeService.ApplyTheme("System", _mainWindow);
                _trayService.ApplyMenuTheme(ThemeService.IsDark);
                _mainWindow.RefreshThemeIcons();
            });
        }
    }

    private void OnLockStateChanged()
    {
        _trayService.RefreshTextAndState();
        _mainWindow.RefreshStateUI();
    }

    private void OnScreenBlackoutChanged()
    {
        if (_lockService.IsScreenBlackedOut)
        {
            ShowBlackoutOverlays();
        }
        else
        {
            CloseBlackoutOverlays();
        }

        _trayService.RefreshTextAndState();
        _mainWindow.RefreshStateUI();
    }

    private void OnNotificationRequested(string title, string subtitle, LockState state)
    {
        if (!_settings.ShowToastPopup) return;
        // Skip bright floating toast while screen blackout is active
        if (_lockService.IsScreenBlackedOut) return;
        int duration = state == LockState.Countdown ? 1800 : 2600;
        _toastWindow.ShowToast(title, subtitle, state, duration);
    }

    private void ShowBlackoutOverlays()
    {
        if (_blackoutWindows.Count > 0) return;

        string hint = Strings.T(
            $"按 {_settings.FormatScreenHotkey()} 恢复屏幕",
            $"Press {_settings.FormatScreenHotkey()} to restore screen");

        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var win = new BlackoutWindow(screen, hint, showHint: screen.Primary && _settings.ShowBlackoutHint);
            _blackoutWindows.Add(win);
            win.Show();
            win.StartGentleFade();
        }
    }

    private void CloseBlackoutOverlays()
    {
        if (_blackoutWindows.Count == 0) return;
        foreach (var win in _blackoutWindows)
        {
            try { win.Close(); } catch { }
        }
        _blackoutWindows.Clear();
    }

    private void ShowMainWindow()
    {
        if (_exiting) return;
        _mainWindow.ShowAndFocus();
    }

    private void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;

        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        _waitHandle?.Unregister(null);
        _showEvent?.Dispose();
        CloseBlackoutOverlays();
        _lockService.Dispose();
        _trayService.Dispose();
        _toastWindow.Close();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    private void EmergencyCleanup()
    {
        try { CloseBlackoutOverlays(); } catch { }
        try { _lockService?.RestoreCursorIfHidden(); } catch { }
    }
}
