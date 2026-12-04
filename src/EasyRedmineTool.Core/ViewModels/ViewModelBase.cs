namespace EasyRedmineTool.Core.ViewModels;

using CommunityToolkit.Mvvm.ComponentModel;
using EasyRedmineTool.Core.Localization;

public abstract partial class ViewModelBase : ObservableObject, ILocalizedRefresh
{
    protected ViewModelBase() => UiText.Track(this);

    public virtual void RefreshLocalized() => OnPropertyChanged(string.Empty);
}
