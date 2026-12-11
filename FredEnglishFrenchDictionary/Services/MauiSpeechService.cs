namespace FredEnglishFrenchDictionary.Services;

/// <summary>
/// Implémentation MAUI de la synthèse vocale utilisant <see cref="TextToSpeech"/>.
/// </summary>
public sealed class MauiSpeechService : ISpeechService
{
    private CancellationTokenSource? _activeSpeechCts;

    public Task SpeakEnglishAsync(string text, CancellationToken cancellationToken = default)
        => SpeakAsync(text, "en", cancellationToken);

    public Task SpeakFrenchAsync(string text, CancellationToken cancellationToken = default)
        => SpeakAsync(text, "fr", cancellationToken);

    private async Task SpeakAsync(string text, string languagePrefix, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var nextCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var previousCts = Interlocked.Exchange(ref _activeSpeechCts, nextCts);
        if (previousCts is not null)
        {
            try
            {
                await previousCts.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                previousCts.Dispose();
            }
        }

        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync().ConfigureAwait(false);
            var locale = locales.FirstOrDefault(l =>
                l.Language.StartsWith(languagePrefix, StringComparison.OrdinalIgnoreCase));

            var options = locale is null ? null : new SpeechOptions { Locale = locale };
            await TextToSpeech.Default.SpeakAsync(text.Trim(), options, nextCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Lecture interrompue par une nouvelle demande.
        }
        catch (Exception)
        {
            // Certains émulateurs ou appareils sans moteur TTS peuvent lever une exception.
        }
    }
}
