namespace EasyRedmineTool.Mobile.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

public partial class MainView : UserControl
{
    private IInsetsManager? _insets;

    public MainView()
    {
        InitializeComponent();
        // iOS has no hardware "done" key: a tap outside a text field closes the on-screen keyboard,
        // which otherwise covers the tab bar and traps the user on the current page.
        AddHandler(PointerPressedEvent, OnPointerPressedAnywhere, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnPointerPressedAnywhere(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual source && source.FindAncestorOfType<TextBox>(includeSelf: true) is not null) return;
        DismissKeyboard();
    }

    /// <summary>Moving focus to the (non-text) root view ends text input, which hides the on-screen keyboard.</summary>
    private void DismissKeyboard()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) Focus();
    }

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
