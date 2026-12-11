using FredEnglishFrenchDictionary.ViewModels;

namespace FredEnglishFrenchDictionary.Pages;

public partial class EntryEditorPage : ContentPage
{
    private readonly EntryEditorViewModel _viewModel;

    public EntryEditorPage(EntryEditorViewModel viewModel)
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
