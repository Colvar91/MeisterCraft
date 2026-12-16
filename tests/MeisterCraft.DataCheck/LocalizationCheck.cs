using System.Text;
using System.Text.RegularExpressions;
using MeisterCraft;

internal static class LocalizationCheck
{
    public static void Run()
    {
        var original = UiText.Current;
        var languages = new[] { UiLanguage.German, UiLanguage.English, UiLanguage.French, UiLanguage.Japanese };
        var tables = new[]
        {
            typeof(Configuration).Assembly.GetType("MeisterCraft.Loc", true)!,
            typeof(UiText).Assembly.GetType("MeisterCraft.SolverText", true)!,
        };
        var checkedStrings = 0;
        try
        {
            foreach (var client in languages)
            {
                UiText.Set(UiLanguage.Auto, client);
                Check(UiText.Current == client, "Automatic language");
                foreach (var manual in languages)
                {
                    UiText.Set(manual, client);
                    Check(UiText.Current == manual, "Language override");
                }
            }
            UiText.Set(UiLanguage.Auto, (UiLanguage)999);
            Check(UiText.Current == UiLanguage.English, "Unknown language fallback");

            foreach (var table in tables)
            foreach (var property in table.GetProperties())
            {
                string? signature = null;
                foreach (var language in languages)
                {
                    UiText.Set(language, UiLanguage.English);
                    var value = (string)property.GetValue(null)!;
                    Check(!string.IsNullOrWhiteSpace(value), property.Name);
                    CompositeFormat.Parse(value);
                    // Translators can reorder numbered arguments but must preserve ImGui IDs and format tokens.
                    var tokens = Regex.Matches(value, @"\{\d+[^}]*\}|##.*|%d|%%|<se\.\d+>|/echo|/mlock|/mcraft|<wait>")
                        .Select(m => m.Value).Order(StringComparer.Ordinal);
                    var actual = string.Join("|", tokens);
                    signature ??= actual;
                    Check(signature == actual, $"{property.Name} ({language})");
                    checkedStrings++;
                }
            }
            Console.WriteLine($"PASS {checkedStrings} localized strings and all client/override combinations.");
        }
        finally
        {
            UiText.Set(original, original);
        }
    }

    private static void Check(bool valid, string name)
    {
        if (!valid)
            throw new InvalidOperationException($"Localization check failed for {name}");
    }
}
