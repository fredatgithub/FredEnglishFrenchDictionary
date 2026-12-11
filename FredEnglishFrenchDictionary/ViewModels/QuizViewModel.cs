using FredEnglishFrenchDictionary.Models;
using FredEnglishFrenchDictionary.Services;

namespace FredEnglishFrenchDictionary.ViewModels;

/// <summary>
/// ViewModel du mode révision par cartes mémoire (flashcards).
/// </summary>
public sealed class QuizViewModel : BaseViewModel
{
    private const int MaxCardsPerSession = 20;

    private readonly IDictionaryService _dictionaryService;
    private readonly ISpeechService _speechService;
    private readonly List<DictionaryEntry> _deck = [];
    private int _currentIndex;
    private int _knownCount;
    private bool _isAnswerRevealed;
    private bool _favoritesOnly;
    private bool _englishToFrench = true;
    private bool _isSessionCompleted;

    public QuizViewModel(IDictionaryService dictionaryService, ISpeechService speechService)
    {
        _dictionaryService = dictionaryService;
        _speechService = speechService;

        RevealAnswerCommand = new RelayCommand(RevealAnswer, () => CurrentCard is not null && !IsAnswerRevealed);
        MarkKnownCommand = new RelayCommand(() => AdvanceCard(known: true), () => CurrentCard is not null && IsAnswerRevealed);
        MarkReviewAgainCommand = new RelayCommand(() => AdvanceCard(known: false), () => CurrentCard is not null && IsAnswerRevealed);
        RestartQuizCommand = new AsyncRelayCommand(StartQuizAsync);
        ToggleDirectionCommand = new AsyncRelayCommand(ToggleDirectionAsync);
        ToggleFavoritesOnlyCommand = new AsyncRelayCommand(ToggleFavoritesOnlyAsync);
        SpeakPromptCommand = new AsyncRelayCommand(SpeakPromptAsync);
        SpeakAnswerCommand = new AsyncRelayCommand(SpeakAnswerAsync);
    }

    public DictionaryEntry? CurrentCard => _currentIndex >= 0 && _currentIndex < _deck.Count ? _deck[_currentIndex] : null;

    public bool HasCards => _deck.Count > 0 && !IsSessionCompleted;

    public bool HasNoCards => _deck.Count == 0 && !IsBusy;

    public bool IsSessionCompleted
    {
        get => _isSessionCompleted;
        private set
        {
            if (SetProperty(ref _isSessionCompleted, value))
            {
                OnPropertyChanged(nameof(HasCards));
            }
        }
    }

