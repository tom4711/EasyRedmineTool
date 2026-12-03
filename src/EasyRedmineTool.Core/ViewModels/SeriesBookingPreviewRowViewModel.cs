namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;

using EasyRedmineTool.Core.Localization;

public partial class SeriesBookingPreviewRowViewModel : ViewModelBase
{
    private readonly Action? _onSelectionChanged;

    public SeriesBookingPreviewRowViewModel(DateTime date, double hours, bool hasConflict, Action? onSelectionChanged = null)
    {
        Date = date;
        Hours = hours;
        HasConflict = hasConflict;
        IsSelected = !hasConflict;
        _onSelectionChanged = onSelectionChanged;
    }

    public DateTime Date { get; }

    public double Hours { get; }

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    private bool hasConflict;

    public void MarkBooked()
    {
        HasConflict = true;
        IsSelected = false;
    }

    public string DateLabel => UiFormats.Date(Date);

    public string DayOfWeekLabel => Date.ToString("dddd", UiLanguages.Current.Culture);

    public string StatusLabel => UiText.Instance[HasConflict ? TextKeys.SeriesRowBooked : TextKeys.SeriesRowNew];

    partial void OnIsSelectedChanged(bool value) => _onSelectionChanged?.Invoke();
}
