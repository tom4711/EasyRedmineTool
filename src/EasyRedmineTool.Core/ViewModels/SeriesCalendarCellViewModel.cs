namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using EasyRedmineTool.Core.Configuration;

using System.ComponentModel;
using System.Globalization;

/// <summary>One day in the calendar-style preview of a series booking.</summary>
public sealed partial class SeriesCalendarCellViewModel : ObservableObject
{
    public SeriesCalendarCellViewModel(DateTime date, SeriesBookingPreviewRowViewModel? row)
    {
        Date = date;
        Row = row;
        if (row is not null)
        {
            row.PropertyChanged += OnRowPropertyChanged;
        }
    }

    public DateTime Date { get; }

    public SeriesBookingPreviewRowViewModel? Row { get; }

    public string DayLabel => Date.ToString("dd.MM.", CultureInfo.GetCultureInfo("de-DE"));

    public bool IsEmpty => Row is null;

    public bool IsConflict => Row?.HasConflict == true;

    public bool IsPlanned => Row is { IsSelected: true, HasConflict: false };

    public bool IsSkipped => Row is { IsSelected: false, HasConflict: false };

    public bool CanToggle => Row is { HasConflict: false };

    public string StateText => Row switch
    {
        null => string.Empty,
        { HasConflict: true } => "schon gebucht",
        { IsSelected: true } => "+ " + WorkTargets.FormatHours(Row.Hours),
        _ => "ausgelassen"
    };

    public string ToolTip => Row switch
    {
        null => $"{Date:dd.MM.yyyy}: nicht Teil der Serie",
        { HasConflict: true } => $"{Date:dd.MM.yyyy}: an diesem Tag ist schon auf das Ticket gebucht",
        { IsSelected: true } => $"{Date:dd.MM.yyyy}: wird gebucht. Klicken zum Auslassen.",
        _ => $"{Date:dd.MM.yyyy}: ausgelassen. Klicken zum Buchen."
    };

    [RelayCommand]
    private void Toggle()
    {
        if (Row is { HasConflict: false } row)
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
