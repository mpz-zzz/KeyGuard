using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;
using KeyGuard.Models;
using Microsoft.Win32;

namespace KeyGuard.Services;

public enum LockState
{
    Unlocked,
    Countdown,
    Locked
}

public sealed class InputLockService : IDisposable
{
    private readonly Func<AppSettings> _getSettings;
    private readonly Dispatcher _dispatcher;

    private readonly NativeMethods.LowLevelHookProc _keyboardProc;
    private readonly NativeMethods.LowLevelHookProc _mouseProc;

    private IntPtr _keyboardHook = IntPtr.Zero;
    private IntPtr _mouseHook = IntPtr.Zero;
    private bool _cursorHidden = false;

    private readonly DispatcherTimer _countdownTimer;
    private readonly DispatcherTimer _idleTimer;

    private bool _suppressNextHotkeyUp = false;
    private int _suppressHotkeyVk = 0;
    private int _countdownRemaining = 0;
    private int _lastIdleTriggeredSecond = -1;
    private bool _disposed = false;

    public LockState State { get; private set; } = LockState.Unlocked;
    public int CountdownRemaining => _countdownRemaining;

    public bool ActiveLockKeyboard { get; private set; }
    public bool ActiveLockMouse { get; private set; }

    // Independent screen blackout state (separate from keyboard/mouse lock)
    public bool IsScreenBlackedOut { get; private set; } = false;

    public event Action? StateChanged;
    public event Action? ScreenBlackoutChanged;
    public event Action<string, string, LockState>? NotificationRequested;

    public InputLockService(Func<AppSettings> getSettings, Dispatcher dispatcher)
    {
        _getSettings = getSettings;
        _dispatcher = dispatcher;

        // Keep strong references to delegates so GC never collects them
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += CountdownTimer_Tick;

        _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _idleTimer.Tick += IdleTimer_Tick;
        _idleTimer.Start();

        SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;

        // Install lightweight keyboard hook always so the global hotkey works reliably
        InstallKeyboardHook();
    }

    public void StartLock(bool? overrideKeyboard = null, bool? overrideMouse = null, bool skipCountdown = false)
    {
        var s = _getSettings();
        bool lk = overrideKeyboard ?? s.LockKeyboard;
        bool lm = overrideMouse ?? s.LockMouse;
        if (!lk && !lm)
        {
            lk = true;
        }

        if (State == LockState.Locked)
        {
            // Already locked — update active targets cleanly
            ActiveLockKeyboard = lk;
            ActiveLockMouse = lm;
            UpdateMouseHookAndCursor();
            StateChanged?.Invoke();
            return;
        }

        ActiveLockKeyboard = lk;
        ActiveLockMouse = lm;

        if (!skipCountdown && s.CountdownSeconds > 0)
        {
            _countdownRemaining = s.CountdownSeconds;
            State = LockState.Countdown;
            StateChanged?.Invoke();
            if (s.PlaySound) SoundService.PlayTick();
            RaiseCountdownToast();
            _countdownTimer.Start();
        }
        else
        {
            ApplyLockNow();
        }
    }

    public void CancelCountdown()
    {
        if (State != LockState.Countdown) return;
        _countdownTimer.Stop();
        _countdownRemaining = 0;
        State = LockState.Unlocked;
        StateChanged?.Invoke();
        NotificationRequested?.Invoke(
            Strings.T("已取消锁定", "Lock cancelled"),
            Strings.T("输入设备保持正常", "Input remains active"),
            LockState.Unlocked);
    }

    public void Unlock(bool fromCtrlAltDel = false)
    {
        if (State == LockState.Countdown)
        {
            CancelCountdown();
            return;
        }

        if (State != LockState.Locked) return;

        var s = _getSettings();
        State = LockState.Unlocked;
        RemoveMouseHook();
        RestoreCursorIfHidden();
        _lastIdleTriggeredSecond = (int)(Environment.TickCount64 / 1000);

        if (s.PlaySound && !fromCtrlAltDel)
        {
            SoundService.PlayUnlock();
        }

        StateChanged?.Invoke();
        NotificationRequested?.Invoke(
            Strings.T("已解锁", "Unlocked"),
            Strings.T("键盘与鼠标已恢复正常", "Keyboard and mouse are active"),
            LockState.Unlocked);

        if (s.LockUserOnUnlock && !fromCtrlAltDel)
        {
            _dispatcher.BeginInvoke(() =>
            {
                try { NativeMethods.LockWorkStation(); } catch { }
            });
        }
    }

    public void ToggleScreenBlackout()
    {
        SetScreenBlackout(!IsScreenBlackedOut);
    }

