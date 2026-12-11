using FredEnglishFrenchDictionary.ViewModels;

namespace FredEnglishFrenchDictionary.Pages;

public partial class EntryDetailPage : ContentPage
{
    private readonly EntryDetailViewModel _viewModel;

    public EntryDetailPage(EntryDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
