using FredEnglishFrenchDictionary.Models;
using FredEnglishFrenchDictionary.ViewModels;

namespace FredEnglishFrenchDictionary;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private bool _hasLoadedOnce;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoadedOnce)
        {
            _hasLoadedOnce = true;
            await _viewModel.LoadEntriesAsync();
        }
    }

    private void OnEntryCardTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: DictionaryEntry entry })
        {
            _viewModel.OpenEntryCommand.Execute(entry);
        }
    }

    private void OnSpeakClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: DictionaryEntry entry })
        {
            _viewModel.SpeakEnglishCommand.Execute(entry);
        }
    }

    private void OnFavoriteClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: DictionaryEntry entry })
        {
            _viewModel.ToggleFavoriteCommand.Execute(entry);
        }
    }

    private void OnDeleteSwipeInvoked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: DictionaryEntry entry })
        {
            _viewModel.DeleteEntryCommand.Execute(entry);
        }
    }
}
