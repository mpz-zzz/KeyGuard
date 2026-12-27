using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using KeyGuard.Models;

namespace KeyGuard.Services;

public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _unlockedIcon;
    private readonly Icon _lockedIcon;
    private readonly IntPtr _unlockedHandle;
    private readonly IntPtr _lockedHandle;
    private bool? _lastIsLocked;
    private readonly Func<AppSettings> _getSettings;
    private readonly InputLockService _lockService;
    private readonly Action _showMainWindow;
    private readonly Action _exitApp;

    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _itemToggle;
    private readonly ToolStripMenuItem _itemLockKb;
    private readonly ToolStripMenuItem _itemLockMouse;
    private readonly ToolStripMenuItem _itemLockBoth;
    private readonly ToolStripMenuItem _itemBlackout;
    private readonly ToolStripMenuItem _itemShow;
    private readonly ToolStripMenuItem _itemExit;

    public TrayService(
        Func<AppSettings> getSettings,
        InputLockService lockService,
        Action showMainWindow,
        Action exitApp)
    {
        _getSettings = getSettings;
        _lockService = lockService;
        _showMainWindow = showMainWindow;
        _exitApp = exitApp;

        (_unlockedIcon, _unlockedHandle) = LoadEmbeddedPngIcon("KeyGuard.Assets.tray_unlocked.png");
        (_lockedIcon, _lockedHandle) = LoadEmbeddedPngIcon("KeyGuard.Assets.tray_locked.png");

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false
        };

        _itemToggle = new ToolStripMenuItem();
        _itemToggle.Font = new Font(_menu.Font, FontStyle.Bold);
        _itemToggle.Click += (_, _) => _lockService.Toggle();

        _itemLockKb = new ToolStripMenuItem();
        _itemLockKb.Click += (_, _) => _lockService.StartLock(overrideKeyboard: true, overrideMouse: false);

        _itemLockMouse = new ToolStripMenuItem();
        _itemLockMouse.Click += (_, _) => _lockService.StartLock(overrideKeyboard: false, overrideMouse: true);

        _itemLockBoth = new ToolStripMenuItem();
        _itemLockBoth.Click += (_, _) => _lockService.StartLock(overrideKeyboard: true, overrideMouse: true);

        _itemBlackout = new ToolStripMenuItem();
        _itemBlackout.Click += (_, _) => _lockService.ToggleScreenBlackout();

        _itemShow = new ToolStripMenuItem();
        _itemShow.Click += (_, _) => _showMainWindow();

        _itemExit = new ToolStripMenuItem();
        _itemExit.Click += (_, _) => _exitApp();

        _menu.Items.Add(_itemToggle);
        _menu.Items.Add(_itemBlackout);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_itemLockKb);
        _menu.Items.Add(_itemLockMouse);
        _menu.Items.Add(_itemLockBoth);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_itemShow);
        _menu.Items.Add(_itemExit);

        _notifyIcon = new NotifyIcon
        {
            Icon = _unlockedIcon,
            ContextMenuStrip = _menu,
            Visible = true,
            Text = "KeyGuard"
        };

        _notifyIcon.DoubleClick += (_, _) =>
        {
            if (_getSettings().DoubleClickTrayToToggle)
            {
                _lockService.Toggle();
            }
            else
            {
                _showMainWindow();
            }
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                RefreshTextAndState();
            }
        };

        RefreshTextAndState();
    }

    public void RefreshTextAndState()
    {
        var s = _getSettings();
        var state = _lockService.State;

        bool anyActive = state == LockState.Locked || _lockService.IsScreenBlackedOut;
        if (_lastIsLocked != anyActive)
        {
            _lastIsLocked = anyActive;
            _notifyIcon.Icon = anyActive ? _lockedIcon : _unlockedIcon;
        }
        _notifyIcon.Visible = !(state == LockState.Locked && s.HideTrayWhenLocked);

        string tip = (state, _lockService.IsScreenBlackedOut) switch
        {
            (LockState.Locked, true) => Strings.T("KeyGuard - 输入与屏幕已锁定", "KeyGuard - Input & Screen Locked"),
            (LockState.Locked, false) => Strings.T($"KeyGuard - 输入已锁定 ({s.FormatHotkey()})", $"KeyGuard - Input Locked ({s.FormatHotkey()})"),
            (_, true) => Strings.T($"KeyGuard - 黑屏中 ({s.FormatScreenHotkey()})", $"KeyGuard - Screen Blackout ({s.FormatScreenHotkey()})"),
            (LockState.Countdown, false) => Strings.T($"KeyGuard - {_lockService.CountdownRemaining}s 后锁定", $"KeyGuard - Locking in {_lockService.CountdownRemaining}s"),
            _ => Strings.T($"KeyGuard - 已就绪 ({s.FormatHotkey()})", $"KeyGuard - Ready ({s.FormatHotkey()})")
        };
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;

        _itemToggle.Text = state switch
        {
            LockState.Locked => Strings.T($"解锁输入  ({s.FormatHotkey()})", $"Unlock Input  ({s.FormatHotkey()})"),
            LockState.Countdown => Strings.T("取消倒计时", "Cancel Countdown"),
            _ => Strings.T($"锁定输入  ({s.FormatHotkey()})", $"Lock Input  ({s.FormatHotkey()})")
        };

        _itemBlackout.Text = _lockService.IsScreenBlackedOut
            ? Strings.T($"恢复屏幕  ({s.FormatScreenHotkey()})", $"Restore Screen  ({s.FormatScreenHotkey()})")
            : Strings.T($"黑屏锁屏  ({s.FormatScreenHotkey()})", $"Blackout Screen  ({s.FormatScreenHotkey()})");

        _itemLockKb.Text = Strings.T("仅锁定键盘", "Lock Keyboard Only");
        _itemLockMouse.Text = Strings.T("仅锁定鼠标", "Lock Mouse Only");
        _itemLockBoth.Text = Strings.T("锁定键盘 + 鼠标", "Lock Keyboard & Mouse");
        _itemShow.Text = Strings.T("打开主界面", "Open KeyGuard");
        _itemExit.Text = Strings.T("退出程序", "Exit");

        bool canPickMode = state == LockState.Unlocked;
        _itemLockKb.Enabled = canPickMode;
        _itemLockMouse.Enabled = canPickMode;
        _itemLockBoth.Enabled = canPickMode;
    }

    public void ApplyMenuTheme(bool isDark)
    {
        _menu.Renderer = new ToolStripProfessionalRenderer(new ModernMenuColors(isDark));
        _menu.ForeColor = isDark ? Color.FromArgb(243, 245, 249) : Color.FromArgb(17, 24, 39);
        _menu.BackColor = isDark ? Color.FromArgb(26, 31, 42) : Color.White;
    }

    private static (Icon Icon, IntPtr Handle) LoadEmbeddedPngIcon(string resourceName)
    {
        var asm = Assembly.GetExecutingAssembly();
        using Stream? stream = asm.GetManifestResourceStream(resourceName);
        if (stream != null)
        {
            using var src = new Bitmap(stream);
            int targetSize = Math.Max(32, SystemInformation.SmallIconSize.Width);
            using var resized = new Bitmap(targetSize, targetSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.DrawImage(src, 0, 0, targetSize, targetSize);
            }
            IntPtr hIcon = resized.GetHicon();
            return (Icon.FromHandle(hIcon), hIcon);
        }
        return (SystemIcons.Shield, IntPtr.Zero);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _unlockedIcon.Dispose();
        _lockedIcon.Dispose();
        if (_unlockedHandle != IntPtr.Zero) NativeMethods.DestroyIcon(_unlockedHandle);
        if (_lockedHandle != IntPtr.Zero) NativeMethods.DestroyIcon(_lockedHandle);
    }

    private sealed class ModernMenuColors(bool isDark) : ProfessionalColorTable
    {
        public override Color MenuItemSelected => isDark ? Color.FromArgb(40, 49, 68) : Color.FromArgb(238, 242, 255);
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuBorder => isDark ? Color.FromArgb(48, 57, 76) : Color.FromArgb(224, 230, 240);
        public override Color ToolStripDropDownBackground => isDark ? Color.FromArgb(26, 31, 42) : Color.White;
        public override Color SeparatorDark => isDark ? Color.FromArgb(48, 57, 76) : Color.FromArgb(229, 231, 235);
        public override Color SeparatorLight => Color.Transparent;
        public override Color ImageMarginGradientBegin => ToolStripDropDownBackground;
        public override Color ImageMarginGradientMiddle => ToolStripDropDownBackground;
        public override Color ImageMarginGradientEnd => ToolStripDropDownBackground;
    }
}
