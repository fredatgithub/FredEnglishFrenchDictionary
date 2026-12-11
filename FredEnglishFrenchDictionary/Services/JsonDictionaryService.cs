using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FredEnglishFrenchDictionary.Models;

namespace FredEnglishFrenchDictionary.Services;

/// <summary>
/// Persistance locale du dictionnaire au format JSON dans le répertoire de données de l'application.
/// </summary>
public sealed class JsonDictionaryService : IDictionaryService
{
    private const string BundledDictionaryAssetName = "dictionary_en_fr.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _storagePath;
    private readonly string _bundledSeedMarkerPath;
    private List<DictionaryEntry>? _cache;

    public JsonDictionaryService()
    {
        _storagePath = Path.Combine(FileSystem.AppDataDirectory, "dictionary_en_fr.json");
        _bundledSeedMarkerPath = Path.Combine(FileSystem.AppDataDirectory, "dictionary_en_fr.v1.seeded");
    }

    public event EventHandler? DictionaryChanged;

    public async Task<IReadOnlyList<DictionaryEntry>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            return entries.ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DictionaryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var match = entries.FirstOrDefault(item => item.Id == id);
            return match is null ? null : CloneEntry(match);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DictionaryEntry> SaveAsync(DictionaryEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var now = DateTime.UtcNow;

            var normalized = CloneEntry(entry);
            normalized.EnglishWord = normalized.EnglishWord.Trim();
            normalized.FrenchTranslation = normalized.FrenchTranslation.Trim();
            normalized.PartOfSpeech = string.IsNullOrWhiteSpace(normalized.PartOfSpeech)
                ? DictionaryConstants.DefaultPartOfSpeech
                : normalized.PartOfSpeech.Trim();
            normalized.Phonetic = NormalizeOptional(normalized.Phonetic);
            normalized.ExampleEnglish = NormalizeOptional(normalized.ExampleEnglish);
            normalized.ExampleFrench = NormalizeOptional(normalized.ExampleFrench);
            normalized.Notes = NormalizeOptional(normalized.Notes);
            normalized.UpdatedAtUtc = now;

            var existingIndex = entries.FindIndex(item => item.Id == normalized.Id);
            if (existingIndex >= 0)
            {
                normalized.CreatedAtUtc = entries[existingIndex].CreatedAtUtc;
                entries[existingIndex] = normalized;
            }
            else
            {
                if (normalized.Id == Guid.Empty)
                {
                    normalized.Id = Guid.NewGuid();
                }

                normalized.CreatedAtUtc = now;
                entries.Add(normalized);
            }

            await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
            OnDictionaryChanged();
            return CloneEntry(normalized);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var removed = entries.RemoveAll(item => item.Id == id) > 0;
            if (!removed)
            {
                return false;
            }

            await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
            OnDictionaryChanged();
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<DictionaryEntry?> ToggleFavoriteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var match = entries.FirstOrDefault(item => item.Id == id);
            if (match is null)
            {
                return null;
            }

            match.IsFavorite = !match.IsFavorite;
            match.UpdatedAtUtc = DateTime.UtcNow;

            await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
            OnDictionaryChanged();
            return CloneEntry(match);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ExportToJsonFileAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var exportFileName = $"dictionnaire_en_fr_{DateTime.Now:yyyyMMdd_HHmmss}.json";
            var exportPath = Path.Combine(FileSystem.CacheDirectory, exportFileName);

            await using var stream = File.Create(exportPath);
            await JsonSerializer.SerializeAsync(stream, entries, JsonOptions, cancellationToken).ConfigureAwait(false);
            return exportPath;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<int> ImportFromJsonStreamAsync(Stream stream, bool replaceExisting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var imported = await JsonSerializer.DeserializeAsync<List<DictionaryEntry>>(stream, JsonOptions, cancellationToken).ConfigureAwait(false);
        if (imported is null)
        {
            return 0;
        }

        var validEntries = imported
            .Where(item => !string.IsNullOrWhiteSpace(item.EnglishWord) && !string.IsNullOrWhiteSpace(item.FrenchTranslation))
            .Select(item =>
            {
                var copy = CloneEntry(item);
                if (copy.Id == Guid.Empty)
                {
                    copy.Id = Guid.NewGuid();
                }

                copy.EnglishWord = copy.EnglishWord.Trim();
                copy.FrenchTranslation = copy.FrenchTranslation.Trim();
                copy.PartOfSpeech = string.IsNullOrWhiteSpace(copy.PartOfSpeech)
                    ? DictionaryConstants.DefaultPartOfSpeech
                    : copy.PartOfSpeech.Trim();
                copy.Phonetic = NormalizeOptional(copy.Phonetic);
                copy.ExampleEnglish = NormalizeOptional(copy.ExampleEnglish);
                copy.ExampleFrench = NormalizeOptional(copy.ExampleFrench);
                copy.Notes = NormalizeOptional(copy.Notes);
                if (copy.CreatedAtUtc == default)
                {
                    copy.CreatedAtUtc = DateTime.UtcNow;
                }

                copy.UpdatedAtUtc = DateTime.UtcNow;
                return copy;
            })
            .ToList();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            if (replaceExisting)
            {
                entries.Clear();
                entries.AddRange(validEntries);
                await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
                OnDictionaryChanged();
                return validEntries.Count;
            }

            var byId = entries.ToDictionary(e => e.Id);
            var byWordAndPos = new Dictionary<(string Word, string Pos), DictionaryEntry>();
            foreach (var entry in entries)
            {
                byWordAndPos.TryAdd((entry.EnglishWord.ToLowerInvariant(), entry.PartOfSpeech.ToLowerInvariant()), entry);
            }

            var addedOrUpdated = 0;
            foreach (var item in validEntries)
            {
                if (!byId.TryGetValue(item.Id, out var existing))
                {
                    byWordAndPos.TryGetValue((item.EnglishWord.ToLowerInvariant(), item.PartOfSpeech.ToLowerInvariant()), out existing);
                }

                if (existing is not null)
                {
                    existing.FrenchTranslation = item.FrenchTranslation;
                    existing.Phonetic = item.Phonetic ?? existing.Phonetic;
                    existing.ExampleEnglish = item.ExampleEnglish ?? existing.ExampleEnglish;
                    existing.ExampleFrench = item.ExampleFrench ?? existing.ExampleFrench;
                    existing.Notes = item.Notes ?? existing.Notes;
                    existing.IsFavorite = existing.IsFavorite || item.IsFavorite;
                    existing.UpdatedAtUtc = DateTime.UtcNow;
                    existing.CachedSearchText = null;
                }
                else
                {
                    entries.Add(item);
                    byId[item.Id] = item;
                    byWordAndPos.TryAdd((item.EnglishWord.ToLowerInvariant(), item.PartOfSpeech.ToLowerInvariant()), item);
                }

                addedOrUpdated++;
            }

            await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
            OnDictionaryChanged();
            return addedOrUpdated;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<int> MergeBundledDictionaryAsync(CancellationToken cancellationToken = default)
    {
        await using var bundledStream = await FileSystem.OpenAppPackageFileAsync(BundledDictionaryAssetName).ConfigureAwait(false);
        var bundled = await JsonSerializer.DeserializeAsync<List<DictionaryEntry>>(bundledStream, JsonOptions, cancellationToken).ConfigureAwait(false);
        if (bundled is null || bundled.Count == 0)
        {
            return 0;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);
            var added = MergeMissingEntries(entries, bundled);
            if (added > 0)
            {
                await PersistAsync(entries, cancellationToken).ConfigureAwait(false);
                OnDictionaryChanged();
            }

            await MarkBundledSeededAsync(cancellationToken).ConfigureAwait(false);
            return added;
        }
        finally
        {
            _gate.Release();
        }
    }

    public static bool MatchesSearch(DictionaryEntry entry, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        var normalizedQuery = RemoveDiacritics(query.Trim());
        var searchIndex = entry.CachedSearchText ??= BuildSearchText(entry);
        return searchIndex.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildSearchText(DictionaryEntry entry)
    {
        var builder = new StringBuilder(64);
        builder.Append(RemoveDiacritics(entry.EnglishWord));
        builder.Append('\n');
        builder.Append(RemoveDiacritics(entry.FrenchTranslation));

        if (!string.IsNullOrWhiteSpace(entry.Notes))
        {
            builder.Append('\n');
            builder.Append(RemoveDiacritics(entry.Notes));
        }

        if (!string.IsNullOrWhiteSpace(entry.ExampleEnglish))
        {
            builder.Append('\n');
            builder.Append(RemoveDiacritics(entry.ExampleEnglish));
        }

        if (!string.IsNullOrWhiteSpace(entry.ExampleFrench))
        {
            builder.Append('\n');
            builder.Append(RemoveDiacritics(entry.ExampleFrench));
        }

        return builder.ToString();
    }

    private async Task<List<DictionaryEntry>> EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        if (!File.Exists(_storagePath))
        {
            var copied = await TryCopyBundledDictionaryAsync(cancellationToken).ConfigureAwait(false);
            if (copied)
            {
                await MarkBundledSeededAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        if (File.Exists(_storagePath))
        {
            try
            {
                await using var stream = File.OpenRead(_storagePath);
                var loaded = await JsonSerializer.DeserializeAsync<List<DictionaryEntry>>(stream, JsonOptions, cancellationToken).ConfigureAwait(false);
                if (loaded is not null)
                {
                    if (!File.Exists(_bundledSeedMarkerPath))
                    {
                        await TryMergeBundledOnUpgradeAsync(loaded, cancellationToken).ConfigureAwait(false);
                    }

                    _cache = loaded;
                    return _cache;
                }
            }
            catch (JsonException)
            {
                // Si le fichier est corrompu, on repart proprement avec le jeu initial.
            }
        }

        _cache = CreateStarterEntries();
        await PersistAsync(_cache, cancellationToken).ConfigureAwait(false);
        return _cache;
    }

    private async Task<bool> TryCopyBundledDictionaryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var bundledStream = await FileSystem.OpenAppPackageFileAsync(BundledDictionaryAssetName).ConfigureAwait(false);
            var directory = Path.GetDirectoryName(_storagePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _storagePath + ".seed";
            await using (var targetStream = File.Create(tempPath))
            {
                await bundledStream.CopyToAsync(targetStream, cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, _storagePath, overwrite: true);
            return true;
        }
        catch (Exception)
        {
            // Fallback sur CreateStarterEntries si l'asset embarqué est indisponible.
            return false;
        }
    }

    private async Task TryMergeBundledOnUpgradeAsync(List<DictionaryEntry> existingEntries, CancellationToken cancellationToken)
    {
        try
        {
            await using var bundledStream = await FileSystem.OpenAppPackageFileAsync(BundledDictionaryAssetName).ConfigureAwait(false);
            var bundled = await JsonSerializer.DeserializeAsync<List<DictionaryEntry>>(bundledStream, JsonOptions, cancellationToken).ConfigureAwait(false);
            if (bundled is null || bundled.Count == 0)
            {
                return;
            }

            var added = MergeMissingEntries(existingEntries, bundled);
            if (added > 0)
            {
                await PersistAsync(existingEntries, cancellationToken).ConfigureAwait(false);
            }

            await MarkBundledSeededAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Si l'asset embarqué est indisponible, on réessaiera au prochain démarrage.
        }
    }

    private static int MergeMissingEntries(List<DictionaryEntry> existingEntries, IEnumerable<DictionaryEntry> incoming)
    {
        var existingIds = existingEntries.Select(e => e.Id).ToHashSet();
        var existingKeys = new HashSet<(string Word, string Pos)>();
        foreach (var entry in existingEntries)
        {
            var existingWord = (entry.EnglishWord ?? string.Empty).Trim().ToLowerInvariant();
            var existingPos = (entry.PartOfSpeech ?? DictionaryConstants.DefaultPartOfSpeech).Trim().ToLowerInvariant();
            existingKeys.Add((existingWord, existingPos));
        }

        var added = 0;
        foreach (var item in incoming)
        {
            if (string.IsNullOrWhiteSpace(item.EnglishWord) || string.IsNullOrWhiteSpace(item.FrenchTranslation))
            {
                continue;
            }

            var key = (item.EnglishWord.Trim().ToLowerInvariant(), (item.PartOfSpeech ?? DictionaryConstants.DefaultPartOfSpeech).Trim().ToLowerInvariant());
            if (existingIds.Contains(item.Id) || existingKeys.Contains(key))
            {
                continue;
            }

            existingEntries.Add(item);
            existingIds.Add(item.Id);
            existingKeys.Add(key);
            added++;
        }

        return added;
    }

    private async Task MarkBundledSeededAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_bundledSeedMarkerPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(_bundledSeedMarkerPath, "1", cancellationToken).ConfigureAwait(false);
    }

    private async Task PersistAsync(List<DictionaryEntry> entries, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _storagePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, entries, JsonOptions, cancellationToken).ConfigureAwait(false);
        }

        File.Move(tempPath, _storagePath, overwrite: true);
    }

