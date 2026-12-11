namespace FredEnglishFrenchDictionary.Services;

/// <summary>
/// Service de synthèse vocale pour prononcer les mots anglais et français.
/// </summary>
public interface ISpeechService
{
    Task SpeakEnglishAsync(string text, CancellationToken cancellationToken = default);

    Task SpeakFrenchAsync(string text, CancellationToken cancellationToken = default);
}
