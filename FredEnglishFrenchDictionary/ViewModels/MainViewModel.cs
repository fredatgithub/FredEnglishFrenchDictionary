using FredEnglishFrenchDictionary.Models;
using FredEnglishFrenchDictionary.Pages;
using FredEnglishFrenchDictionary.Services;

namespace FredEnglishFrenchDictionary.ViewModels;

/// <summary>
/// ViewModel de la page principale listant et filtrant les entrées du dictionnaire.
/// </summary>
public sealed class MainViewModel : BaseViewModel
{
    private const int PageSize = 150;

    private readonly IDictionaryService _dictionaryService;
    private readonly ISpeechService _speechService;
    private List<DictionaryEntry> _allEntries = [];
    private List<DictionaryEntry> _filteredResults = [];
    private CancellationTokenSource? _searchDebounceCts;
    private string _searchQuery = string.Empty;
    private bool _showFavoritesOnly;
    private string _selectedCategoryFilter = DictionaryConstants.AllCategoriesFilter;
    private DictionarySortOrder _sortOrder = DictionarySortOrder.EnglishAlphabetical;
    private string _summaryText = "Chargement du dictionnaire...";
    private bool _isEmpty;
    private bool _hasActiveFilters;

    public MainViewModel(IDictionaryService dictionaryService, ISpeechService speechService)
    {
        _dictionaryService = dictionaryService;
        _speechService = speechService;

        LoadCommand = new AsyncRelayCommand(LoadEntriesAsync);
        LoadMoreCommand = new RelayCommand(LoadMoreEntries);
        AddEntryCommand = new AsyncRelayCommand(NavigateToAddAsync);
        OpenEntryCommand = new AsyncRelayCommand<DictionaryEntry>(NavigateToDetailAsync);
        ToggleFavoriteCommand = new AsyncRelayCommand<DictionaryEntry>(ToggleFavoriteAsync);
        DeleteEntryCommand = new AsyncRelayCommand<DictionaryEntry>(DeleteEntryAsync);
        SpeakEnglishCommand = new AsyncRelayCommand<DictionaryEntry>(SpeakEnglishAsync);
        CycleSortOrderCommand = new RelayCommand(CycleSortOrder);
        ToggleFavoritesFilterCommand = new RelayCommand(ToggleFavoritesFilter);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
        ShowToolsMenuCommand = new AsyncRelayCommand(ShowToolsMenuAsync);

        _dictionaryService.DictionaryChanged += OnDictionaryChanged;
    }

    public BatchObservableCollection<DictionaryEntry> FilteredEntries { get; } = [];

