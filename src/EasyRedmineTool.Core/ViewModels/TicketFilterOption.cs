namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

public sealed class TicketFilterOption<T> : ObservableObject
{
    private readonly Func<string> _label;

    public TicketFilterOption(string label, T value)
        : this(() => label, value)
    {
    }

    /// <summary>Creates an option whose label is resolved on demand, so it follows the UI language.</summary>
    public TicketFilterOption(Func<string> label, T value)
    {
        _label = label;
        Value = value;
    }

    public string Label => _label();

    public T Value { get; }

    public void RefreshLabel() => OnPropertyChanged(nameof(Label));
}
