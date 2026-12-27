using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KeyGuard.Models;
using KeyGuard.Services;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace KeyGuard.Views;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsService _settingsService;
    private readonly InputLockService _lockService;
    private readonly TrayService _trayService;
    private readonly ToastWindow _toastWindow;
    private readonly Action _exitApp;

    private static readonly BitmapImage UnlockedIconSource = new(new Uri("pack://application:,,,/Assets/tray_unlocked.png"));
    private static readonly BitmapImage LockedIconSource = new(new Uri("pack://application:,,,/Assets/tray_locked.png"));

    private bool _isLoadingUI = true;
    private bool _allowClose = false;
    private bool _recordingScreenHotkey = false;

    public MainWindow(
        AppSettings settings,
        SettingsService settingsService,
        InputLockService lockService,
        TrayService trayService,
        ToastWindow toastWindow,
        Action exitApp)
    {
        InitializeComponent();
        MaxHeight = Math.Max(480, SystemParameters.WorkArea.Height - 24);

        _settings = settings;
        _settingsService = settingsService;
        _lockService = lockService;
        _trayService = trayService;
        _toastWindow = toastWindow;
        _exitApp = exitApp;

        LoadSettingsIntoUI();
        ApplyLocalization();
        RefreshThemeIcons();
        RefreshStateUI();
        _isLoadingUI = false;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ThemeService.ApplyWindowChromeEffects(this);
    }

    private void LoadSettingsIntoUI()
    {
        _isLoadingUI = true;

        if (_settings.LockKeyboard && _settings.LockMouse)
            ModeBoth.IsChecked = true;
        else if (_settings.LockMouse)
            ModeMouse.IsChecked = true;
        else
            ModeKeyboard.IsChecked = true;

        SliderCountdown.Value = _settings.CountdownSeconds;
        SliderIdle.Value = _settings.IdleLockMinutes;

        ChkAllowMouseMove.IsChecked = _settings.AllowMouseMovement;
        ChkHideCursor.IsChecked = _settings.HideMouseCursor;
        ChkBlackoutHint.IsChecked = _settings.ShowBlackoutHint;
        ChkToast.IsChecked = _settings.ShowToastPopup;
        ChkSound.IsChecked = _settings.PlaySound;

        ChkCadUnlock.IsChecked = _settings.UnlockWithCtrlAltDel;
        ChkLockUser.IsChecked = _settings.LockUserOnUnlock;
        ChkAutoStart.IsChecked = _settings.StartWithWindows;
        ChkLockOnStart.IsChecked = _settings.LockOnStartup;
        ChkDoubleClickTray.IsChecked = _settings.DoubleClickTrayToToggle;
        ChkHideTray.IsChecked = _settings.HideTrayWhenLocked;

        SelectComboByTag(CmbTheme, _settings.ThemeMode);
        SelectComboByTag(CmbLang, _settings.Language);

        BtnRecordHotkey.Content = _settings.FormatHotkey();
        BtnRecordScreenHotkey.Content = _settings.FormatScreenHotkey();
        HeroHotkeyBadge.Text = _settings.FormatHotkey();
        BlackoutHotkeyBadge.Text = _settings.FormatScreenHotkey();
        UpdateSliderLabels();

        _isLoadingUI = false;
    }

    private void SaveSettings()
    {
        if (_isLoadingUI) return;
        _settingsService.Save(_settings);
        _trayService.RefreshTextAndState();
    }

    public void RefreshStateUI()
    {
        var state = _lockService.State;
        bool isBlacked = _lockService.IsScreenBlackedOut;
        bool anyLocked = state == LockState.Locked || isBlacked;
        Icon = anyLocked ? LockedIconSource : UnlockedIconSource;
        TitleLogoImage.Source = anyLocked ? LockedIconSource : UnlockedIconSource;

        switch (state)
        {
            case LockState.Locked:
                HeroIconBg.SetResourceReference(Border.BackgroundProperty, "DangerSoft");
                HeroIconGlyph.SetResourceReference(TextBlock.ForegroundProperty, "DangerPrimary");
                HeroIconGlyph.Text = "\uE72E"; // Lock
                HeroStatusTitle.Text = (_lockService.ActiveLockKeyboard, _lockService.ActiveLockMouse) switch
                {
                    (true, true) => Strings.T("键鼠已锁定", "Input Locked"),
                    (true, false) => Strings.T("键盘已锁定", "Keyboard Locked"),
                    _ => Strings.T("鼠标已锁定", "Mouse Locked")
                };
                HeroStatusSub.Text = Strings.T("按快捷键解锁", "To unlock");
                BtnMainAction.SetResourceReference(BackgroundProperty, "DangerPrimary");
                BtnMainIcon.Text = "\uE785"; // Unlock
                BtnMainText.Text = Strings.T("立即解锁", "Unlock");
                break;

            case LockState.Countdown:
                HeroIconBg.SetResourceReference(Border.BackgroundProperty, "WarningSoft");
                HeroIconGlyph.SetResourceReference(TextBlock.ForegroundProperty, "WarningPrimary");
                HeroIconGlyph.Text = "\uE916"; // Timer
                HeroStatusTitle.Text = Strings.T($"倒计时 {_lockService.CountdownRemaining} 秒…", $"Locking in {_lockService.CountdownRemaining}s…");
                HeroStatusSub.Text = Strings.T("即将锁定输入", "Lock pending");
                BtnMainAction.SetResourceReference(BackgroundProperty, "WarningPrimary");
                BtnMainIcon.Text = "\uE711"; // Cancel
                BtnMainText.Text = Strings.T("取消锁定", "Cancel");
                break;

            default:
                HeroIconBg.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
                HeroIconGlyph.SetResourceReference(TextBlock.ForegroundProperty, "AccentPrimary");
                HeroIconGlyph.Text = "\uE785"; // Unlock
                HeroStatusTitle.Text = Strings.T("输入正常", "Input Ready");
                HeroStatusSub.Text = Strings.T("锁定 / 解锁", "Lock / unlock");
                BtnMainAction.SetResourceReference(BackgroundProperty, "AccentPrimary");
                BtnMainIcon.Text = "\uE72E"; // Lock
                BtnMainText.Text = Strings.T("锁定输入", "Lock Input");
                break;
        }

        HeroHotkeyBadge.Text = _settings.FormatHotkey();
        BlackoutHotkeyBadge.Text = _settings.FormatScreenHotkey();

        if (isBlacked)
        {
            BlackoutIconBg.SetResourceReference(Border.BackgroundProperty, "DangerSoft");
            BlackoutIconGlyph.SetResourceReference(TextBlock.ForegroundProperty, "DangerPrimary");
            BtnBlackoutAction.SetResourceReference(BackgroundProperty, "DangerPrimary");
            BtnBlackoutIcon.Text = "\uE706";
            BtnBlackoutText.Text = Strings.T("恢复屏幕", "Restore");
        }
        else
        {
            BlackoutIconBg.SetResourceReference(Border.BackgroundProperty, "ChipBg");
            BlackoutIconGlyph.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            BtnBlackoutAction.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 36, 48));
            BtnBlackoutIcon.Text = "\uE708";
            BtnBlackoutText.Text = Strings.T("立即黑屏", "Blackout");
        }
    }

    public void RefreshThemeIcons()
    {
        ThemeIconText.Text = ThemeService.IsDark ? "\uE706" : "\uE708"; // Sun in dark mode, Moon in light mode
    }

    private void ApplyLocalization()
    {
        BadgeSubText.Text = Strings.T("键盾", "Locker");
        LblModeKb.Text = Strings.T("仅锁键盘", "Keyboard");
        LblModeMouse.Text = Strings.T("仅锁鼠标", "Mouse");
        LblModeBoth.Text = Strings.T("键盘 + 鼠标", "Both");

        BlackoutTitle.Text = Strings.T("屏幕遮挡", "Blackout Screen");
        BlackoutSub.Text = Strings.T("仅关闭画面", "Display only");

        TabGeneral.Content = Strings.T("锁定与反馈", "Lock & Alerts");
        TabSystem.Content = Strings.T("快捷键与系统", "Hotkey & System");

        LblCountdownTitle.Text = Strings.T("锁定前倒计时", "Countdown before locking");
        LblIdleTitle.Text = Strings.T("空闲自动锁定", "Auto-lock when idle");

        LblAllowMouseMove.Text = Strings.T("锁定时允许移动鼠标", "Allow mouse movement");
        LblAllowMouseMoveSub.Text = Strings.T("仅屏蔽点击与滚轮（锁鼠标模式生效）", "Block clicks & scroll only when mouse is locked");
        LblHideCursor.Text = Strings.T("锁定时隐藏鼠标指针", "Hide mouse cursor");
        LblHideCursorSub.Text = Strings.T("解锁或退出时自动恢复显示", "Automatically restored on unlock or exit");

        LblToast.Text = Strings.T("显示悬浮状态提示条", "Show floating status toast");
        LblToastSub.Text = Strings.T("底部半透明气泡提示，不抢占焦点", "Click-through pill notification, never steals focus");
        LblSound.Text = Strings.T("播放轻柔提示音", "Play subtle sound cues");
        LblSoundSub.Text = Strings.T("锁定、解锁与倒计时声音反馈", "Soft chime for lock, unlock & countdown");

        LblHotkeyTitle.Text = Strings.T("全局锁定 / 解锁快捷键", "Input lock hotkey");
        LblHotkeyHint.Text = Strings.T("点击右侧按键后按下组合键即可修改", "Click badge and press a key combination");
        LblScreenHotkeyTitle.Text = Strings.T("全局屏幕遮挡快捷键", "Screen blackout hotkey");
        LblScreenHotkeyHint.Text = Strings.T("独立触发全屏变黑与恢复", "Independently toggles pure black screen");
        LblBlackoutHint.Text = Strings.T("黑屏时显示底部解锁提示", "Show subtle unlock hint on blackout");
        LblBlackoutHintSub.Text = Strings.T("极暗小字提示快捷键，关闭则为完全纯黑", "Dim text at bottom; off for pure black");

        LblCadUnlock.Text = Strings.T("允许 Ctrl + Alt + Del 紧急解锁", "Unlock with Ctrl + Alt + Del");
        LblCadUnlockSub.Text = Strings.T("防止忘记快捷键时无法操作电脑", "Safety fallback in case you forget your hotkey");
        LblLockUser.Text = Strings.T("解锁后自动锁定 Windows 账户", "Lock Windows session on unlock");
        LblLockUserSub.Text = Strings.T("相当于解除防误触后立即执行 Win + L", "Triggers Win + L right after unlocking");

        LblAutoStart.Text = Strings.T("开机自启动", "Launch at Windows startup");
        LblAutoStartSub.Text = Strings.T("登录 Windows 后静默驻留托盘（无需管理员）", "Starts quietly in system tray (no admin needed)");
        LblLockOnStart.Text = Strings.T("打开软件时自动锁定", "Lock on application startup");
        LblLockOnStartSub.Text = Strings.T("默认关闭，避免每次开机直接锁死输入", "Off by default to prevent accidental startup lock");
        LblDoubleClickTray.Text = Strings.T("双击托盘图标锁定 / 解锁", "Double-click tray icon to toggle");
        LblHideTray.Text = Strings.T("锁定时隐藏托盘图标", "Hide tray icon while locked");
        LblHideTraySub.Text = Strings.T("隐藏后仅可通过快捷键恢复解锁", "Use your hotkey to unlock when hidden");

        LblTheme.Text = Strings.T("外观主题", "Theme");
        LblLang.Text = Strings.T("界面语言", "Language");

        if (CmbTheme.Items.Count == 3)
        {
            ((ComboBoxItem)CmbTheme.Items[0]).Content = Strings.T("跟随系统", "System");
            ((ComboBoxItem)CmbTheme.Items[1]).Content = Strings.T("浅色模式", "Light");
            ((ComboBoxItem)CmbTheme.Items[2]).Content = Strings.T("深色模式", "Dark");
        }

        FooterHint.Text = Strings.T("关闭窗口后，键盾仍在托盘运行", "Close hides to tray · Affects all keyboards/mice");
        LblExit.Text = Strings.T("退出程序", "Exit");

        UpdateSliderLabels();
        RefreshStateUI();
        _trayService.RefreshTextAndState();
    }

    private void UpdateSliderLabels()
    {
        int cd = (int)Math.Round(SliderCountdown.Value);
        LblCountdownVal.Text = cd == 0
            ? Strings.T("立即锁定", "Instant")
            : Strings.T($"{cd} 秒", $"{cd}s");

        int idle = (int)Math.Round(SliderIdle.Value);
        LblIdleVal.Text = idle == 0
            ? Strings.T("已关闭", "Off")
            : Strings.T($"{idle} 分钟", $"{idle} min");
    }

    private void BtnMainAction_Click(object sender, RoutedEventArgs e)
    {
        _lockService.Toggle();
    }

    private void BtnBlackoutAction_Click(object sender, RoutedEventArgs e)
    {
        _lockService.ToggleScreenBlackout();
    }

    private void ModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUI) return;
        _settings.LockKeyboard = ModeKeyboard.IsChecked == true || ModeBoth.IsChecked == true;
        _settings.LockMouse = ModeMouse.IsChecked == true || ModeBoth.IsChecked == true;
        SaveSettings();
    }

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (PanelGeneral == null || PanelSystem == null) return;
        bool general = TabGeneral.IsChecked == true;
        PanelGeneral.Visibility = general ? Visibility.Visible : Visibility.Collapsed;
        PanelSystem.Visibility = general ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SliderCountdown_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (LblCountdownVal == null) return;
        UpdateSliderLabels();
        if (_isLoadingUI) return;
        _settings.CountdownSeconds = (int)Math.Round(SliderCountdown.Value);
        SaveSettings();
    }

    private void SliderIdle_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (LblIdleVal == null) return;
        UpdateSliderLabels();
        if (_isLoadingUI) return;
        _settings.IdleLockMinutes = (int)Math.Round(SliderIdle.Value);
        SaveSettings();
    }

    private void SettingToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoadingUI) return;
        _settings.AllowMouseMovement = ChkAllowMouseMove.IsChecked == true;
        _settings.HideMouseCursor = ChkHideCursor.IsChecked == true;
        _settings.ShowBlackoutHint = ChkBlackoutHint.IsChecked == true;
        _settings.ShowToastPopup = ChkToast.IsChecked == true;
        _settings.PlaySound = ChkSound.IsChecked == true;
        _settings.UnlockWithCtrlAltDel = ChkCadUnlock.IsChecked == true;
        _settings.LockUserOnUnlock = ChkLockUser.IsChecked == true;
        _settings.StartWithWindows = ChkAutoStart.IsChecked == true;
        _settings.LockOnStartup = ChkLockOnStart.IsChecked == true;
        _settings.DoubleClickTrayToToggle = ChkDoubleClickTray.IsChecked == true;
        _settings.HideTrayWhenLocked = ChkHideTray.IsChecked == true;
        SaveSettings();
    }

    private void BtnRecordHotkey_Click(object sender, RoutedEventArgs e)
    {
        _lockService.IsRecordingHotkey = true;
        BtnRecordHotkey.Content = Strings.T("请按键…", "Press keys…");
        BtnRecordHotkey.Focus();
    }

    private void BtnRecordHotkey_LostFocus(object sender, RoutedEventArgs e)
    {
        _lockService.IsRecordingHotkey = false;
        BtnRecordHotkey.Content = _settings.FormatHotkey();
    }

    private void BtnRecordHotkey_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!_lockService.IsRecordingHotkey) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Ignore standalone modifier presses while waiting for the primary key
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        if (key == Key.Escape)
        {
            _lockService.IsRecordingHotkey = false;
            BtnRecordHotkey.Content = _settings.FormatHotkey();
            return;
        }

        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Control;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;

        // Require at least one modifier so normal typing can't accidentally toggle lock
        if (mods == HotkeyModifiers.None)
        {
            mods = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        }

        _settings.HotkeyModifiers = mods;
        _settings.HotkeyKey = key;
        _lockService.IsRecordingHotkey = false;
        BtnRecordHotkey.Content = _settings.FormatHotkey();
        HeroHotkeyBadge.Text = _settings.FormatHotkey();
        SaveSettings();
        Keyboard.ClearFocus();
    }

    private void BtnResetHotkey_Click(object sender, RoutedEventArgs e)
    {
        _lockService.IsRecordingHotkey = false;
        _settings.HotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        _settings.HotkeyKey = Key.F;
        BtnRecordHotkey.Content = _settings.FormatHotkey();
        HeroHotkeyBadge.Text = _settings.FormatHotkey();
        SaveSettings();
    }

    private void BtnRecordScreenHotkey_Click(object sender, RoutedEventArgs e)
    {
        _recordingScreenHotkey = true;
        _lockService.IsRecordingHotkey = true;
        BtnRecordScreenHotkey.Content = Strings.T("请按键…", "Press keys…");
        BtnRecordScreenHotkey.Focus();
    }

    private void BtnRecordScreenHotkey_LostFocus(object sender, RoutedEventArgs e)
    {
        _recordingScreenHotkey = false;
        _lockService.IsRecordingHotkey = false;
        BtnRecordScreenHotkey.Content = _settings.FormatScreenHotkey();
    }

    private void BtnRecordScreenHotkey_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!_recordingScreenHotkey) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        if (key == Key.Escape)
        {
            _recordingScreenHotkey = false;
            _lockService.IsRecordingHotkey = false;
            BtnRecordScreenHotkey.Content = _settings.FormatScreenHotkey();
            return;
        }

        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Control;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (mods == HotkeyModifiers.None)
        {
            mods = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        }

        _settings.ScreenHotkeyModifiers = mods;
        _settings.ScreenHotkeyKey = key;
        _recordingScreenHotkey = false;
        _lockService.IsRecordingHotkey = false;
        BtnRecordScreenHotkey.Content = _settings.FormatScreenHotkey();
        BlackoutHotkeyBadge.Text = _settings.FormatScreenHotkey();
        SaveSettings();
        Keyboard.ClearFocus();
    }

    private void BtnResetScreenHotkey_Click(object sender, RoutedEventArgs e)
    {
        _recordingScreenHotkey = false;
        _lockService.IsRecordingHotkey = false;
        _settings.ScreenHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        _settings.ScreenHotkeyKey = Key.B;
        BtnRecordScreenHotkey.Content = _settings.FormatScreenHotkey();
        BlackoutHotkeyBadge.Text = _settings.FormatScreenHotkey();
        SaveSettings();
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.ThemeMode = ThemeService.IsDark ? "Light" : "Dark";
        ThemeService.ApplyTheme(_settings.ThemeMode, this);
        _trayService.ApplyMenuTheme(ThemeService.IsDark);
        RefreshThemeIcons();
        _isLoadingUI = true;
        SelectComboByTag(CmbTheme, _settings.ThemeMode);
        _isLoadingUI = false;
        SaveSettings();
    }

    private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUI || CmbTheme.SelectedItem is not ComboBoxItem item || item.Tag is not string tag) return;
        _settings.ThemeMode = tag;
        ThemeService.ApplyTheme(tag, this);
        _trayService.ApplyMenuTheme(ThemeService.IsDark);
        RefreshThemeIcons();
        SaveSettings();
    }

    private void CmbLang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingUI || CmbLang.SelectedItem is not ComboBoxItem item || item.Tag is not string tag) return;
        _settings.Language = tag;
        Strings.ApplyLanguage(tag);
        ApplyLocalization();
        SaveSettings();
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        HideToTray();
    }

    private void BtnExit_Click(object sender, RoutedEventArgs e)
    {
        _allowClose = true;
        _exitApp();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        base.OnClosing(e);
    }

    private void HideToTray()
    {
        Hide();
        if (!_settings.ShownMinimizeHint)
        {
            _settings.ShownMinimizeHint = true;
            SaveSettings();
            if (_settings.ShowToastPopup)
            {
                _toastWindow.ShowToast(
                    Strings.T("KeyGuard 已最小化至托盘", "KeyGuard minimized to tray"),
                    Strings.T($"随时按 {_settings.FormatHotkey()} 锁定 / 解锁", $"Press {_settings.FormatHotkey()} anytime"),
                    LockState.Unlocked,
                    2400);
            }
        }
    }

    public void ShowAndFocus()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
        ThemeService.ApplyWindowChromeEffects(this);
    }

    private static void SelectComboByTag(System.Windows.Controls.ComboBox combo, string tag)
    {
        foreach (var obj in combo.Items)
        {
            if (obj is ComboBoxItem item && string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }
}

