using FredEnglishFrenchDictionary.Models;
using FredEnglishFrenchDictionary.Services;

namespace FredEnglishFrenchDictionary.ViewModels;

/// <summary>
/// ViewModel pour la création et l'édition d'une entrée du dictionnaire.
/// </summary>
public sealed class EntryEditorViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IDictionaryService _dictionaryService;
    private readonly ISpeechService _speechService;
    private Guid? _editingEntryId;
    private string _englishWord = string.Empty;
    private string _frenchTranslation = string.Empty;
    private string _selectedPartOfSpeech = DictionaryConstants.DefaultPartOfSpeech;
    private string _phonetic = string.Empty;
    private string _exampleEnglish = string.Empty;
    private string _exampleFrench = string.Empty;
    private string _notes = string.Empty;
    private bool _isFavorite;
    private string _validationError = string.Empty;

    public EntryEditorViewModel(IDictionaryService dictionaryService, ISpeechService speechService)
    {
        _dictionaryService = dictionaryService;
        _speechService = speechService;

        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new AsyncRelayCommand(() => Shell.Current.GoToAsync(".."));
        DeleteCommand = new AsyncRelayCommand(DeleteAsync);
        SpeakEnglishCommand = new AsyncRelayCommand(() => _speechService.SpeakEnglishAsync(EnglishWord));
        SpeakFrenchCommand = new AsyncRelayCommand(() => _speechService.SpeakFrenchAsync(FrenchTranslation));
    }

    public IReadOnlyList<string> PartsOfSpeech => DictionaryConstants.PartsOfSpeech;

    public bool IsEditMode => _editingEntryId.HasValue;

    public string PageTitle => IsEditMode ? "Modifier le mot" : "Nouveau mot";

    public string EnglishWord
    {
        get => _englishWord;
        set
        {
            if (SetProperty(ref _englishWord, value))
            {
                ClearValidationError();
            }
        }
    }

    public string FrenchTranslation
    {
        get => _frenchTranslation;
        set
        {
            if (SetProperty(ref _frenchTranslation, value))
            {
                ClearValidationError();
            }
        }
    }

    public string SelectedPartOfSpeech
    {
        get => _selectedPartOfSpeech;
        set => SetProperty(ref _selectedPartOfSpeech, value ?? DictionaryConstants.DefaultPartOfSpeech);
    }

    public string Phonetic
    {
        get => _phonetic;
        set => SetProperty(ref _phonetic, value);
    }

    public string ExampleEnglish
    {
        get => _exampleEnglish;
        set => SetProperty(ref _exampleEnglish, value);
    }

    public string ExampleFrench
    {
        get => _exampleFrench;
        set => SetProperty(ref _exampleFrench, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set => SetProperty(ref _isFavorite, value);
    }

    public string ValidationError
    {
        get => _validationError;
        private set
        {
            if (SetProperty(ref _validationError, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
            }
        }
    }

    public bool HasValidationError => !string.IsNullOrWhiteSpace(ValidationError);

    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand CancelCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand SpeakEnglishCommand { get; }
    public AsyncRelayCommand SpeakFrenchCommand { get; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("entryId", out var rawId) && Guid.TryParse(rawId?.ToString(), out var parsedId))
        {
            _editingEntryId = parsedId;
        }
        else
        {
            _editingEntryId = null;
        }

        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(PageTitle));
    }

    public async Task LoadAsync()
    {
        if (!_editingEntryId.HasValue)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var entry = await _dictionaryService.GetByIdAsync(_editingEntryId.Value);
            if (entry is null)
            {
                return;
            }

            _englishWord = entry.EnglishWord;
            _frenchTranslation = entry.FrenchTranslation;
            _selectedPartOfSpeech = DictionaryConstants.PartsOfSpeech.Contains(entry.PartOfSpeech)
                ? entry.PartOfSpeech
                : DictionaryConstants.DefaultPartOfSpeech;
            _phonetic = entry.Phonetic ?? string.Empty;
            _exampleEnglish = entry.ExampleEnglish ?? string.Empty;
            _exampleFrench = entry.ExampleFrench ?? string.Empty;
            _notes = entry.Notes ?? string.Empty;
            _isFavorite = entry.IsFavorite;

            OnPropertyChanged(nameof(EnglishWord));
            OnPropertyChanged(nameof(FrenchTranslation));
            OnPropertyChanged(nameof(SelectedPartOfSpeech));
            OnPropertyChanged(nameof(Phonetic));
            OnPropertyChanged(nameof(ExampleEnglish));
            OnPropertyChanged(nameof(ExampleFrench));
            OnPropertyChanged(nameof(Notes));
            OnPropertyChanged(nameof(IsFavorite));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(EnglishWord))
        {
            ValidationError = "Veuillez saisir le mot en anglais.";
            return;
        }

        if (string.IsNullOrWhiteSpace(FrenchTranslation))
        {
            ValidationError = "Veuillez saisir la traduction en français.";
            return;
        }

        IsBusy = true;
        try
        {
            var entry = new DictionaryEntry
            {
                Id = _editingEntryId ?? Guid.NewGuid(),
                EnglishWord = EnglishWord,
                FrenchTranslation = FrenchTranslation,
                PartOfSpeech = SelectedPartOfSpeech,
                Phonetic = Phonetic,
                ExampleEnglish = ExampleEnglish,
                ExampleFrench = ExampleFrench,
                Notes = Notes,
                IsFavorite = IsFavorite
            };

            await _dictionaryService.SaveAsync(entry);
            await Shell.Current.GoToAsync("..");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DeleteAsync()
    {
        if (!_editingEntryId.HasValue)
        {
            return;
        }

        var confirmed = await Shell.Current.DisplayAlert(
            "Supprimer le mot",
            $"Voulez-vous vraiment supprimer « {EnglishWord} » ?",
            "Supprimer",
            "Annuler");

        if (!confirmed)
        {
            return;
        }

        await _dictionaryService.DeleteAsync(_editingEntryId.Value);
        await Shell.Current.GoToAsync("../..");
    }

    private void ClearValidationError()
    {
        if (HasValidationError)
        {
            ValidationError = string.Empty;
        }
    }
}
