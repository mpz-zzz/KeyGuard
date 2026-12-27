using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using KeyGuard.Services;

namespace KeyGuard.Views;

public partial class BlackoutWindow : Window
{
    private readonly Screen _screen;
    private readonly bool _showHint;

    public BlackoutWindow(Screen screen, string hintMessage, bool showHint)
    {
        InitializeComponent();
        _screen = screen;
        _showHint = showHint;
        HintText.Text = hintMessage;
        HintPanel.Visibility = showHint ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);

        // Position using physical pixels so multi-monitor & mixed-DPI scaling always cover 100% edge-to-edge
        var b = _screen.Bounds;
        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            b.Left,
            b.Top,
            b.Width,
            b.Height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    public void StartGentleFade()
    {
        if (!_showHint) return;
        var anim = new DoubleAnimation(0.50, 0.16, TimeSpan.FromSeconds(1.2))
        {
            BeginTime = TimeSpan.FromSeconds(3.5),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        HintPanel.BeginAnimation(OpacityProperty, anim);
    }
}