    public void SetScreenBlackout(bool enabled, bool fromCtrlAltDel = false)
    {
        if (IsScreenBlackedOut == enabled) return;
        IsScreenBlackedOut = enabled;

        var s = _getSettings();
        if (s.PlaySound && !fromCtrlAltDel)
        {
            if (enabled) SoundService.PlayLock();
            else SoundService.PlayUnlock();
        }

        ScreenBlackoutChanged?.Invoke();
        if (!enabled)
        {
            NotificationRequested?.Invoke(
                Strings.T("屏幕已恢复", "Screen restored"),
                Strings.T("显示已恢复正常", "Display is back to normal"),
                LockState.Unlocked);
        }
    }

    public void Toggle()
    {
        switch (State)
        {
            case LockState.Unlocked:
                StartLock();
                break;
            case LockState.Countdown:
                CancelCountdown();
                break;
            case LockState.Locked:
                Unlock();
                break;
        }
    }

    private void ApplyLockNow()
    {
        _countdownTimer.Stop();
        _countdownRemaining = 0;
        State = LockState.Locked;

        InstallKeyboardHook();
        UpdateMouseHookAndCursor();

        var s = _getSettings();
        if (s.PlaySound) SoundService.PlayLock();

        StateChanged?.Invoke();

        string targetLabel = (ActiveLockKeyboard, ActiveLockMouse) switch
        {
            (true, true) => Strings.T("键盘和鼠标已锁定", "Keyboard & mouse locked"),
            (true, false) => Strings.T("键盘已锁定", "Keyboard locked"),
            (false, true) => Strings.T("鼠标已锁定", "Mouse locked"),
            _ => Strings.T("已锁定", "Locked")
        };
        string sub = Strings.T($"按 {s.FormatHotkey()} 解锁", $"Press {s.FormatHotkey()} to unlock");
        NotificationRequested?.Invoke(targetLabel, sub, LockState.Locked);
    }

    private void UpdateMouseHookAndCursor()
    {
        if (State == LockState.Locked && ActiveLockMouse)
        {
            InstallMouseHook();
            if (_getSettings().HideMouseCursor)
            {
                HideCursor();
            }
            else
            {
                RestoreCursorIfHidden();
            }
        }
        else
        {
            RemoveMouseHook();
            RestoreCursorIfHidden();
        }
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        if (State != LockState.Countdown)
        {
            _countdownTimer.Stop();
            return;
        }

        _countdownRemaining--;
        if (_countdownRemaining <= 0)
        {
            ApplyLockNow();
        }
        else
        {
            if (_getSettings().PlaySound) SoundService.PlayTick();
            StateChanged?.Invoke();
            RaiseCountdownToast();
        }
    }

    private void RaiseCountdownToast()
    {
        var s = _getSettings();
        string title = Strings.T($"将在 {_countdownRemaining} 秒后锁定", $"Locking in {_countdownRemaining}s");
        string sub = Strings.T($"按 {s.FormatHotkey()} 可取消", $"Press {s.FormatHotkey()} to cancel");
        NotificationRequested?.Invoke(title, sub, LockState.Countdown);
    }

    private void IdleTimer_Tick(object? sender, EventArgs e)
    {
        if (State != LockState.Unlocked) return;

        var s = _getSettings();
        if (s.IdleLockMinutes <= 0) return;

        var info = new NativeMethods.LASTINPUTINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.LASTINPUTINFO>()
        };
        if (!NativeMethods.GetLastInputInfo(ref info)) return;

        uint tick = (uint)Environment.TickCount;
        uint idleMs = tick - info.dwTime;
        uint thresholdMs = (uint)s.IdleLockMinutes * 60_000u;

