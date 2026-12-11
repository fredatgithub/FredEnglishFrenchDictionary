using FredEnglishFrenchDictionary.Pages;

namespace FredEnglishFrenchDictionary;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(nameof(EntryDetailPage), typeof(EntryDetailPage));
        Routing.RegisterRoute(nameof(EntryEditorPage), typeof(EntryEditorPage));
    }
}
