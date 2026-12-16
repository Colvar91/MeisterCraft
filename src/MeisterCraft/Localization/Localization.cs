using Dalamud.Game;

namespace MeisterCraft;

internal static class Localization
{
    public static void Apply(UiLanguage choice) => UiText.Set(choice, Svc.ClientState.ClientLanguage switch
    {
        ClientLanguage.German => UiLanguage.German,
        ClientLanguage.French => UiLanguage.French,
        ClientLanguage.Japanese => UiLanguage.Japanese,
        _ => UiLanguage.English,
    });

    public static string LanguageLabel => UiText.Pick("Sprache", "Language", "Langue", "言語");

    public static string Label(UiLanguage option) => option switch
    {
        UiLanguage.German => "Deutsch",
        UiLanguage.French => "Français",
        UiLanguage.Japanese => "日本語",
        UiLanguage.English => "English",
        _ => UiText.Pick("Wie das Spiel", "Match game", "Langue du jeu", "ゲームに合わせる"),
    };

    public static string GameNamesHint => UiText.Pick(
        "Rezept- und Aktionsnamen bleiben in der Spielsprache.",
        "Recipe and action names follow the game language.",
        "Les recettes et les actions gardent les noms du jeu.",
        "レシピ名とアクション名はゲームの言語に従います。");
}