    public IReadOnlyList<string> CategoryFilters => DictionaryConstants.CategoryFilters;

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                DebouncedApplyFilters();
            }
        }
    }

    public bool ShowFavoritesOnly
    {
        get => _showFavoritesOnly;
        set
        {
            if (SetProperty(ref _showFavoritesOnly, value))
            {
                OnPropertyChanged(nameof(FavoritesFilterLabel));
                ApplyFilters();
            }
        }
    }

    public string FavoritesFilterLabel => ShowFavoritesOnly ? "★ Favoris" : "☆ Favoris";

    public string SelectedCategoryFilter
    {
        get => _selectedCategoryFilter;
        set
        {
            if (SetProperty(ref _selectedCategoryFilter, value ?? DictionaryConstants.AllCategoriesFilter))
            {
                ApplyFilters();
            }
        }
    }

    public DictionarySortOrder SortOrder
    {
        get => _sortOrder;
        set
        {
            if (SetProperty(ref _sortOrder, value))
            {
                OnPropertyChanged(nameof(SortOrderLabel));
                ApplyFilters();
            }
        }
    }

    public string SortOrderLabel => SortOrder switch
    {
        DictionarySortOrder.EnglishAlphabetical => "Tri : A-Z (EN)",
        DictionarySortOrder.FrenchAlphabetical => "Tri : A-Z (FR)",
        DictionarySortOrder.MostRecent => "Tri : Récents",
        _ => "Tri"
    };

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public bool IsEmpty
    {
        get => _isEmpty;
        private set => SetProperty(ref _isEmpty, value);
    }

    public bool HasActiveFilters
    {
        get => _hasActiveFilters;
        private set => SetProperty(ref _hasActiveFilters, value);
    }

    public AsyncRelayCommand LoadCommand { get; }
    public RelayCommand LoadMoreCommand { get; }
    public AsyncRelayCommand AddEntryCommand { get; }
    public AsyncRelayCommand<DictionaryEntry> OpenEntryCommand { get; }
    public AsyncRelayCommand<DictionaryEntry> ToggleFavoriteCommand { get; }
    public AsyncRelayCommand<DictionaryEntry> DeleteEntryCommand { get; }
    public AsyncRelayCommand<DictionaryEntry> SpeakEnglishCommand { get; }
    public RelayCommand CycleSortOrderCommand { get; }
    public RelayCommand ToggleFavoritesFilterCommand { get; }
    public RelayCommand ClearFiltersCommand { get; }
    public AsyncRelayCommand ShowToolsMenuCommand { get; }

    public async Task LoadEntriesAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var entries = await Task.Run(() => _dictionaryService.GetAllAsync());
            _allEntries = entries.ToList();
            ApplyFilters();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnDictionaryChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(async () => await LoadEntriesAsync());
    }

    private async void DebouncedApplyFilters()
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        _searchDebounceCts = new CancellationTokenSource();
        var token = _searchDebounceCts.Token;

        if (!string.IsNullOrEmpty(SearchQuery))
        {
            try
            {
                await Task.Delay(150, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (!token.IsCancellationRequested)
        {
            ApplyFilters();
        }
    }

    private void ApplyFilters()
    {
        IEnumerable<DictionaryEntry> query = _allEntries;

        if (ShowFavoritesOnly)
        {
            query = query.Where(entry => entry.IsFavorite);
        }

        if (!string.Equals(SelectedCategoryFilter, DictionaryConstants.AllCategoriesFilter, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(entry => string.Equals(entry.PartOfSpeech, SelectedCategoryFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            query = query.Where(entry => JsonDictionaryService.MatchesSearch(entry, SearchQuery));
        }

        query = SortOrder switch
        {
            DictionarySortOrder.FrenchAlphabetical => query
                .OrderBy(entry => entry.FrenchTranslation, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.EnglishWord, StringComparer.OrdinalIgnoreCase),
            DictionarySortOrder.MostRecent => query
                .OrderByDescending(entry => entry.UpdatedAtUtc)
                .ThenBy(entry => entry.EnglishWord, StringComparer.OrdinalIgnoreCase),
            _ => query
                .OrderBy(entry => entry.EnglishWord, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.FrenchTranslation, StringComparer.CurrentCultureIgnoreCase)
        };

        _filteredResults = query.ToList();
        FilteredEntries.ReplaceAll(_filteredResults.Take(PageSize));

        IsEmpty = _filteredResults.Count == 0;
        HasActiveFilters = ShowFavoritesOnly
            || !string.IsNullOrWhiteSpace(SearchQuery)
            || !string.Equals(SelectedCategoryFilter, DictionaryConstants.AllCategoriesFilter, StringComparison.OrdinalIgnoreCase);

        var favoriteCount = _allEntries.Count(entry => entry.IsFavorite);
        SummaryText = HasActiveFilters
            ? $"{_filteredResults.Count:N0} résultat(s) sur {_allEntries.Count:N0} mot(s) • {favoriteCount} favori(s)"
            : $"{_allEntries.Count:N0} mot(s) dans votre dictionnaire • {favoriteCount} favori(s)";
    }

    private void LoadMoreEntries()
    {
        var loadedCount = FilteredEntries.Count;
        if (loadedCount >= _filteredResults.Count)
        {
            return;
        }

        FilteredEntries.AddRange(_filteredResults.Skip(loadedCount).Take(PageSize));
    }

    private void CycleSortOrder()
    {
        SortOrder = SortOrder switch
        {
            DictionarySortOrder.EnglishAlphabetical => DictionarySortOrder.FrenchAlphabetical,
            DictionarySortOrder.FrenchAlphabetical => DictionarySortOrder.MostRecent,
            _ => DictionarySortOrder.EnglishAlphabetical
        };
    }

    private void ToggleFavoritesFilter() => ShowFavoritesOnly = !ShowFavoritesOnly;

    private void ClearFilters()
    {
        _searchDebounceCts?.Cancel();
        _searchQuery = string.Empty;
        _showFavoritesOnly = false;
        _selectedCategoryFilter = DictionaryConstants.AllCategoriesFilter;

        OnPropertyChanged(nameof(SearchQuery));
        OnPropertyChanged(nameof(ShowFavoritesOnly));
        OnPropertyChanged(nameof(FavoritesFilterLabel));
        OnPropertyChanged(nameof(SelectedCategoryFilter));

        ApplyFilters();
    }

    private static Task NavigateToAddAsync()
        => Shell.Current.GoToAsync(nameof(EntryEditorPage));

    private static Task NavigateToDetailAsync(DictionaryEntry? entry)
        => entry is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"{nameof(EntryDetailPage)}?entryId={entry.Id}");

    private async Task ToggleFavoriteAsync(DictionaryEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        await _dictionaryService.ToggleFavoriteAsync(entry.Id);
    }

    private async Task DeleteEntryAsync(DictionaryEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        var confirmed = await Shell.Current.DisplayAlert(
            "Supprimer le mot",
            $"Voulez-vous supprimer « {entry.EnglishWord} » ({entry.FrenchTranslation}) ?",
            "Supprimer",
            "Annuler");

        if (!confirmed)
        {
            return;
        }

        await _dictionaryService.DeleteAsync(entry.Id);
    }

    private Task SpeakEnglishAsync(DictionaryEntry? entry)
        => entry is null ? Task.CompletedTask : _speechService.SpeakEnglishAsync(entry.EnglishWord);

    private async Task ShowToolsMenuAsync()
    {
        const string loadBundledAction = "Charger le dictionnaire intégré (63 000+ mots)";
        const string exportAction = "Exporter le dictionnaire (JSON)";
        const string importMergeAction = "Importer et fusionner (JSON)";
        const string importReplaceAction = "Importer et remplacer (JSON)";

        var choice = await Shell.Current.DisplayActionSheet(
            "Sauvegarde & Import",
            "Fermer",
            null,
            loadBundledAction,
            exportAction,
            importMergeAction,
            importReplaceAction);

        switch (choice)
        {
            case loadBundledAction:
                await LoadBundledDictionaryAsync();
                break;
            case exportAction:
                await ExportDictionaryAsync();
                break;
            case importMergeAction:
                await ImportDictionaryAsync(replaceExisting: false);
                break;
            case importReplaceAction:
                await ImportDictionaryAsync(replaceExisting: true);
                break;
        }
    }

    private async Task LoadBundledDictionaryAsync()
    {
        try
        {
            var added = await _dictionaryService.MergeBundledDictionaryAsync();
            await Shell.Current.DisplayAlert(
                "Dictionnaire intégré",
                added > 0
                    ? $"{added:N0} entrée(s) ajoutée(s) à votre dictionnaire."
                    : "Toutes les entrées du dictionnaire intégré sont déjà présentes.",
                "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Erreur", ex.Message, "OK");
        }
    }

    private async Task ExportDictionaryAsync()
    {
        try
        {
            var exportPath = await _dictionaryService.ExportToJsonFileAsync();
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Exporter mon dictionnaire anglais/français",
                File = new ShareFile(exportPath)
            });
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Erreur d'export", ex.Message, "OK");
        }
    }

    private async Task ImportDictionaryAsync(bool replaceExisting)
    {
        if (replaceExisting)
        {
            var confirm = await Shell.Current.DisplayAlert(
                "Remplacer le dictionnaire",
                "Cette action remplacera tous vos mots actuels par ceux du fichier importé. Continuer ?",
                "Remplacer",
                "Annuler");

            if (!confirm)
            {
                return;
            }
        }

        try
        {
            var fileResult = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Sélectionner un fichier JSON de dictionnaire"
            });

            if (fileResult is null)
            {
                return;
            }

            await using var stream = await fileResult.OpenReadAsync();
            var count = await _dictionaryService.ImportFromJsonStreamAsync(stream, replaceExisting);
            await Shell.Current.DisplayAlert(
                "Import terminé",
                $"{count} entrée(s) importée(s) avec succès.",
                "OK");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert(
                "Erreur d'import",
                $"Impossible de lire le fichier sélectionné : {ex.Message}",
                "OK");
        }
    }
}
