using FredEnglishFrenchDictionary.Models;

namespace FredEnglishFrenchDictionary.Services;

/// <summary>
/// Contrat de gestion et de persistance des entrées du dictionnaire anglais/français.
/// </summary>
public interface IDictionaryService
{
    event EventHandler? DictionaryChanged;

    Task<IReadOnlyList<DictionaryEntry>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<DictionaryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DictionaryEntry> SaveAsync(DictionaryEntry entry, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DictionaryEntry?> ToggleFavoriteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<string> ExportToJsonFileAsync(CancellationToken cancellationToken = default);

    Task<int> ImportFromJsonStreamAsync(Stream stream, bool replaceExisting, CancellationToken cancellationToken = default);

    Task<int> MergeBundledDictionaryAsync(CancellationToken cancellationToken = default);
}
