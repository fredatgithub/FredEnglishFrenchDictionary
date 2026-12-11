using System.Text.Json.Serialization;

namespace FredEnglishFrenchDictionary.Models;

/// <summary>
/// Représente une entrée bilingue (anglais / français) dans le dictionnaire personnel.
/// </summary>
public sealed class DictionaryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string EnglishWord { get; set; } = string.Empty;

    public string FrenchTranslation { get; set; } = string.Empty;

    public string PartOfSpeech { get; set; } = DictionaryConstants.DefaultPartOfSpeech;

    public string? Phonetic { get; set; }

    public string? ExampleEnglish { get; set; }

    public string? ExampleFrench { get; set; }

    public string? Notes { get; set; }

    public bool IsFavorite { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    internal string? CachedSearchText { get; set; }

    [JsonIgnore]
    public bool HasPhonetic => !string.IsNullOrWhiteSpace(Phonetic);

    [JsonIgnore]
    public bool HasExamples => !string.IsNullOrWhiteSpace(ExampleEnglish) || !string.IsNullOrWhiteSpace(ExampleFrench);

    [JsonIgnore]
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);

    [JsonIgnore]
    public string FavoriteGlyph => IsFavorite ? "★" : "☆";
}

/// <summary>
/// Options de tri disponibles pour la liste du dictionnaire.
/// </summary>
public enum DictionarySortOrder
{
    EnglishAlphabetical,
    FrenchAlphabetical,
    MostRecent
}

/// <summary>
/// Constantes métier partagées pour le dictionnaire.
/// </summary>
public static class DictionaryConstants
{
    public const string AllCategoriesFilter = "Toutes";
    public const string DefaultPartOfSpeech = "Nom";

    public static IReadOnlyList<string> PartsOfSpeech { get; } =
    [
        "Nom",
        "Verbe",
        "Adjectif",
        "Adverbe",
        "Expression",
        "Préposition",
        "Autre"
    ];

    public static IReadOnlyList<string> CategoryFilters { get; } =
    [
        AllCategoriesFilter,
        "Nom",
        "Verbe",
        "Adjectif",
        "Adverbe",
        "Expression",
        "Préposition",
        "Autre"
    ];
}