    private void OnDictionaryChanged() => DictionaryChanged?.Invoke(this, EventArgs.Empty);

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string RemoveDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static DictionaryEntry CloneEntry(DictionaryEntry source) => new()
    {
        Id = source.Id,
        EnglishWord = source.EnglishWord,
        FrenchTranslation = source.FrenchTranslation,
        PartOfSpeech = source.PartOfSpeech,
        Phonetic = source.Phonetic,
        ExampleEnglish = source.ExampleEnglish,
        ExampleFrench = source.ExampleFrench,
        Notes = source.Notes,
        IsFavorite = source.IsFavorite,
        CreatedAtUtc = source.CreatedAtUtc,
        UpdatedAtUtc = source.UpdatedAtUtc
    };

    private static List<DictionaryEntry> CreateStarterEntries()
    {
        var now = DateTime.UtcNow;
        return
        [
            new DictionaryEntry
            {
                EnglishWord = "achieve",
                FrenchTranslation = "accomplir, atteindre",
                PartOfSpeech = "Verbe",
                Phonetic = "/əˈtʃiːv/",
                ExampleEnglish = "She worked hard to achieve her goals.",
                ExampleFrench = "Elle a travaillé dur pour atteindre ses objectifs.",
                IsFavorite = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "actually",
                FrenchTranslation = "en fait, à vrai dire",
                PartOfSpeech = "Adverbe",
                Phonetic = "/ˈæk.tʃu.ə.li/",
                ExampleEnglish = "Actually, I prefer tea over coffee.",
                ExampleFrench = "En fait, je préfère le thé au café.",
                Notes = "Faux-ami : ne signifie pas « actuellement » (currently).",
                IsFavorite = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "book",
                FrenchTranslation = "livre / réserver",
                PartOfSpeech = "Nom",
                Phonetic = "/bʊk/",
                ExampleEnglish = "I need to book a table for tonight.",
                ExampleFrench = "Je dois réserver une table pour ce soir.",
                Notes = "Nom = livre ; Verbe = réserver.",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "break the ice",
                FrenchTranslation = "briser la glace",
                PartOfSpeech = "Expression",
                ExampleEnglish = "He told a joke to break the ice.",
                ExampleFrench = "Il a raconté une blague pour briser la glace.",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "eventually",
                FrenchTranslation = "finalement, au bout du compte",
                PartOfSpeech = "Adverbe",
                Phonetic = "/ɪˈven.tʃu.ə.li/",
                ExampleEnglish = "We eventually found the right street.",
                ExampleFrench = "Nous avons finalement trouvé la bonne rue.",
                Notes = "Faux-ami : ne signifie pas « éventuellement » (possibly / maybe).",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "grateful",
                FrenchTranslation = "reconnaissant(e)",
                PartOfSpeech = "Adjectif",
                Phonetic = "/ˈɡreɪt.fəl/",
                ExampleEnglish = "I am very grateful for your help.",
                ExampleFrench = "Je suis très reconnaissant de votre aide.",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "knowledge",
                FrenchTranslation = "connaissance, savoir",
                PartOfSpeech = "Nom",
                Phonetic = "/ˈnɒl.ɪdʒ/",
                ExampleEnglish = "Reading expands your knowledge.",
                ExampleFrench = "La lecture enrichit vos connaissances.",
                Notes = "Indénombrable en anglais (pas de pluriel).",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new DictionaryEntry
            {
                EnglishWord = "reliable",
                FrenchTranslation = "fiable",
                PartOfSpeech = "Adjectif",
                Phonetic = "/rɪˈlaɪ.ə.bəl/",
                ExampleEnglish = "This dictionary app is fast and reliable.",
                ExampleFrench = "Cette application de dictionnaire est rapide et fiable.",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            }
        ];
    }
}