    public bool IsAnswerRevealed
    {
        get => _isAnswerRevealed;
        private set
        {
            if (SetProperty(ref _isAnswerRevealed, value))
            {
                OnPropertyChanged(nameof(IsAnswerHidden));
                RevealAnswerCommand.RaiseCanExecuteChanged();
                MarkKnownCommand.RaiseCanExecuteChanged();
                MarkReviewAgainCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsAnswerHidden => !IsAnswerRevealed;

    public bool FavoritesOnly
    {
        get => _favoritesOnly;
        private set
        {
            if (SetProperty(ref _favoritesOnly, value))
            {
                OnPropertyChanged(nameof(FavoritesToggleLabel));
            }
        }
    }

    public bool EnglishToFrench
    {
        get => _englishToFrench;
        private set
        {
            if (SetProperty(ref _englishToFrench, value))
            {
                OnPropertyChanged(nameof(DirectionToggleLabel));
            }
        }
    }

    public string DirectionToggleLabel => EnglishToFrench ? "Sens : EN → FR" : "Sens : FR → EN";

    public string FavoritesToggleLabel => FavoritesOnly ? "★ Favoris seuls" : "Tous les mots";

    public string ProgressText => _deck.Count == 0
        ? "0 / 0"
        : $"Carte {Math.Min(_currentIndex + 1, _deck.Count)} / {_deck.Count}";

    public double ProgressRatio => _deck.Count == 0
        ? 0
        : (double)Math.Min(_currentIndex + (IsSessionCompleted ? 1 : 0), _deck.Count) / _deck.Count;

    public string ScoreSummaryText => $"Vous connaissez {_knownCount} mot(s) sur {_deck.Count}.";

    public string PromptLanguageLabel => EnglishToFrench ? "ANGLAIS" : "FRANÇAIS";

    public string AnswerLanguageLabel => EnglishToFrench ? "FRANÇAIS" : "ANGLAIS";

    public string PromptWord => CurrentCard is null
        ? string.Empty
        : EnglishToFrench ? CurrentCard.EnglishWord : CurrentCard.FrenchTranslation;

    public string PromptPhonetic => CurrentCard is not null && EnglishToFrench
        ? CurrentCard.Phonetic ?? string.Empty
        : string.Empty;

    public bool HasPromptPhonetic => !string.IsNullOrWhiteSpace(PromptPhonetic);

    public string AnswerWord => CurrentCard is null
        ? string.Empty
        : EnglishToFrench ? CurrentCard.FrenchTranslation : CurrentCard.EnglishWord;

    public string AnswerExample => CurrentCard is null
        ? string.Empty
        : EnglishToFrench ? CurrentCard.ExampleFrench ?? string.Empty : CurrentCard.ExampleEnglish ?? string.Empty;

    public bool HasAnswerExample => !string.IsNullOrWhiteSpace(AnswerExample);

    public RelayCommand RevealAnswerCommand { get; }
    public RelayCommand MarkKnownCommand { get; }
    public RelayCommand MarkReviewAgainCommand { get; }
    public AsyncRelayCommand RestartQuizCommand { get; }
    public AsyncRelayCommand ToggleDirectionCommand { get; }
    public AsyncRelayCommand ToggleFavoritesOnlyCommand { get; }
    public AsyncRelayCommand SpeakPromptCommand { get; }
    public AsyncRelayCommand SpeakAnswerCommand { get; }

    public async Task StartQuizAsync()
    {
        IsBusy = true;
        try
        {
            var all = await _dictionaryService.GetAllAsync();
            var filtered = FavoritesOnly ? all.Where(e => e.IsFavorite).ToList() : all.ToList();

            _deck.Clear();
            _deck.AddRange(filtered.OrderBy(_ => Random.Shared.Next()).Take(MaxCardsPerSession));
            _currentIndex = 0;
            _knownCount = 0;
            IsSessionCompleted = false;
            IsAnswerRevealed = false;
            NotifyCardProperties();
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasNoCards));
        }
    }

    private void RevealAnswer() => IsAnswerRevealed = true;

    private void AdvanceCard(bool known)
    {
        if (CurrentCard is null)
        {
            return;
        }

        if (known)
        {
            _knownCount++;
        }

        if (_currentIndex + 1 >= _deck.Count)
        {
            IsSessionCompleted = true;
            IsAnswerRevealed = false;
            OnPropertyChanged(nameof(ScoreSummaryText));
            OnPropertyChanged(nameof(ProgressRatio));
            return;
        }

        _currentIndex++;
        IsAnswerRevealed = false;
        NotifyCardProperties();
    }

    private async Task ToggleDirectionAsync()
    {
        EnglishToFrench = !EnglishToFrench;
        await StartQuizAsync();
    }

    private async Task ToggleFavoritesOnlyAsync()
    {
        FavoritesOnly = !FavoritesOnly;
        await StartQuizAsync();
    }

    private Task SpeakPromptAsync()
    {
        if (CurrentCard is null)
        {
            return Task.CompletedTask;
        }

        return EnglishToFrench
            ? _speechService.SpeakEnglishAsync(CurrentCard.EnglishWord)
            : _speechService.SpeakFrenchAsync(CurrentCard.FrenchTranslation);
    }

    private Task SpeakAnswerAsync()
    {
        if (CurrentCard is null)
        {
            return Task.CompletedTask;
        }

        return EnglishToFrench
            ? _speechService.SpeakFrenchAsync(CurrentCard.FrenchTranslation)
            : _speechService.SpeakEnglishAsync(CurrentCard.EnglishWord);
    }

    private void NotifyCardProperties()
    {
        OnPropertyChanged(nameof(CurrentCard));
        OnPropertyChanged(nameof(HasCards));
        OnPropertyChanged(nameof(HasNoCards));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(ProgressRatio));
        OnPropertyChanged(nameof(ScoreSummaryText));
        OnPropertyChanged(nameof(PromptLanguageLabel));
        OnPropertyChanged(nameof(AnswerLanguageLabel));
        OnPropertyChanged(nameof(PromptWord));
        OnPropertyChanged(nameof(PromptPhonetic));
        OnPropertyChanged(nameof(HasPromptPhonetic));
        OnPropertyChanged(nameof(AnswerWord));
        OnPropertyChanged(nameof(AnswerExample));
        OnPropertyChanged(nameof(HasAnswerExample));
        RevealAnswerCommand.RaiseCanExecuteChanged();
        MarkKnownCommand.RaiseCanExecuteChanged();
        MarkReviewAgainCommand.RaiseCanExecuteChanged();
    }
}
