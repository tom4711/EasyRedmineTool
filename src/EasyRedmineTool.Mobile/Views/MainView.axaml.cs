namespace EasyRedmineTool.Mobile.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;

public partial class MainView : UserControl
{
    private IInsetsManager? _insets;

    public MainView() => InitializeComponent();

    public void ShowStartupError(string message) => StartupMessage.Text = message;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _insets = TopLevel.GetTopLevel(this)?.InsetsManager;
        if (_insets is null) return;
        // Draw header and tab bar behind the status bar / home indicator, keep their content in the safe area.
        // TopLevel.AutoSafeAreaPadding is off (see MainView.axaml), so ApplySafeArea is the only inset.
        _insets.DisplayEdgeToEdgePreference = true;
        _insets.SafeAreaChanged += OnSafeAreaChanged;
        ApplySafeArea(_insets.SafeAreaPadding);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_insets is not null) _insets.SafeAreaChanged -= OnSafeAreaChanged;
        _insets = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e) => ApplySafeArea(e.SafeAreaPadding);

    private void ApplySafeArea(Thickness safeArea)
    {
        Header.Padding = new Thickness(16 + safeArea.Left, 10 + safeArea.Top, 16 + safeArea.Right, 10);
        TabBar.Padding = new Thickness(4 + safeArea.Left, 4, 4 + safeArea.Right, 6 + safeArea.Bottom);
        Pages.Margin = new Thickness(safeArea.Left, 0, safeArea.Right, 0);
    }
}
