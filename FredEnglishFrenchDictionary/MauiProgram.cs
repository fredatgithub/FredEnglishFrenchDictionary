using FredEnglishFrenchDictionary.Pages;
using FredEnglishFrenchDictionary.Services;
using FredEnglishFrenchDictionary.ViewModels;
using Microsoft.Extensions.Logging;

namespace FredEnglishFrenchDictionary;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<IDictionaryService, JsonDictionaryService>();
        builder.Services.AddSingleton<ISpeechService, MauiSpeechService>();

        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainPage>();

        builder.Services.AddSingleton<QuizViewModel>();
        builder.Services.AddSingleton<QuizPage>();

        builder.Services.AddTransient<EntryDetailViewModel>();
        builder.Services.AddTransient<EntryDetailPage>();

        builder.Services.AddTransient<EntryEditorViewModel>();
        builder.Services.AddTransient<EntryEditorPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
