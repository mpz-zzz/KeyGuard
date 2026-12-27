using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using KeyGuard.Services;

namespace KeyGuard.Views;

public partial class ToastWindow : Window
{
    private readonly DispatcherTimer _hideTimer;

    public ToastWindow()
    {
        InitializeComponent();
        _hideTimer = new DispatcherTimer();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            FadeOutAndHide();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        // Click-through, never steals focus, hidden from Alt+Tab
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
    }

    public void ShowToast(string title, string subtitle, LockState state, int autoHideMs = 2600)
    {
        TitleText.Text = title;
        SubText.Text = subtitle;

        switch (state)
        {
            case LockState.Locked:
                IconBadge.SetResourceReference(BackgroundProperty, "DangerSoft");
                IconGlyph.SetResourceReference(ForegroundProperty, "DangerPrimary");
                IconGlyph.Text = "\uE72E"; // Lock
                break;
            case LockState.Countdown:
                IconBadge.SetResourceReference(BackgroundProperty, "WarningSoft");
                IconGlyph.SetResourceReference(ForegroundProperty, "WarningPrimary");
                IconGlyph.Text = "\uE916"; // Timer
                break;
            default:
                IconBadge.SetResourceReference(BackgroundProperty, "AccentSoft");
                IconGlyph.SetResourceReference(ForegroundProperty, "SuccessPrimary");
                IconGlyph.Text = "\uE785"; // Unlock
                break;
        }

        UpdateLayout();
        PositionBottomCenter();

        if (!IsVisible)
        {
            Show();
        }

        _hideTimer.Stop();
        Card.BeginAnimation(OpacityProperty, null);
        var fadeIn = new DoubleAnimation(Card.Opacity, 1.0, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Card.BeginAnimation(OpacityProperty, fadeIn);

        if (autoHideMs > 0)
        {
            _hideTimer.Interval = TimeSpan.FromMilliseconds(autoHideMs);
            _hideTimer.Start();
        }
    }

    private void FadeOutAndHide()
    {
        var fadeOut = new DoubleAnimation(Card.Opacity, 0.0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (Card.Opacity <= 0.05)
            {
                Hide();
            }
        };
        Card.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void PositionBottomCenter()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - ActualWidth) / 2.0;
        Top = workArea.Bottom - ActualHeight - 28;
    }
}
