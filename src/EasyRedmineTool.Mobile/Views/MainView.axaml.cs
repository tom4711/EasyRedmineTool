namespace EasyRedmineTool.Mobile.Views;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using EasyRedmineTool.Mobile.ViewModels;

using System.ComponentModel;

public partial class MainView : UserControl
{
    private IInsetsManager? _insets;
    private MobileShellViewModel? _shell;

    // One instance per page, created on first use and kept so that scroll position and input survive tab switches.
    private BookView? _bookView;
    private TodayView? _todayView;
    private TicketsView? _ticketsView;
    private SettingsView? _settingsView;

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

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_shell is not null) _shell.PropertyChanged -= OnShellPropertyChanged;
        _shell = DataContext as MobileShellViewModel;
        if (_shell is not null) _shell.PropertyChanged += OnShellPropertyChanged;
        ShowSelectedPage();
        base.OnDataContextChanged(e);
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MobileShellViewModel.SelectedTab) or null) ShowSelectedPage();
    }

    private void ShowSelectedPage()
    {
        if (_shell is null)
        {
            Pages.Content = null;
            return;
        }

        Control page = _shell.SelectedTab switch
        {
            MobileTab.Book => _bookView ??= new BookView(),
            MobileTab.Today => _todayView ??= new TodayView(),
            MobileTab.Tickets => _ticketsView ??= new TicketsView(),
            _ => _settingsView ??= new SettingsView()
        };
        if (ReferenceEquals(Pages.Content, page)) return;

        // A text field on the page being left would otherwise keep focus (and the keyboard) while detached.
        DismissKeyboard();
        Pages.Content = page;
        Console.WriteLine($"[EasyRedmineTool] Tab: {_shell.SelectedTab} -> {page.GetType().Name}");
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
