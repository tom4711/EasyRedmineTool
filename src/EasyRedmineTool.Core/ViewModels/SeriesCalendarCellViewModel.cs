namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Localization;

using System.ComponentModel;

/// <summary>One day in the calendar-style preview of a series booking.</summary>
public sealed partial class SeriesCalendarCellViewModel : ObservableObject, ILocalizedRefresh
{
    public SeriesCalendarCellViewModel(DateTime date, SeriesBookingPreviewRowViewModel? row)
    {
        Date = date;
        Row = row;
        if (row is not null)
        {
            row.PropertyChanged += OnRowPropertyChanged;
        }

        UiText.Track(this);
    }

    public DateTime Date { get; }

    public SeriesBookingPreviewRowViewModel? Row { get; }

    public string DayLabel => UiFormats.ShortDate(Date);

    public bool IsEmpty => Row is null;

    /// <summary>Already booked on this ticket and not selected again.</summary>
    public bool IsConflict => Row is { HasConflict: true, IsSelected: false };

    public bool IsPlanned => Row is { IsSelected: true };

    public bool IsSkipped => Row is { IsSelected: false, HasConflict: false };

    public bool CanToggle => Row is not null;

    public string StateText => Row switch
    {
        null => string.Empty,
        { HasConflict: true, IsSelected: true } => UiText.Instance.Get(TextKeys.SeriesCellDouble, UiFormats.Hours(Row.Hours)),
        { HasConflict: true } => UiText.Instance[TextKeys.SeriesCellBooked],
        { IsSelected: true } => "+ " + UiFormats.Hours(Row.Hours),
        _ => UiText.Instance[TextKeys.SeriesCellSkipped]
    };

    public string ToolTip
    {
        get
        {
            var key = Row switch
            {
                null => TextKeys.SeriesCellTipNotInSeries,
                { HasConflict: true, IsSelected: true } => TextKeys.SeriesCellTipDouble,
                { HasConflict: true } => TextKeys.SeriesCellTipBooked,
                { IsSelected: true } => TextKeys.SeriesCellTipPlanned,
                _ => TextKeys.SeriesCellTipSkipped
            };

            return UiText.Instance.Get(key, UiFormats.Date(Date));
        }
    }

    public void RefreshLocalized() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Toggle()
    {
        if (Row is { } row)
        {
            row.IsSelected = !row.IsSelected;
        }
    }

    internal void Detach()
    {
        if (Row is not null)
        {
            Row.PropertyChanged -= OnRowPropertyChanged;
        }
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsConflict));
        OnPropertyChanged(nameof(IsPlanned));
        OnPropertyChanged(nameof(IsSkipped));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(ToolTip));
    }
}