        int nowSec = (int)(Environment.TickCount64 / 1000);
        if (idleMs >= thresholdMs && nowSec != _lastIdleTriggeredSecond)
        {
            _lastIdleTriggeredSecond = nowSec;
            StartLock(skipCountdown: false);
        }
    }

    private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff)
        {
            if (_getSettings().UnlockWithCtrlAltDel && (State == LockState.Locked || IsScreenBlackedOut))
            {
                _dispatcher.BeginInvoke(() =>
                {
                    if (State == LockState.Locked) Unlock(fromCtrlAltDel: true);
                    if (IsScreenBlackedOut) SetScreenBlackout(false, fromCtrlAltDel: true);
                });
            }
        }
    }

    private void InstallKeyboardHook()
    {
        if (_keyboardHook != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr modHandle = NativeMethods.GetModuleHandle(curModule?.ModuleName);
        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, modHandle, 0);
    }

    private void RemoveKeyboardHook()
    {
        if (_keyboardHook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_keyboardHook);
        _keyboardHook = IntPtr.Zero;
    }

    private void InstallMouseHook()
    {
        if (_mouseHook != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr modHandle = NativeMethods.GetModuleHandle(curModule?.ModuleName);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, modHandle, 0);
    }

    private void RemoveMouseHook()
    {
        if (_mouseHook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_mouseHook);
        _mouseHook = IntPtr.Zero;
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var hookStruct = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            int vk = (int)hookStruct.vkCode;

            bool isKeyDown = msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;
            bool isKeyUp = msg is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP;

            var s = _getSettings();

            bool ctrlDown = IsKeyDown(NativeMethods.VK_CONTROL) || IsKeyDown(NativeMethods.VK_LCONTROL) || IsKeyDown(NativeMethods.VK_RCONTROL);
            bool altDown = IsKeyDown(NativeMethods.VK_MENU) || IsKeyDown(NativeMethods.VK_LMENU) || IsKeyDown(NativeMethods.VK_RMENU);
            bool shiftDown = IsKeyDown(NativeMethods.VK_SHIFT) || IsKeyDown(NativeMethods.VK_LSHIFT) || IsKeyDown(NativeMethods.VK_RSHIFT);

            bool MatchHotkey(HotkeyModifiers mods, Key key)
            {
                int targetVk = KeyInterop.VirtualKeyFromKey(key);
                return vk == targetVk
                    && ctrlDown == mods.HasFlag(HotkeyModifiers.Control)
                    && altDown == mods.HasFlag(HotkeyModifiers.Alt)
                    && shiftDown == mods.HasFlag(HotkeyModifiers.Shift);
            }

            if (isKeyDown && !IsRecordingHotkey)
            {
                if (MatchHotkey(s.HotkeyModifiers, s.HotkeyKey))
                {
                    _suppressNextHotkeyUp = true;
                    _suppressHotkeyVk = vk;
                    _dispatcher.BeginInvoke(Toggle);
                    return (IntPtr)1;
                }

                if (MatchHotkey(s.ScreenHotkeyModifiers, s.ScreenHotkeyKey))
                {
                    _suppressNextHotkeyUp = true;
                    _suppressHotkeyVk = vk;
                    _dispatcher.BeginInvoke(ToggleScreenBlackout);
                    return (IntPtr)1;
                }
            }

            if (isKeyUp && _suppressNextHotkeyUp && vk == _suppressHotkeyVk)
            {
                _suppressNextHotkeyUp = false;
                _suppressHotkeyVk = 0;
                return (IntPtr)1;
            }

            // Detect Ctrl+Alt+Del (also handled by SessionSwitch as a backup)
            if (isKeyDown && s.UnlockWithCtrlAltDel && (State == LockState.Locked || IsScreenBlackedOut) &&
                vk == NativeMethods.VK_DELETE && ctrlDown && altDown)
            {
                _dispatcher.BeginInvoke(() =>
                {
                    if (State == LockState.Locked) Unlock(fromCtrlAltDel: true);
                    if (IsScreenBlackedOut) SetScreenBlackout(false, fromCtrlAltDel: true);
                });
                return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
            }

            if (State == LockState.Locked && ActiveLockKeyboard)
            {
                return (IntPtr)1;
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && State == LockState.Locked && ActiveLockMouse)
        {
            int msg = wParam.ToInt32();
            if (msg == NativeMethods.WM_MOUSEMOVE)
            {
                if (!_getSettings().AllowMouseMovement)
                {
                    return (IntPtr)1;
                }
                return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
            }

            if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_LBUTTONUP or NativeMethods.WM_LBUTTONDBLCLK
                or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_RBUTTONUP or NativeMethods.WM_RBUTTONDBLCLK
                or NativeMethods.WM_MBUTTONDOWN or NativeMethods.WM_MBUTTONUP or NativeMethods.WM_MBUTTONDBLCLK
                or NativeMethods.WM_XBUTTONDOWN or NativeMethods.WM_XBUTTONUP or NativeMethods.WM_XBUTTONDBLCLK
                or NativeMethods.WM_MOUSEWHEEL or NativeMethods.WM_MOUSEHWHEEL)
            {
                return (IntPtr)1;
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public bool IsRecordingHotkey { get; set; }

    private static bool IsKeyDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    private void HideCursor()
    {
        if (_cursorHidden) return;
        try
        {
            // 32x32 completely transparent cursor bitmap
            byte[] andMask = new byte[32 * 4];
            byte[] xorMask = new byte[32 * 4];
            for (int i = 0; i < andMask.Length; i++) andMask[i] = 0xFF;

            IntPtr blank = NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andMask, xorMask);
            if (blank == IntPtr.Zero) return;

            foreach (uint id in NativeMethods.SystemCursorIds)
            {
                IntPtr copy = NativeMethods.CopyIcon(blank);
                if (copy != IntPtr.Zero)
                {
                    NativeMethods.SetSystemCursor(copy, id);
                }
            }
            NativeMethods.DestroyCursor(blank);
            _cursorHidden = true;
        }
        catch { }
    }

    public void RestoreCursorIfHidden()
    {
        if (!_cursorHidden) return;
        try
        {
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
        }
        catch { }
        _cursorHidden = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _countdownTimer.Stop();
        _idleTimer.Stop();
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;

        RemoveMouseHook();
        RemoveKeyboardHook();
        RestoreCursorIfHidden();
    }
}
