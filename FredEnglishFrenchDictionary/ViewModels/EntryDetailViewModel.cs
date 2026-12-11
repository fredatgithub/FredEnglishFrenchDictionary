using FredEnglishFrenchDictionary.Models;
using FredEnglishFrenchDictionary.Pages;
using FredEnglishFrenchDictionary.Services;

namespace FredEnglishFrenchDictionary.ViewModels;

/// <summary>
/// ViewModel de la page de détail d'un mot du dictionnaire.
/// </summary>
public sealed class EntryDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IDictionaryService _dictionaryService;
    private readonly ISpeechService _speechService;
    private Guid _entryId;
    private DictionaryEntry? _entry;

    public EntryDetailViewModel(IDictionaryService dictionaryService, ISpeechService speechService)
    {
        _dictionaryService = dictionaryService;
        _speechService = speechService;

        SpeakEnglishCommand = new AsyncRelayCommand(() =>
            Entry is null ? Task.CompletedTask : _speechService.SpeakEnglishAsync(Entry.EnglishWord));
        SpeakFrenchCommand = new AsyncRelayCommand(() =>
            Entry is null ? Task.CompletedTask : _speechService.SpeakFrenchAsync(Entry.FrenchTranslation));
        ToggleFavoriteCommand = new AsyncRelayCommand(ToggleFavoriteAsync);
        EditCommand = new AsyncRelayCommand(EditEntryAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteEntryAsync);
    }

    public DictionaryEntry? Entry
    {
        get => _entry;
        private set
        {
            if (SetProperty(ref _entry, value))
            {
                OnPropertyChanged(nameof(FavoriteButtonText));
            }
        }
    }

    public string FavoriteButtonText => Entry?.IsFavorite == true ? "★ Retirer des favoris" : "☆ Ajouter aux favoris";

    public AsyncRelayCommand SpeakEnglishCommand { get; }
    public AsyncRelayCommand SpeakFrenchCommand { get; }
    public AsyncRelayCommand ToggleFavoriteCommand { get; }
    public AsyncRelayCommand EditCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("entryId", out var rawId) && Guid.TryParse(rawId?.ToString(), out var parsedId))
        {
            _entryId = parsedId;
        }
    }

    public async Task LoadAsync()
    {
        if (_entryId == Guid.Empty)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Entry = await _dictionaryService.GetByIdAsync(_entryId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ToggleFavoriteAsync()
    {
        if (Entry is null)
        {
            return;
        }

        Entry = await _dictionaryService.ToggleFavoriteAsync(Entry.Id);
    }

    private Task EditEntryAsync()
        => Entry is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"{nameof(EntryEditorPage)}?entryId={Entry.Id}");

    private async Task DeleteEntryAsync()
    {
        if (Entry is null)
        {
            return;
        }

        var confirmed = await Shell.Current.DisplayAlert(
            "Supprimer le mot",
            $"Voulez-vous supprimer « {Entry.EnglishWord} » ?",
            "Supprimer",
            "Annuler");

        if (!confirmed)
        {
            return;
        }

        await _dictionaryService.DeleteAsync(Entry.Id);
        await Shell.Current.GoToAsync("..");
    }
}
