namespace MeisterCraft;

// Persisted in the plugin configuration. Append new options to keep existing choices stable.
public enum UiLanguage { Auto, English, German, French, Japanese }

public static class UiText
{
    // Solver tasks may still be running when the UI changes language.
    private static volatile UiLanguage _current = UiLanguage.English;

    public static UiLanguage Current => _current;

    public static void Set(UiLanguage choice, UiLanguage client)
    {
        var selected = choice == UiLanguage.Auto ? client : choice;
        _current = selected is UiLanguage.German or UiLanguage.French or UiLanguage.Japanese
            ? selected : UiLanguage.English;
    }

    public static string Pick(string de, string en, string fr, string ja) => _current switch
    {
        UiLanguage.German => de,
        UiLanguage.French => fr,
        UiLanguage.Japanese => ja,
        _ => en,
    };
}
