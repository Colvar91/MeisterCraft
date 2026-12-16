namespace MeisterCraft;

/// <summary>UI text in German, English, French and Japanese. Keep format arguments and ImGui IDs in sync.</summary>
internal static class SolverText
{

    // MacroSolver

    public static string AlreadyComplete => UiText.Pick(
        "Die Synthese ist bereits abgeschlossen.",
        "Synthesis is already complete.",
        "Synthèse déjà terminée.",
        "製作は完了しています。");

    public static string NotEnoughProgress => UiText.Pick(
        "Mit diesen Werten kann der Fortschritt nicht auf 100 % gebracht werden.",
        "These stats cannot reach 100% progress.",
        "Ces caractéristiques ne permettent pas d’atteindre 100 % de progression.",
        "現在のステータスでは作業を完了できません。");

    public static string InvalidSolution => UiText.Pick(
        "Interner Fehler: Lösung ist ungültig (Aktion {0}).",
        "Invalid solution at action {0}.",
        "Solution invalide à l’action {0}.",
        "解が無効です（アクション{0}）。");

    public static string NoSolution => UiText.Pick(
        "Keine Lösung gefunden.",
        "No solution found.",
        "Aucune solution trouvée.",
        "解が見つかりません。");

    public static string UnreachableQuality => UiText.Pick(
        "Die Zielqualität ist mit diesen Werten nicht erreichbar.",
        "Target quality is out of reach with these stats.",
        "Qualité cible inaccessible avec ces caractéristiques.",
        "現在のステータスでは目標品質に届きません。");
}
