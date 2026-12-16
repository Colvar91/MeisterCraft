namespace MeisterCraft;

/// <summary>UI text in German, English, French and Japanese. Keep format arguments and ImGui IDs in sync.</summary>
internal static class Loc
{

    // CraftExecutor

    public static string Component => UiText.Pick(
        "Vorprodukt",
        "Component",
        "Composant",
        "中間素材");

    public static string Mission => UiText.Pick(
        "Mission",
        "Mission",
        "Mission",
        "ミッション");

    public static string Manual => UiText.Pick(
        "Manuell",
        "Manual",
        "Manuel",
        "手動");

    public static string Ready => UiText.Pick(
        "Bereit",
        "Ready",
        "Prêt",
        "待機中");

    public static string IgnoredICEOrderForRecipeQuantity => UiText.Pick(
        "ICE-Auftrag ignoriert: Rezept {0}, Menge {1}.",
        "Ignored ICE order for recipe {0}, quantity {1}.",
        "Commande ICE ignorée (recette {0}, quantité {1}).",
        "ICEの依頼を無視（レシピ{0}、数量{1}）。");

    public static string Starting => UiText.Pick(
        "Starte",
        "Starting",
        "Démarrage",
        "開始中");

    public static string StoppedAtPhase => UiText.Pick(
        "Gestoppt in Phase {0}{1}.",
        "Stopped at phase {0}{1}.",
        "Arrêt à la phase {0}{1}.",
        "フェーズ{0}で停止{1}。");

    public static string QueueCleared => UiText.Pick(
        ", Warteschlange geleert",
        ", queue cleared",
        ", file vidée",
        "、キューをクリア");

    public static string Stopped => UiText.Pick(
        "Gestoppt",
        "Stopped",
        "Arrêté",
        "停止");

    public static string PausingAfterThisCraft => UiText.Pick(
        "Pausiert nach diesem Craft",
        "Pausing after this craft",
        "Pause après cette synthèse",
        "この製作後に一時停止");

    public static string Paused => UiText.Pick(
        "Pausiert.",
        "Paused.",
        "En pause.",
        "一時停止しました。");

    public static string PausedCraftExecutor => UiText.Pick(
        "Pausiert",
        "Paused",
        "En pause",
        "一時停止中");

    public static string PausedSelectResumeToContinue => UiText.Pick(
        "Pausiert. Mit „Fortsetzen“ geht es weiter.",
        "Paused. Select Resume to continue.",
        "En pause. Sélectionnez Reprendre pour continuer.",
        "一時停止中。「再開」で続行します。");

    public static string InternalError => UiText.Pick(
        "Interner Fehler: {0}",
        "Internal error — {0}",
        "Erreur interne — {0}",
        "内部エラー：{0}");

    public static string Skipped => UiText.Pick(
        " {0} übersprungen.",
        " Skipped {0}.",
        " Éléments ignorés : {0}.",
        " {0}件スキップ。");

    public static string DoneSkipped => UiText.Pick(
        "Fertig, {0} übersprungen",
        "Done, skipped {0}",
        "Terminé, éléments ignorés : {0}",
        "完了、スキップ{0}件");

    public static string AllOrdersComplete => UiText.Pick(
        "Alle Aufträge erledigt",
        "All orders complete",
        "Commandes terminées",
        "すべての依頼が完了");

    public static string QueueCompleteCraftsFailedSkipped => UiText.Pick(
        "Warteschlange fertig: {0} Crafts, {1} fehlgeschlagen, {2} übersprungen.",
        "Queue complete. Crafts: {0}, failed: {1}, skipped: {2}.",
        "File terminée. Synthèses : {0}, échecs : {1}, ignorées : {2}.",
        "キュー完了。製作{0}回、失敗{1}回、スキップ{2}回。");

    public static string OrdersFinished => UiText.Pick(
        "Alle Aufträge erledigt: {0} Crafts in {1:h\\:mm\\:ss}, davon {2}× Zielqualität.",
        "All done. {0} crafts in {1:h\\:mm\\:ss}, {2} at target quality.",
        "Terminé. {0} synthèses en {1:h\\:mm\\:ss}, dont {2} à la qualité cible.",
        "全{0}回の製作が{1:h\\:mm\\:ss}で完了。目標品質達成{2}回。");

    public static string AllOrdersCompleteCraftExecutor => UiText.Pick(
        "Alle Aufträge erledigt.",
        "All orders complete.",
        "Toutes les commandes sont terminées.",
        "すべての依頼が完了しました。");

    public static string Waiting => UiText.Pick(
        "Warte",
        "Waiting",
        "En attente",
        "待機中");

    public static string FinishTheOpenSynthesisManuallyTo => UiText.Pick(
        "Warte auf die offene Synthese – bitte von Hand zu Ende craften.",
        "Finish the open synthesis manually to continue.",
        "Terminez la synthèse en cours manuellement.",
        "現在の製作を手動で完了してください。");

    public static string WaitingForCombatLoadingOrDismount => UiText.Pick(
        "Warte (Kampf, Ladebildschirm, Reittier)",
        "Waiting for combat, loading or dismount",
        "Attente de fin du combat, du chargement ou de la descente de monture",
        "戦闘・ロード・騎乗の終了待ち");

    public static string WaitingForCharacterData => UiText.Pick(
        "Warte auf Charakterdaten",
        "Waiting for character data",
        "Attente des données du personnage",
        "キャラクター情報待ち");

    public static string InventoryFullFreeUpSpaceBefore => UiText.Pick(
        "Inventar voll – bitte Platz schaffen und dann fortsetzen.",
        "Inventory full. Free up space before resuming.",
        "Inventaire plein. Libérez de la place avant de reprendre.",
        "所持品がいっぱいです。空きを作って再開してください。");

    public static string ClosingCraftingLogToChangeJobs => UiText.Pick(
        "Schließe Rezeptbuch für Jobwechsel",
        "Closing crafting log to change jobs",
        "Fermeture du carnet pour changer de classe",
        "クラス変更のため製作手帳を閉じています");

    public static string SwitchToAutomaticSwitchingIsOff => UiText.Pick(
        "Falscher Job: {0} wird benötigt (automatischer Wechsel ist aus).",
        "Switch to {0}. Automatic switching is off.",
        "Passez à {0}. Changement automatique désactivé.",
        "{0}に変更してください。自動切替は無効です。");

    public static string NoGearSetFoundFor => UiText.Pick(
        "Kein Ausrüstungsset für {0} gefunden.",
        "No gear set found for {0}.",
        "Aucune tenue trouvée pour {0}.",
        "{0}のギアセットがありません。");

    public static string SwitchingTo => UiText.Pick(
        "Wechsle zu {0}",
        "Switching to {0}",
        "Passage à {0}",
        "{0}に変更中");

    public static string RequiresLevelCurrentLevel => UiText.Pick(
        "{0}: Stufe {1} benötigt (du hast {2}).",
        "{0} requires level {1}. Current level: {2}.",
        "{0} nécessite le niveau {1}. Niveau actuel : {2}.",
        "{0}にはレベル{1}が必要です（現在{2}）。");

    public static string SelectingMaterials => UiText.Pick(
        "Wähle Material",
        "Selecting materials",
        "Sélection des matériaux",
        "素材を選択中");

    public static string CheckingMaterials => UiText.Pick(
        "Prüfe Materialien",
        "Checking materials",
        "Vérification des matériaux",
        "素材を確認中");

    public static string InsufficientMaterials => UiText.Pick(
        "{0}: nicht genug Material",
        "{0} — insufficient materials",
        "{0} — matériaux insuffisants",
        "{0}：素材不足");

    public static string SolvingWithChargesAcrossItems => UiText.Pick(
        "Berechne Rotation für {0} (verteile {1} Ladungen auf {2} Stück)",
        "Solving {0} with {1} charges across {2} items",
        "Calcul pour {0} avec {1} charges sur {2} objets",
        "{0}の手順を計算中（{1}回分を{2}個に配分）");

    public static string RotationFor => UiText.Pick(
        "Rotation für {0}",
        "Rotation for {0}",
        "Rotation pour {0}",
        "{0}の製作手順");

    public static string Solving => UiText.Pick(
        "Berechne Rotation für {0}",
        "Solving {0}",
        "Calcul pour {0}",
        "{0}の手順を計算中");

    public static string StartingSynthesis => UiText.Pick(
        "Starte Synthese",
        "Starting synthesis",
        "Début de la synthèse",
        "製作開始中");

    public static string StartingCraftExecutor => UiText.Pick(
        "Starte {0} ({1}/{2})",
        "Starting {0} ({1}/{2})",
        "Début de {0} ({1}/{2})",
        "{0}を開始（{1}/{2}）");

    public static string ResumedAtStep => UiText.Pick(
        "Offene Synthese übernommen: {0}, Schritt {1}.",
        "Resumed {0} at step {1}.",
        "Reprise de {0} à l’étape {1}.",
        "{0}を工程{1}から再開しました。");

    public static string ContinuingCurrentSynthesis => UiText.Pick(
        "Mache mit der offenen Synthese weiter ({0}).",
        "Continuing current synthesis ({0}).",
        "Reprise de la synthèse en cours ({0}).",
        "製作中の{0}を続行します。");

    public static string Crafting => UiText.Pick(
        "Synthese läuft",
        "Crafting",
        "Synthèse en cours",
        "製作中");

    public static string GearRepaired => UiText.Pick(
        "Ausrüstung repariert ({0} %).",
        "Gear repaired ({0}%).",
        "Équipement réparé ({0} %).",
        "装備を修理しました（{0}%）。");

    public static string ClosingRepairWindow => UiText.Pick(
        "Schließe Reparaturfenster",
        "Closing repair window",
        "Fermeture des réparations",
        "修理画面を閉じています");

    public static string GearAtNoDarkMatterIn => UiText.Pick(
        "Ausrüstung bei {0} %, aber keine Dunkle Materie im Inventar.",
        "Gear at {0}%, no dark matter in inventory.",
        "Équipement à {0} %, aucune matière sombre en inventaire.",
        "装備耐久度{0}%。ダークマターがありません。");

    public static string CouldNotRepairGearAtCheck => UiText.Pick(
        "Ausrüstung bei {0} % konnte nicht selbst repariert werden (Stufe zu niedrig?).",
        "Could not repair gear at {0}%. Check your level.",
        "Réparation impossible à {0} %. Vérifiez votre niveau.",
        "装備（{0}%）を修理できません。レベルを確認してください。");

    public static string StoppedCraftExecutor => UiText.Pick(
        " Angehalten.",
        " Stopped.",
        " Arrêt.",
        " 停止しました。");

    public static string ContinuingWithoutRepair => UiText.Pick(
        " Es geht ohne Reparatur weiter.",
        " Continuing without repair.",
        " Poursuite sans réparation.",
        " 修理せず続行します。");

    public static string ClosingCraftingLogForRepairs => UiText.Pick(
        "Schließe Rezeptbuch für die Reparatur",
        "Closing crafting log for repairs",
        "Fermeture du carnet pour réparer",
        "修理のため製作手帳を閉じています");

    public static string WaitingForAResponseToThe => UiText.Pick(
        "Warte, bis der offene Dialog beantwortet ist",
        "Waiting for a response to the open dialog",
        "En attente d’une réponse à la fenêtre ouverte",
        "ダイアログの応答待ち");

    public static string RepairingGear => UiText.Pick(
        "Repariere Ausrüstung",
        "Repairing gear",
        "Réparation de l’équipement",
        "装備を修理中");

    public static string GearAtOpeningRepairs => UiText.Pick(
        "Ausrüstung bei {0} % – öffne Reparatur",
        "Gear at {0}%. Opening repairs",
        "Équipement à {0} %. Ouverture des réparations",
        "装備耐久度{0}%。修理画面を開きます");

    public static string CouldNotUse => UiText.Pick(
        "{0} konnte nicht benutzt werden.",
        "Could not use {0}.",
        "Impossible d’utiliser {0}.",
        "{0}を使用できません。");

    public static string IsMissingFromInventory => UiText.Pick(
        "{0} ist nicht im Inventar.",
        "{0} is missing from inventory.",
        "{0} est absent de l’inventaire.",
        "{0}を所持していません。");

    public static string MissingStoppedBecauseContinuingWithoutConsumables => UiText.Pick(
        "{0} fehlt – angehalten (Einstellung „Ohne Verbrauchsgüter weitermachen“ ist aus).",
        "Missing {0}. Stopped because continuing without consumables is off.",
        "{0} manque. Arrêt car la poursuite sans consommables est désactivée.",
        "{0}がありません。消耗品なしでの続行が無効のため停止しました。");

    public static string ClosingCraftingLogToUse => UiText.Pick(
        "Schließe Rezeptbuch, um {0} zu benutzen",
        "Closing crafting log to use {0}",
        "Fermeture du carnet pour utiliser {0}",
        "{0}の使用のため製作手帳を閉じています");

    public static string Using => UiText.Pick(
        "Benutze {0}.",
        "Using {0}.",
        "Utilisation de {0}.",
        "{0}を使用します。");

    public static string UsingCraftExecutor => UiText.Pick(
        "Benutze {0}",
        "Using {0}",
        "Utilisation de {0}",
        "{0}を使用中");

    public static string CouldNotOpenRecipeFor => UiText.Pick(
        "{0}: Rezept konnte nicht geöffnet werden.",
        "Could not open recipe for {0}.",
        "Impossible d’ouvrir la recette de {0}.",
        "{0}のレシピを開けません。");

    public static string OpeningRecipeFor => UiText.Pick(
        "Öffne Rezept {0}",
        "Opening recipe for {0}",
        "Ouverture de la recette de {0}",
        "{0}のレシピを開いています");

    public static string CannotOpenTheCosmicCraftingLog => UiText.Pick(
        "{0}: Cosmic-Rezeptbuch lässt sich nicht öffnen (Mission angenommen?).",
        "{0} — cannot open the cosmic crafting log. Did you accept the mission?",
        "{0} — carnet cosmique inaccessible. Mission acceptée ?",
        "{0}：コスモ製作手帳を開けません。ミッションを受注してください。");

    public static string OpeningCosmicCraftingLog => UiText.Pick(
        "Öffne Cosmic-Rezeptbuch",
        "Opening cosmic crafting log",
        "Ouverture du carnet cosmique",
        "コスモ製作手帳を開いています");

    public static string IsAbsentFromTheCurrentMission => UiText.Pick(
        "{0}: Rezept ist nicht im Cosmic-Rezeptbuch der aktuellen Mission.",
        "{0} is absent from the current mission’s crafting log.",
        "{0} ne figure pas dans le carnet de la mission en cours.",
        "現在のミッションの製作手帳に{0}がありません。");

    public static string Selecting => UiText.Pick(
        "Wähle {0}",
        "Selecting {0}",
        "Sélection de {0}",
        "{0}を選択中");

    public static string ComponentsQueued => UiText.Pick(
        "Vorprodukte eingeplant: ",
        "Components queued: ",
        "Composants prévus : ",
        "中間素材を追加： ");

    public static string Cancelled => UiText.Pick(
        "abgebrochen",
        "cancelled",
        "annulé",
        "キャンセル");

    public static string NoSolutionCraftExecutor => UiText.Pick(
        "Keine Lösung: {0}",
        "No solution — {0}",
        "Aucune solution — {0}",
        "解なし：{0}");

    public static string RotationStepsQualityS => UiText.Pick(
        "Rotation: {0} Schritte, Qualität {1}/{2}, {3:F1} s",
        "Rotation: {0} steps, quality {1}/{2}, {3:F1} s",
        "Rotation : {0} étapes, qualité {1}/{2}, {3:F1} s",
        "製作手順：{0}工程、品質{1}/{2}、{3:F1}秒");

    public static string YourStatsAllowUpToQuality => UiText.Pick(
        "Hinweis: Mit deinen Werten sind höchstens {0}/{1} Qualität ({2} %) möglich.",
        "Your stats allow up to {0}/{1} quality ({2}%).",
        "Qualité maximale possible : {0}/{1} ({2} %).",
        "現在の上限品質は{0}/{1}（{2}%）です。");

    public static string FailedToStartThreeTimesCheck => UiText.Pick(
        "{0}: Die Synthese ließ sich dreimal nicht starten (Mindestwerte des Rezepts erfüllt?).",
        "{0} failed to start three times. Check the recipe requirements.",
        "{0} n’a pas démarré après trois essais. Vérifiez les prérequis.",
        "{0}の開始に3回失敗しました。必要条件を確認してください。");

    public static string SynthesisDidNotStartRetrying => UiText.Pick(
        "Die Synthese hat nicht begonnen – neuer Versuch.",
        "Synthesis did not start. Retrying.",
        "La synthèse n’a pas démarré. Nouvel essai.",
        "製作を開始できませんでした。再試行します。");

    public static string RecipeMismatchInGameExpected => UiText.Pick(
        "Rezeptwerte weichen ab: Spiel {0}/{1}, berechnet {2}/{3}",
        "Recipe mismatch. In game {0}/{1}, expected {2}/{3}",
        "Écart de recette. En jeu {0}/{1}, calcul {2}/{3}",
        "レシピに差異。ゲーム内{0}/{1}、計算値{2}/{3}");

    public static string InitialQualityInGameExpected => UiText.Pick(
        "Startqualität im Spiel {0}, berechnet {1}.",
        "Initial quality in game {0}, expected {1}.",
        "Qualité initiale en jeu {0}, calcul {1}.",
        "初期品質：ゲーム内{0}、計算値{1}。");

    public static string Precomputing => UiText.Pick(
        "Vorab: Rotation für {0}",
        "Precomputing {0}",
        "Précalcul de {0}",
        "{0}を事前計算中");

    public static string PrecomputingTheNextOrder => UiText.Pick(
        "Rotation für den nächsten Auftrag ({0}) wird vorab berechnet.",
        "Precomputing the next order ({0}).",
        "Précalcul de la commande suivante ({0}).",
        "次の依頼（{0}）を事前計算中。");

    public static string PrecomputingCraftExecutor => UiText.Pick(
        "Vorabberechnung {0}: {1}",
        "Precomputing {0} — {1}",
        "Précalcul de {0} — {1}",
        "{0}の事前計算：{1}");

    public static string Done => UiText.Pick(
        "fertig",
        "done",
        "terminé",
        "完了");

    public static string SynthesisComplete => UiText.Pick(
        "Synthese beendet",
        "Synthesis complete",
        "Synthèse terminée",
        "製作完了");

    public static string NextAction => UiText.Pick(
        "Nächste Aktion ({0})",
        "Next action ({0})",
        "Action suivante ({0})",
        "次のアクション（{0}）");

    public static string GoodGrantsQualityWithThisTool => UiText.Pick(
        "\"Good\" gibt mit diesem Werkzeug {0} % Qualität (erwartet {1}, Spiel {2}).",
        "Good grants {0}% quality with this tool (expected {1}, actual {2}).",
        "Bon donne {0} % de qualité avec cet outil (prévu {1}, réel {2}).",
        "この道具の高品質時は{0}%（予測{1}、実測{2}）。");

    public static string ThisToolGivesQualityOnGood => UiText.Pick(
        "Dein Werkzeug gibt bei „Good“ {0} % Qualität. ",
        "This tool gives {0}% quality on Good. ",
        "Cet outil donne {0} % de qualité en état Bon. ",
        "この道具では高品質時に品質が{0}%になります。 ");

    public static string ToolDetectionWasResetToAuto => UiText.Pick(
        "„Prunk-/Kosmo-Werkzeug“ steht deshalb wieder auf „Automatisch“, ",
        "Tool detection was reset to Auto, ",
        "La détection de l’outil repasse en mode auto, ",
        "道具設定を自動に戻しました。 ");

    public static string FutureCalculationsWillUseThisValue => UiText.Pick(
        "ab jetzt wird damit gerechnet.",
        "future calculations will use this value.",
        "les prochains calculs utiliseront cette valeur.",
        "今後はこの値で計算します。");

    public static string NoFurtherActionPossibleFinishManually => UiText.Pick(
        "Keine weitere Aktion möglich ({0}). Bitte die Synthese von Hand beenden.",
        "No further action possible ({0}). Finish manually.",
        "Aucune action possible ({0}). Terminez manuellement.",
        "これ以上実行できません（{0}）。手動で完了してください。");

    public static string CannotUseFinishManually => UiText.Pick(
        "Aktion „{0}“ kann nicht ausgeführt werden. Bitte von Hand beenden.",
        "Cannot use “{0}”. Finish manually.",
        "Impossible d’utiliser « {0} ». Terminez manuellement.",
        "「{0}」を使えません。手動で完了してください。");

    public static string TheGameDidNotExecuteThe => UiText.Pick(
        "Das Spiel hat die Aktion nicht ausgeführt. Bitte von Hand beenden.",
        "The game did not execute the action. Finish manually.",
        "Action non exécutée par le jeu. Terminez manuellement.",
        "アクションが実行されませんでした。手動で完了してください。");

    public static string StateChangedExpectedGotRecalculating => UiText.Pick(
        "Zustand weicht ab: erwartet {0}, Spiel {1} – plane neu",
        "State changed. Expected {0}, got {1}. Recalculating",
        "État prévu {0}, réel {1}. Nouveau calcul",
        "状態が変化（予測{0}、実際{1}）。再計算中");

    public static string Quality => UiText.Pick(
        " · Qualität {0}/{1} ({2} %)",
        " · Quality {0}/{1} ({2}%)",
        " · Qualité {0}/{1} ({2} %)",
        " · 品質{0}/{1}（{2}%）");

    public static string Failed => UiText.Pick(
        "✗ {0} fehlgeschlagen.",
        "✗ {0} failed.",
        "✗ Échec de {0}.",
        "✗ {0}に失敗しました。");

    public static string FailedThreeTimesSkipped => UiText.Pick(
        "{0}: dreimal fehlgeschlagen, übersprungen.",
        "{0} failed three times. Skipped.",
        "{0} ignoré après trois échecs.",
        "{0}は3回失敗したためスキップしました。");

    public static string SkippedOrder => UiText.Pick(
        "Auftrag übersprungen: {0}",
        "Skipped order: {0}",
        "Commande ignorée : {0}",
        "依頼をスキップ：{0}");

    public static string HaltedAtPhase => UiText.Pick(
        "Angehalten in Phase {0}: {1}",
        "Halted at phase {0} — {1}",
        "Arrêt à la phase {0} — {1}",
        "フェーズ{0}で中断：{1}");

    public static string Halted => UiText.Pick(
        "Angehalten",
        "Halted",
        "Interrompu",
        "中断");

    // MacroGenerator

    public static string EchoMacroCompleteSe => UiText.Pick(
        "/echo Makro {0}/{1}: fertig <se.1>",
        "/echo Macro {0}/{1} complete <se.1>",
        "/echo Macro {0}/{1} terminée <se.1>",
        "/echo マクロ{0}/{1}完了 <se.1>");

    public static string EchoMacroCompleteNextMacroSe => UiText.Pick(
        "/echo Makro {0}/{1}: weiter mit Makro {2} <se.1>",
        "/echo Macro {0}/{1} complete. Next: macro {2} <se.1>",
        "/echo Macro {0}/{1} terminée. Suite : macro {2} <se.1>",
        "/echo マクロ{0}/{1}完了。次はマクロ{2} <se.1>");

    // RotationBatch

    public static string StartingRotationBatch => UiText.Pick(
        "Startet",
        "Starting",
        "Démarrage",
        "開始中");

    public static string BatchSolveStarted => UiText.Pick(
        "Rotationen für alle Rezepte: Start ({0}).",
        "Batch solve started ({0}).",
        "Calcul en série lancé ({0}).",
        "一括計算開始（{0}）。");

    public static string Jobs => UiText.Pick(
        "{0} Jobs",
        "{0} jobs",
        "{0} classes",
        "{0}クラス");

    public static string PausedWhileMeisterCraftCrafts => UiText.Pick(
        "Pausiert – MeisterCraft craftet gerade.",
        "Paused while MeisterCraft crafts.",
        "En pause pendant la synthèse.",
        "製作中のため一時停止。");

    public static string ReadingStatsFor => UiText.Pick(
        "Lese Werte von {0}",
        "Reading stats for {0}",
        "Lecture des valeurs de {0}",
        "{0}のステータスを取得中");

    public static string JobChangeFailed => UiText.Pick(
        "der Jobwechsel hat nicht geklappt",
        "job change failed",
        "échec du changement de classe",
        "クラス変更に失敗");

    public static string ClosingCraftingLogToSwitchJobs => UiText.Pick(
        "Schließe Rezeptbuch für den Jobwechsel",
        "Closing crafting log to switch jobs",
        "Fermeture du carnet pour changer de classe",
        "クラス変更のため製作手帳を閉じています");

    public static string NoGearSet => UiText.Pick(
        "kein Ausrüstungsset",
        "no gear set",
        "aucune tenue",
        "ギアセットなし");

    public static string BatchSolveRecipesFor => UiText.Pick(
        "Rotationen für alle Rezepte: {0} Rezepte für {1}.",
        "Batch solve: {0} recipes for {1}.",
        "Calcul en série : {0} recettes pour {1}.",
        "一括計算：{0}件（{1}）。");

    public static string ReturningTo => UiText.Pick(
        "Zurück zu {0}",
        "Returning to {0}",
        "Retour à {0}",
        "{0}に復帰");

    public static string BatchSolveFailed => UiText.Pick(
        "Rotationen für alle Rezepte: Fehler",
        "Batch solve failed",
        "Échec du calcul en série",
        "一括計算エラー");

    public static string SkippedRotationBatch => UiText.Pick(
        "{0} übersprungen: {1}.",
        "Skipped {0} ({1}).",
        "{0} ignoré ({1}).",
        "{0}をスキップ（{1}）。");

    public static string BatchSolveSkipped => UiText.Pick(
        "Rotationen für alle Rezepte: {0} übersprungen ({1}).",
        "Batch solve skipped {0} ({1}).",
        "Calcul en série : {0} ignoré ({1}).",
        "一括計算：{0}をスキップ（{1}）。");

    public static string DoneRotationBatch => UiText.Pick(
        "Fertig",
        "Done",
        "Terminé",
        "完了");

    public static string BatchSummary => UiText.Pick(
        " nach {0}: {1:N0} Rezepte – {2:N0} neu berechnet, {3:N0} schon gespeichert",
        " after {0}. {1:N0} recipes, {2:N0} new, {3:N0} cached",
        " en {0}. {1:N0} recettes, {2:N0} nouvelles, {3:N0} en cache",
        " 所要{0}、全{1:N0}件、新規{2:N0}件、保存済み{3:N0}件");

    public static string ImpossibleWithCurrentStats => UiText.Pick(
        ", {0:N0} mit deinen Werten nicht machbar.",
        ", {0:N0} impossible with current stats.",
        ", {0:N0} impossibles avec ces caractéristiques.",
        "、製作不可{0:N0}件。");

    public static string BatchSolve => UiText.Pick(
        "Rotationen für alle Rezepte: {0}",
        "Batch solve: {0}",
        "Calcul en série : {0}",
        "一括計算：{0}");

    public static string MeisterCraftBatchSolve => UiText.Pick(
        "[MeisterCraft] Rotationen für alle Rezepte: {0}",
        "[MeisterCraft] Batch solve: {0}",
        "[MeisterCraft] Calcul en série : {0}",
        "[MeisterCraft] 一括計算：{0}");

    public static string HMin => UiText.Pick(
        "{0} h {1:00} min",
        "{0} h {1:00} min",
        "{0} h {1:00} min",
        "{0}時間{1:00}分");

    public static string MinS => UiText.Pick(
        "{0} min {1:00} s",
        "{0} min {1:00} s",
        "{0} min {1:00} s",
        "{0}分{1:00}秒");

    public static string S => UiText.Pick(
        "{0} s",
        "{0} s",
        "{0} s",
        "{0}秒");

    public static string AllRecipes => UiText.Pick(
        "Alle Rezepte: {0} ({1}/{2})",
        "All recipes: {0} ({1}/{2})",
        "Toutes les recettes : {0} ({1}/{2})",
        "全レシピ：{0}（{1}/{2}）");

    public static string BatchSolveFailedFor => UiText.Pick(
        "Rotationen für alle Rezepte: {0} fehlgeschlagen",
        "Batch solve failed for {0}",
        "Échec du calcul en série pour {0}",
        "一括計算失敗：{0}");

    // SolverService

    public static string LoadedSavedRotations => UiText.Pick(
        "{0} gespeicherte Rotationen geladen.",
        "Loaded {0} saved rotations.",
        "{0} rotations chargées.",
        "保存済みの手順を{0}件読み込みました。");

    public static string CouldNotLoadRotations => UiText.Pick(
        "Gespeicherte Rotationen konnten nicht geladen werden: {0}",
        "Could not load rotations: {0}",
        "Chargement des rotations impossible : {0}",
        "手順の読込失敗：{0}");

    public static string CouldNotSaveRotations => UiText.Pick(
        "Rotationen konnten nicht gespeichert werden: {0}",
        "Could not save rotations: {0}",
        "Enregistrement des rotations impossible : {0}",
        "手順の保存失敗：{0}");

    public static string Rotation => UiText.Pick(
        "Rotation",
        "Rotation",
        "Rotation",
        "製作手順");

    public static string PrecomputationFailed => UiText.Pick(
        "Vorausberechnung fehlgeschlagen",
        "Precomputation failed",
        "Échec du précalcul",
        "事前計算失敗");

    public static string PreparingForSpecialConditions => UiText.Pick(
        "Vorbereitung für Sonderzustände",
        "Preparing for special conditions",
        "Préparation des états spéciaux",
        "特殊状態の準備中");

    public static string PreparationFailed => UiText.Pick(
        "Vorbereitung fehlgeschlagen",
        "Preparation failed",
        "Échec de la préparation",
        "準備失敗");

    public static string UsingBestSolutionFoundAfterS => UiText.Pick(
        "Entscheidung nach {0:F1} s mit der besten bisherigen Lösung beendet.",
        "Using best solution found after {0:F1} s.",
        "Meilleure solution trouvée après {0:F1} s.",
        "{0:F1}秒時点の最適解を使用。");

    public static string NoActionCanCompleteThisCraft => UiText.Pick(
        "Für diesen Zustand gibt es keine Aktion mehr, die den Craft abschließt.",
        "No action can complete this craft from the current state.",
        "Aucune action ne permet de terminer dans cet état.",
        "現在の状態から製作を完了できません。");

    // GameData

    public static string EXPBonus => UiText.Pick(
        "EXP-Bonus",
        "EXP bonus",
        "Bonus d’EXP",
        "経験値ボーナス");

    public static string SquadronManual => UiText.Pick(
        "Staffel-Handbuch",
        "Squadron manual",
        "Manuel d’escadron",
        "軍用マニュアル");

    public static string Craftsmanship => UiText.Pick(
        "Kunstfertigkeit",
        "Craftsmanship",
        "Habileté",
        "作業精度");

    public static string Control => UiText.Pick(
        "Kontrolle",
        "Control",
        "Contrôle",
        "加工精度");

    public static string CP => UiText.Pick(
        "CP",
        "CP",
        "PS",
        "CP");

    public static string Max => UiText.Pick(
        "{0} +{1}% (max {2})",
        "{0} +{1}% (max {2})",
        "{0} +{1} % (max. {2})",
        "{0} +{1}%（上限{2}）");

    public static string BelowTierRequired => UiText.Pick(
        "unter Punktestufe 1 (ab {0} %)",
        "Below tier 1 ({0}% required)",
        "Sous le palier 1 ({0} % requis)",
        "評価1未満（{0}%以上）");

    public static string ScoreTier => UiText.Pick(
        "Punktestufe {0}/3",
        "Score tier {0}/3",
        "Palier {0}/3",
        "評価{0}/3");

    public static string FullScore => UiText.Pick(
        " · volle Punktzahl",
        " · full score",
        " · score maximal",
        " · 満点");

    public static string FullScoreRequires => UiText.Pick(
        " · volle Punktzahl erst bei 100 %",
        " · full score requires 100%",
        " · maximum à 100 %",
        " · 満点には100%必要");

    public static string TierAt => UiText.Pick(
        " · Stufe {0} ab {1} % ({2})",
        " · tier {0} at {1}% ({2})",
        " · palier {0} à {1} % ({2})",
        " · 評価{0}は{1}%から（{2}）");

    // ConsumableManager

    public static string ActiveLeft => UiText.Pick(
        "aktiv, noch {0:mm\\:ss}",
        "active, {0:mm\\:ss} left",
        "actif, reste {0:mm\\:ss}",
        "有効、残り{0:mm\\:ss}");

    public static string Active => UiText.Pick(
        "aktiv",
        "active",
        "actif",
        "有効");

    public static string Inactive => UiText.Pick(
        "nicht aktiv",
        "inactive",
        "inactif",
        "無効");

    // PlayerStats

    public static string LvCraftsmanshipControlCP => UiText.Pick(
        "{0} Lv{1} · Kunstfertigkeit {2} · Kontrolle {3} · CP {4}",
        "{0} Lv. {1} · Craftsmanship {2} · Control {3} · CP {4}",
        "{0} niv. {1} · Habileté {2} · Contrôle {3} · PS {4}",
        "{0} Lv{1} · 作業精度{2} · 加工精度{3} · CP{4}");

    public static string Specialist => UiText.Pick(
        " · Spezialist",
        " · Specialist",
        " · Spécialiste",
        " · マイスター");

    public static string SplendorousCosmicTool => UiText.Pick(
        " · Prunk-/Kosmo-Werkzeug",
        " · Splendorous/Cosmic tool",
        " · Outil prodigieux/cosmique",
        " · モーエン／コスモツール");

    // ArtisanIpcBridge

    public static string InactiveArtisanIpcBridge => UiText.Pick(
        "inaktiv",
        "inactive",
        "inactif",
        "無効");

    public static string Off => UiText.Pick(
        "ausgeschaltet",
        "off",
        "désactivé",
        "オフ");

    public static string ArtisanActive => UiText.Pick(
        "Artisan ist geladen – ICE nutzt Artisan. Artisan deaktivieren, damit ICE MeisterCraft nutzt.",
        "Artisan is loaded. Disable it for ICE to use MeisterCraft.",
        "Artisan est actif. Désactivez-le pour qu’ICE utilise MeisterCraft.",
        "Artisanが有効です。ICEでMeisterCraftを使うにはArtisanを無効にしてください。");

    public static string IceConnectedStatus => UiText.Pick(
        "aktiv – ICE crafted über MeisterCraft",
        "Active — ICE uses MeisterCraft",
        "Actif — ICE utilise MeisterCraft",
        "有効：ICEはMeisterCraftを使用中");

    public static string ErrorDetail => UiText.Pick(
        "Fehler: {0}",
        "Error: {0}",
        "Erreur : {0}",
        "エラー：{0}");

    public static string CouldNotRegisterArtisanIPC => UiText.Pick(
        "Artisan-IPC konnte nicht registriert werden",
        "Could not register Artisan IPC",
        "Échec de l’enregistrement IPC Artisan",
        "Artisan IPCの登録に失敗");

    public static string IPCIsBusyPhaseCraftsLeft => UiText.Pick(
        "[IPC] IsBusy → {0} (Phase {1}, {2} Crafts offen)",
        "[IPC] IsBusy → {0} (phase {1}, {2} crafts left)",
        "[IPC] IsBusy → {0} (phase {1}, {2} synthèses restantes)",
        "[IPC] IsBusy → {0}（フェーズ{1}、残り{2}回）");

    public static string SetEnduranceStatusIgnored => UiText.Pick(
        "SetEnduranceStatus({0}) – ignoriert",
        "SetEnduranceStatus({0}) ignored",
        "SetEnduranceStatus({0}) ignoré",
        "SetEnduranceStatus({0})を無視");

    // IceWatchdog

    public static string ICEWatchdogStillAtAfterRestarts => UiText.Pick(
        "[ICE-Wächter] ICE hängt weiterhin in „{0}“ – {1} Neustarts haben nicht geholfen.",
        "[ICE watchdog] Still at {0} after {1} restarts.",
        "[Surveillance ICE] Toujours à {0} après {1} redémarrages.",
        "[ICE監視] {0}で停止中（再起動{1}回）。");

    public static string MeisterCraftICEIsStuckAtAfter => UiText.Pick(
        "[MeisterCraft] ICE hängt weiterhin in „{0}“, auch nach {1} Neustarts. Bitte in ICE nachsehen.",
        "[MeisterCraft] ICE is stuck at {0} after {1} restarts. Check ICE.",
        "[MeisterCraft] ICE bloqué à {0} après {1} redémarrages. Vérifiez ICE.",
        "[MeisterCraft] ICEが{0}で停止中（再起動{1}回）。ICEを確認してください。");

    public static string ICEWatchdogStuckForMinAt => UiText.Pick(
        "[ICE-Wächter] ICE hing {0:F1} min in „{1}“ – Neustart {2}/{3}.",
        "[ICE watchdog] Stuck for {0:F1} min at {1}. Restart {2}/{3}.",
        "[Surveillance ICE] Bloqué {0:F1} min à {1}. Redémarrage {2}/{3}.",
        "[ICE監視] {0:F1}分間{1}で停止。再起動{2}/{3}。");

    public static string MeisterCraftICEStuckForMinAt => UiText.Pick(
        "[MeisterCraft] ICE hing {0} min in „{1}“ – wird neu gestartet ({2}/{3}).",
        "[MeisterCraft] ICE stuck for {0} min at {1}. Restarting ({2}/{3}).",
        "[MeisterCraft] ICE bloqué {0} min à {1}. Redémarrage ({2}/{3}).",
        "[MeisterCraft] ICEが{0}分間{1}で停止。再起動（{2}/{3}）。");

    public static string ICEWatchdogICEFailed => UiText.Pick(
        "[ICE-Wächter] ICE.{0} ging nicht: {1}",
        "[ICE watchdog] ICE.{0} failed: {1}",
        "[Surveillance ICE] Échec de ICE.{0} : {1}",
        "[ICE監視] ICE.{0}失敗：{1}");

    // Plugin

    public static string CommandHelp => UiText.Pick(
        "Öffnet MeisterCraft. Unterbefehle: stop (anhalten), pause (nach diesem Craft pausieren), start (fortsetzen), clear (Warteschlange leeren), craft <Anzahl> (gewähltes Rezept aus dem Rezeptbuch craften), mission (aktive Cosmic-Mission abarbeiten), progress (Fortschrittsfenster), settings (Einstellungen).",
        "Open MeisterCraft. Use stop, pause, start, clear, craft <count> (selected recipe), mission (current mission), progress or settings.",
        "Ouvrir MeisterCraft. Commandes : stop, pause, start, clear, craft <nombre> (recette choisie), mission (mission active), progress ou settings.",
        "MeisterCraftを開きます。stop、pause、start、clear、craft <回数>（選択レシピ）、mission（受注中）、progress、settings が使えます。");

    public static string AliasFor => UiText.Pick(
        "Kurzform von {0}.",
        "Alias for {0}.",
        "Alias de {0}.",
        "{0}の短縮形。");

    public static string FailedToPreloadGameData => UiText.Pick(
        "Vorladen der Spieldaten fehlgeschlagen",
        "Failed to preload game data",
        "Échec du préchargement des données du jeu",
        "ゲームデータの事前読込失敗");

    public static string MeisterCraftSelectARecipeInThe => UiText.Pick(
        "[MeisterCraft] Kein Rezept im Rezeptbuch ausgewählt.",
        "[MeisterCraft] Select a recipe in the crafting log.",
        "[MeisterCraft] Sélectionnez une recette dans le carnet.",
        "[MeisterCraft] 製作手帳でレシピを選択してください。");

    public static string MeisterCraftNoActiveCosmicMission => UiText.Pick(
        "[MeisterCraft] Keine Cosmic-Mission aktiv.",
        "[MeisterCraft] No active cosmic mission.",
        "[MeisterCraft] Aucune mission cosmique en cours.",
        "[MeisterCraft] コスモミッション未受注。");

    public static string MeisterCraftUnknownCommandTryStopPause => UiText.Pick(
        "[MeisterCraft] Unbekannter Befehl „{0}“. Möglich: stop, pause, start, clear, craft <Anzahl>, mission, progress, settings.",
        "[MeisterCraft] Unknown command “{0}”. Try stop, pause, start, clear, craft <count>, mission, progress or settings.",
        "[MeisterCraft] Commande « {0} » inconnue. Utilisez stop, pause, start, clear, craft <nombre>, mission, progress ou settings.",
        "[MeisterCraft] 不明なコマンド「{0}」。stop、pause、start、clear、craft <回数>、mission、progress、settings が使えます。");

    // Banner

    public static string CraftingSolverMacrosCosmicExploration => UiText.Pick(
        "Crafting-Solver · Makros · Cosmic Exploration",
        "Crafting solver · Macros · Cosmic Exploration",
        "Optimisation · Macros · Exploration cosmique",
        "製作計算 · マクロ · コスモエクスプローラー");

    public static string OpenProgressWindow => UiText.Pick(
        "Fortschrittsfenster öffnen",
        "Open progress window",
        "Afficher la progression",
        "進捗を表示");

    public static string ExpandBanner => UiText.Pick(
        "Banner vergrößern",
        "Expand banner",
        "Développer la bannière",
        "バナーを展開");

    public static string CollapseBanner => UiText.Pick(
        "Banner verkleinern",
        "Collapse banner",
        "Réduire la bannière",
        "バナーを折りたたむ");

    // ConsumablesPanel

    public static string BeforeEachCraftMeisterCraftChecksYour => UiText.Pick(
        "Vor jedem Craft wird geprüft, ob die Buffs noch aktiv sind. Läuft ein Buff aus (oder hat er weniger Restzeit als eingestellt), wird das Rezeptbuch kurz geschlossen und das Food/der Pot automatisch erneut benutzt.",
        "Before each craft, MeisterCraft checks your buffs. It briefly closes the crafting log to refresh food or medicine when needed.",
        "Avant chaque synthèse, MeisterCraft vérifie vos effets et ferme brièvement le carnet pour renouveler un plat ou une potion si nécessaire.",
        "製作前に毎回バフを確認し、必要なら製作手帳を一時閉じて食事や薬を使い直します。");

    public static string FilterList => UiText.Pick(
        "Liste filtern",
        "Filter list",
        "Filtrer",
        "絞り込み");

    public static string Food => UiText.Pick(
        "Buff Food",
        "Food",
        "Plat",
        "食事");

    public static string Medicine => UiText.Pick(
        "Trank (Pot)",
        "Medicine",
        "Potion",
        "薬品");

    public static string ManualConsumablesPanel => UiText.Pick(
        "Handbuch",
        "Manual",
        "Manuel",
        "マニュアル");

    public static string RefreshBelowThisManySeconds => UiText.Pick(
        "Erneuern, wenn Restzeit unter (Sekunden)",
        "Refresh below this many seconds",
        "Renouveler sous ce seuil (s)",
        "更新する残り時間（秒）");

    public static string ContinueIfAConsumableIsMissing => UiText.Pick(
        "Weiter craften, wenn ein Verbrauchsgut fehlt",
        "Continue if a consumable is missing",
        "Continuer si un consommable manque",
        "消耗品がなくても続行");

    public static string ICEOverridesFoodAndMedicineFor => UiText.Pick(
        "ICE hat für {0} Rezept(e) eigene Food/Pot-Einstellungen gesetzt (haben Vorrang).",
        "ICE overrides food and medicine for {0} recipes.",
        "ICE impose les consommables de {0} recettes.",
        "{0}件のレシピでICEの食事・薬設定を優先します。");

    public static string None => UiText.Pick(
        "– keins –",
        "– none –",
        "– aucun –",
        "– なし –");

    public static string HqStock => UiText.Pick(
        "{0} (HQ) – {1} – Inventar: {2}##{3}hq",
        "{0} (HQ) – {1} – Inventory: {2}##{3}hq",
        "{0} (HQ) – {1} – Stock : {2}##{3}hq",
        "{0} (HQ) – {1} – 所持数：{2}##{3}hq");

    public static string ItemStock => UiText.Pick(
        "{0} – {1}{2} – Inventar: {3}##{4}",
        "{0} – {1}{2} – Inventory: {3}##{4}",
        "{0} – {1}{2} – Stock : {3}##{4}",
        "{0} – {1}{2} – 所持数：{3}##{4}");

    public static string Inventory => UiText.Pick(
        "Inventar: {0} · {1}",
        "Inventory: {0} · {1}",
        "Stock : {0} · {1}",
        "所持数：{0} · {1}");

    // MainWindow

    public static string Solver => UiText.Pick(
        "Solver",
        "Solver",
        "Solveur",
        "計算");

    public static string Queue => UiText.Pick(
        "Warteschlange",
        "Queue",
        "File",
        "キュー");

    public static string Cosmic => UiText.Pick(
        "Cosmic",
        "Cosmic",
        "Cosmique",
        "コスモ");

    public static string FoodPots => UiText.Pick(
        "Food & Pots",
        "Food & Pots",
        "Plats et potions",
        "食事・薬");

    public static string Settings => UiText.Pick(
        "Einstellungen",
        "Settings",
        "Réglages",
        "設定");

    public static string Running => UiText.Pick(
        "Läuft",
        "Running",
        "En cours",
        "実行中");

    public static string NotLoggedIn => UiText.Pick(
        "Nicht eingeloggt",
        "Not logged in",
        "Hors ligne",
        "未ログイン");

    public static string IsNotACrafter => UiText.Pick(
        "{0} – kein Handwerker",
        "{0} is not a crafter",
        "{0} n’est pas un artisan",
        "{0}はクラフターではありません");

    public static string ICEConnected => UiText.Pick(
        "ICE verbunden",
        "ICE connected",
        "ICE connecté",
        "ICE接続中");

    public static string ProgressWindow => UiText.Pick(
        "Fortschrittsfenster",
        "Progress window",
        "Progression",
        "進捗ウィンドウ");

    public static string DifferentJob => UiText.Pick(
        "Du bist {0} – die Werte gelten für deinen aktuellen Job, nicht für {1}. Wechsle den Job oder trage die Werte manuell ein.",
        "Using your current {0} stats, not {1}. Switch jobs or enter stats manually.",
        "Valeurs de {0} utilisées au lieu de {1}. Changez de classe ou saisissez les valeurs.",
        "現在の{0}の値を使用中です。{1}に変更するか手動で入力してください。");

    public static string FoodAndMedicineIncludedCraftsmanshipControl => UiText.Pick(
        "Mit Food/Pot gerechnet: +{0} Kunstfertigkeit, +{1} Kontrolle, +{2} CP.",
        "Food and medicine included: +{0} craftsmanship, +{1} control, +{2} CP.",
        "Plats et potions inclus : habileté +{0}, contrôle +{1}, PS +{2}.",
        "食事・薬込み：作業精度+{0}、加工精度+{1}、CP+{2}");

    public static string SearchRecipes => UiText.Pick(
        "Rezept suchen",
        "Search recipes",
        "Chercher une recette",
        "レシピ検索");

    public static string UseTheSelectedRecipeFromThe => UiText.Pick(
        "Im Rezeptbuch (auch Cosmic) gewähltes Rezept übernehmen",
        "Use the selected recipe from the normal or cosmic crafting log",
        "Utiliser la recette sélectionnée dans le carnet normal ou cosmique",
        "製作手帳またはコスモ製作手帳の選択レシピを使用");

    public static string IncludeFoodAndMedicine => UiText.Pick(
        "Food/Pot einrechnen##withCons",
        "Include food and medicine##withCons",
        "Inclure plats et potions##withCons",
        "食事と薬を含める##withCons");

    public static string IncludeConfiguredFoodAndMedicineIf => UiText.Pick(
        "Konfiguriertes Food und Pot werden in die Werte eingerechnet, solange der Buff nicht aktiv ist.",
        "Include configured food and medicine if their effects are not already active.",
        "Ajoute les effets configurés lorsqu’ils sont inactifs.",
        "効果がない場合、設定した食事・薬の効果を加算します。");

    public static string EnterStatsManually => UiText.Pick(
        "Werte manuell eintragen##manual",
        "Enter stats manually##manual",
        "Saisie manuelle##manual",
        "ステータスを手動入力##manual");

    public static string Level => UiText.Pick(
        "Stufe",
        "Level",
        "Niveau",
        "レベル");

    public static string SpecialistMspec => UiText.Pick(
        "Spezialist##mspec",
        "Specialist##mspec",
        "Spécialiste##mspec",
        "マイスター##mspec");

    public static string SplendorousCosmicToolMtool => UiText.Pick(
        "Prunk-/Kosmo-Werkzeug##mtool",
        "Splendorous/Cosmic tool##mtool",
        "Outil prodigieux/cosmique##mtool",
        "モーエン／コスモツール##mtool");

    public static string NoMatches => UiText.Pick(
        "Nichts gefunden",
        "No matches",
        "Aucun résultat",
        "該当なし");

    public static string Results => UiText.Pick(
        "{0}{1} Treffer",
        "{0}{1} results",
        "{0}{1} résultats",
        "{0}{1}件");

    public static string RecentRecipes => UiText.Pick(
        "Zuletzt gewählt",
        "Recent recipes",
        "Recettes récentes",
        "最近のレシピ");

    public static string Recipes => UiText.Pick(
        "Rezepte",
        "Recipes",
        "Recettes",
        "レシピ");

    public static string TypeAtLeastTwoCharactersOr => UiText.Pick(
        "Tippe mindestens zwei Buchstaben eines Gegenstands, z. B. „Tincture“ oder „Fruitcake“, oder übernimm das Rezept aus dem Rezeptbuch.",
        "Type at least two characters or select a recipe from the crafting log.",
        "Saisissez au moins deux caractères ou choisissez une recette dans le carnet.",
        "2文字以上入力するか、製作手帳からレシピを選択してください。");

    public static string LevelMainWindow => UiText.Pick(
        "{0} · Stufe {1}",
        "{0} · Level {1}",
        "{0} · Niveau {1}",
        "{0} · レベル{1}");

    public static string Expert => UiText.Pick(
        "Experte",
        "Expert",
        "Expert",
        "高難易度");

    public static string Collectable => UiText.Pick(
        "Sammelobjekt",
        "Collectable",
        "Objet de collection",
        "収集品");

    public static string SelectARecipeOnTheLeft => UiText.Pick(
        "Wähle links ein Rezept",
        "Select a recipe on the left",
        "Choisissez une recette à gauche",
        "左からレシピを選択");

    public static string FindTheHighestQualityRotationCopy => UiText.Pick(
        "MeisterCraft berechnet die Rotation mit der höchsten Qualität, erzeugt Makros und craftet auf Wunsch beliebig viele Stück automatisch.",
        "Find the highest quality rotation, copy macros or craft a batch automatically.",
        "Optimisez la qualité, copiez des macros ou lancez une série automatique.",
        "品質を最大化する手順を計算し、マクロのコピーや自動製作ができます。");

    public static string LevelMainWindowLabel => UiText.Pick(
        "Stufe {0}",
        "Level {0}",
        "Niveau {0}",
        "レベル{0}");

    public static string PerCraft => UiText.Pick(
        "{0} pro Craft",
        "{0} per craft",
        "{0} par synthèse",
        "1回で{0}個");

    public static string OfflineEnterStatsOnTheLeft => UiText.Pick(
        "Nicht eingeloggt – trage die Werte links manuell ein.",
        "Offline. Enter stats on the left.",
        "Hors ligne. Saisissez vos valeurs à gauche.",
        "未ログインです。左側でステータスを入力してください。");

    public static string Progress => UiText.Pick(
        "Fortschritt",
        "Progress",
        "Progression",
        "工数");

    public static string CompletionOnly => UiText.Pick(
        "nur Fertigstellung",
        "Completion only",
        "Progression seule",
        "完成優先");

    public static string QualityMainWindow => UiText.Pick(
        "Qualität",
        "Quality",
        "Qualité",
        "品質");

    public static string Durability => UiText.Pick(
        "Haltbarkeit",
        "Durability",
        "Solidité",
        "耐久");

    public static string SteadyHand => UiText.Pick(
        "Ruhige Hand",
        "Steady Hand",
        "Main sûre",
        "ステディハンド");

    public static string SolvingSolve => UiText.Pick(
        "Berechne##solve",
        "Solving…##solve",
        "Calcul…##solve",
        "計算中…##solve");

    public static string SolveRotation => UiText.Pick(
        "Rotation berechnen##solve",
        "Solve rotation##solve",
        "Calculer la rotation##solve",
        "手順を計算##solve");

    public static string ComponentsEarnNoPointsStellarSteady => UiText.Pick(
        "Vorprodukt: zählt nicht für die Punkte, daher ohne Ladungen der Stellaren Ruhigen Hand (sie bleiben für die Hauptstücke).",
        "Components earn no points. Stellar Steady Hand charges are reserved for the final items.",
        "Les composants ne rapportent rien. Les charges de Main sûre stellaire sont réservées aux objets finaux.",
        "中間素材は評価対象外のため、ステラステディハンドは納品物に温存します。");

    public static string ChargesAreSharedAcrossItemsOnly => UiText.Pick(
        "Die {0} Ladungen gelten für die ganze Mission ({1} Stück): Es werden nur so viele genutzt, wie für 100 % nötig sind.",
        "{0} charges are shared across {1} items. Only the charges needed for 100% are used.",
        "{0} charges pour {1} objets. Seul le nécessaire pour atteindre 100 % est utilisé.",
        "全{0}回分を{1}個に配分し、100%に必要な分だけ使用します。");

    public static string Error => UiText.Pick(
        "Fehler",
        "Error",
        "Erreur",
        "エラー");

    public static string QualityMainWindowLabel => UiText.Pick(
        "Qualität {0} / {1} · {2:F0} %",
        "Quality {0} / {1} · {2:F0}%",
        "Qualité {0} / {1} · {2:F0} %",
        "品質 {0} / {1} · {2:F0}%");

    public static string CosmicMainWindow => UiText.Pick(
        "Cosmic: {0}",
        "Cosmic: {0}",
        "Cosmique : {0}",
        "コスモ：{0}");

    public static string CompletionProgress => UiText.Pick(
        "Fertigstellung · Fortschritt {0}/{1}",
        "Completion · Progress {0}/{1}",
        "Achèvement · Progression {0}/{1}",
        "完成 · 工数{0}/{1}");

    public static string Steps => UiText.Pick(
        "Schritte",
        "Steps",
        "Étapes",
        "工程");

    public static string Duration => UiText.Pick(
        "Dauer",
        "Duration",
        "Durée",
        "所要時間");

    public static string CPLeft => UiText.Pick(
        "CP übrig",
        "CP left",
        "PS restants",
        "残りCP");

    public static string DurabilityLeft => UiText.Pick(
        "Haltbarkeit übrig",
        "Durability left",
        "Solidité restante",
        "残り耐久");

    public static string SolvedInS => UiText.Pick(
        "berechnet in {0:F1} s",
        "Solved in {0:F1} s",
        "Calcul en {0:F1} s",
        "計算時間{0:F1}秒");

    public static string FromCache => UiText.Pick(
        "aus dem Speicher",
        "From cache",
        "En cache",
        "保存済み");

    public static string Actions => UiText.Pick(
        "Aktionen",
        "Actions",
        "Actions",
        "アクション");

    public static string Macros => UiText.Pick(
        "Makros ({0})",
        "Macros ({0})",
        "Macros ({0})",
        "マクロ（{0}）");

    public static string CopyMacro => UiText.Pick(
        "Makro {0} kopieren##macro{1}",
        "Copy macro {0}##macro{1}",
        "Copier la macro {0}##macro{1}",
        "マクロ{0}をコピー##macro{1}");

    public static string Lines => UiText.Pick(
        "{0} Zeilen",
        "{0} lines",
        "{0} lignes",
        "{0}行");

    public static string MacroCopied => UiText.Pick(
        "Makro {0} kopiert!",
        "Macro {0} copied!",
        "Macro {0} copiée !",
        "マクロ{0}をコピーしました！");

    public static string ShowMacroText => UiText.Pick(
        "Makrotext anzeigen##showMacro",
        "Show macro text##showMacro",
        "Afficher le texte##showMacro",
        "マクロを表示##showMacro");

    public static string Order => UiText.Pick(
        "Auftrag",
        "Order",
        "Commande",
        "依頼");

    public static string MeisterCraftHandlesGearSetsBuffsRepairs => UiText.Pick(
        "Job, Food/Pots, Reparatur, Vorprodukte und Rotation werden automatisch erledigt – auch für große Mengen.",
        "MeisterCraft handles gear sets, buffs, repairs, components and rotations for the entire order.",
        "MeisterCraft gère les tenues, effets, réparations, composants et rotations de toute la commande.",
        "全工程のギアセット、食事・薬、修理、中間素材、製作手順を自動管理します。");

    public static string Items => UiText.Pick(
        "Stück",
        "Items",
        "Objets",
        "個数");

    public static string Crafts => UiText.Pick(
        "Crafts",
        "Crafts",
        "Synthèses",
        "製作回数");

    public static string MaxOrdermax => UiText.Pick(
        "Max##orderMax",
        "Max##orderMax",
        "Max##orderMax",
        "最大##orderMax");

    public static string MaximumCraftsWithYourInventoryIncluding => UiText.Pick(
        "So viel, wie das Material im Inventar hergibt (fehlende Vorprodukte werden mitgerechnet).",
        "Maximum crafts with your inventory, including components you can make.",
        "Maximum possible avec votre stock et les composants à fabriquer.",
        "製作可能な中間素材を含めた最大製作回数。");

    public static string CraftsItemsPerCraft => UiText.Pick(
        "= {0} Crafts, ergibt {1} Stück ({2} pro Craft)",
        "= {0} crafts, {1} items ({2} per craft)",
        "= {0} synthèses, {1} objets ({2} par synthèse)",
        "= {0}回、合計{1}個（1回{2}個）");

    public static string CraftsMainWindow => UiText.Pick(
        "= {0} Crafts",
        "= {0} crafts",
        "= {0} synthèses",
        "= {0}回");

    public static string InventoryMainWindow => UiText.Pick(
        " · im Inventar: {0}",
        " · Inventory: {0}",
        " · Stock : {0}",
        " · 所持数：{0}");

    public static string AboutForCrafts => UiText.Pick(
        "Dauer ca. {0} für {1} Crafts",
        "About {0} for {1} crafts",
        "Environ {0} pour {1} synthèses",
        "約{0}（{1}回）");

    public static string IncludingComponents => UiText.Pick(
        " (mit Vorprodukten)",
        " (including components)",
        " (composants inclus)",
        " （中間素材を含む）");

    public static string SolveTheRotationForATime => UiText.Pick(
        "Dauer: erscheint, sobald die Rotation berechnet ist",
        "Solve the rotation for a time estimate",
        "Calculez la rotation pour estimer la durée",
        "手順計算後に所要時間を表示");

    public static string EstimatedFromActionTimesTheProgress => UiText.Pick(
        "Geschätzt aus der Rotation (Aktionen und ihre Dauer im Spiel). Während des Craftens zählt das\nFortschrittsfenster diese Zeit rückwärts und gleicht sie mit jedem Craft an die echte Dauer an.",
        "Estimated from action times. The progress window updates the estimate after each craft.",
        "Estimation basée sur les actions et ajustée après chaque synthèse.",
        "アクション時間から予測し、製作ごとに実測値で残り時間を補正します。");

    public static string MaterialsReady => UiText.Pick(
        "Material vollständig",
        "Materials ready",
        "Matériaux disponibles",
        "素材あり");

    public static string MissingMaterials => UiText.Pick(
        "Fehlende Materialien: {0}",
        "Missing materials: {0}",
        "Matériaux manquants : {0}",
        "不足素材：{0}種類");

    public static string ComponentCrafts => UiText.Pick(
        "{0} Vorprodukt-Crafts",
        "Component crafts: {0}",
        "Synthèses de composants : {0}",
        "中間素材の製作：{0}回");

    public static string ShowMaterials => UiText.Pick(
        "Materialliste anzeigen##showMat",
        "Show materials##showMat",
        "Afficher les matériaux##showMat",
        "素材一覧を表示##showMat");

    public static string Craft => UiText.Pick(
        "{0}× craften##orderGo",
        "Craft ×{0}##orderGo",
        "Fabriquer ×{0}##orderGo",
        "{0}回製作##orderGo");

    public static string AddToQueue => UiText.Pick(
        "Nur einreihen##orderQueue",
        "Add to queue##orderQueue",
        "Mettre en file##orderQueue",
        "キューに追加##orderQueue");

    public static string SomeMaterialsAreMissingCraftingWill => UiText.Pick(
        "Es fehlen Materialien: Gecraftet wird, solange sie reichen.",
        "Some materials are missing. Crafting will stop when they run out.",
        "Matériaux insuffisants. La fabrication s’arrêtera à épuisement du stock.",
        "素材が不足しています。素材が尽きるまで製作します。");

    public static string Material => UiText.Pick(
        "Material",
        "Material",
        "Matériau",
        "素材");

    public static string Needed => UiText.Pick(
        "Benötigt",
        "Needed",
        "Requis",
        "必要");

    public static string InStock => UiText.Pick(
        "Vorhanden",
        "In stock",
        "Stock",
        "所持");

    public static string Status => UiText.Pick(
        "Status",
        "Status",
        "État",
        "状態");

    public static string CraftMainWindow => UiText.Pick(
        "wird gecraftet ({0}×)",
        "Craft ×{0}",
        "Fabriquer ×{0}",
        "{0}回製作");

    public static string Missing => UiText.Pick(
        "fehlt {0}",
        "Missing {0}",
        "Manque {0}",
        "{0}個不足");

    public static string OK => UiText.Pick(
        "ok",
        "OK",
        "OK",
        "充足");

    public static string Stop => UiText.Pick(
        "Anhalten##qstop",
        "Stop##qstop",
        "Arrêter##qstop",
        "停止##qstop");

    public static string PauseAfterThisCraft => UiText.Pick(
        "Nach diesem Craft pausieren##qpause",
        "Pause after this craft##qpause",
        "Pause après cette synthèse##qpause",
        "今回の製作後に一時停止##qpause");

    public static string Start => UiText.Pick(
        "Starten##qstart",
        "Start##qstart",
        "Démarrer##qstart",
        "開始##qstart");

    public static string Clear => UiText.Pick(
        "Leeren##qclear",
        "Clear##qclear",
        "Vider##qclear",
        "クリア##qclear");

    public static string ProgressWindowQprog => UiText.Pick(
        "Fortschrittsfenster##qprog",
        "Progress window##qprog",
        "Progression##qprog",
        "進捗ウィンドウ##qprog");

    public static string CraftingMainWindow => UiText.Pick(
        "Aktueller Craft: {0}",
        "Crafting {0}",
        "Synthèse de {0}",
        "製作中：{0}");

    public static string NextSteps => UiText.Pick(
        "Nächste Schritte:",
        "Next steps",
        "Étapes suivantes",
        "次の工程");

    public static string Orders => UiText.Pick(
        "Aufträge",
        "Orders",
        "Commandes",
        "依頼");

    public static string OrdersCraftsLeft => UiText.Pick(
        "Aufträge · {0} Crafts offen",
        "Orders · {0} crafts left",
        "Commandes · {0} synthèses restantes",
        "依頼 · 残り{0}回");

    public static string QueueEmpty => UiText.Pick(
        "Die Warteschlange ist leer",
        "Queue empty",
        "File vide",
        "キューは空です");

    public static string AddRecipesFromTheSolverOr => UiText.Pick(
        "Rezepte im Solver oder Missionen unter „Cosmic“ hinzufügen. ICE kann Aufträge auch selbst einreihen.",
        "Add recipes from the Solver or missions from Cosmic. ICE can also queue orders.",
        "Ajoutez des recettes du solveur ou des missions cosmiques. ICE peut aussi ajouter des commandes.",
        "計算画面またはコスモから追加してください。ICEからも追加できます。");

    public static string FailedMainWindow => UiText.Pick(
        " · {0}× fehlgeschlagen",
        " · {0} failed",
        " · {0} échecs",
        " · 失敗{0}回");

    public static string RemoveFromQueue => UiText.Pick(
        "Aus der Warteschlange entfernen",
        "Remove from queue",
        "Retirer de la file",
        "キューから削除");

    public static string ActiveMission => UiText.Pick(
        "Aktive Mission: {0}",
        "Active mission: {0}",
        "Mission en cours : {0}",
        "受注中：{0}");

    public static string Critical => UiText.Pick(
        "Kritisch",
        "Critical",
        "Critique",
        "緊急");

    public static string SteadyHandMainWindow => UiText.Pick(
        "Ruhige Hand {0}/{1}",
        "Steady Hand {0}/{1}",
        "Main sûre {0}/{1}",
        "ステディハンド{0}/{1}");

    public static string CraftMissionItems => UiText.Pick(
        "Mission abarbeiten##activeGo",
        "Craft mission items##activeGo",
        "Fabriquer les objets##activeGo",
        "ミッションを製作##activeGo");

    public static string CraftAllMissionRecipesInOrder => UiText.Pick(
        "Craftet alle Rezepte der Mission in der richtigen Reihenfolge (Vorprodukte zuerst) mit 100 % Qualität.",
        "Craft all mission recipes in order, starting with components and aiming for full quality.",
        "Fabrique toutes les recettes dans l’ordre, composants d’abord, en visant la qualité maximale.",
        "中間素材から順番に、最高品質を目指して全レシピを製作します。");

    public static string NoActiveMission => UiText.Pick(
        "Keine Mission aktiv",
        "No active mission",
        "Aucune mission en cours",
        "未受注");

    public static string AcceptACosmicMissionYourselfOr => UiText.Pick(
        "Nimm eine Cosmic-Mission an (oder lass ICE das tun). Hier erscheint dann alles, was sie braucht.",
        "Accept a cosmic mission yourself or through ICE to see what it needs.",
        "Acceptez une mission cosmique vous-même ou via ICE pour afficher les besoins.",
        "手動またはICEでミッションを受注すると必要な品が表示されます。");

    public static string ICEUsesMeisterCraftForCrafting => UiText.Pick(
        "ICE nutzt MeisterCraft zum Craften.",
        "ICE uses MeisterCraft for crafting.",
        "ICE utilise MeisterCraft pour la synthèse.",
        "ICEはMeisterCraftで製作します。");

    public static string Missions => UiText.Pick(
        "Missionen",
        "Missions",
        "Missions",
        "ミッション");

    public static string CurrentJobOnly => UiText.Pick(
        "Nur aktueller Job##onlyJob",
        "Current job only##onlyJob",
        "Classe actuelle##onlyJob",
        "現在のクラスのみ##onlyJob");

    public static string SearchMissionsOrItems => UiText.Pick(
        "Mission oder Gegenstand suchen",
        "Search missions or items",
        "Chercher une mission ou un objet",
        "ミッション・アイテム検索");

    public static string NoMatchingMissions => UiText.Pick(
        "Keine Missionen für diese Auswahl.",
        "No matching missions.",
        "Aucune mission correspondante.",
        "該当するミッションがありません。");

    public static string SteadyHandMainWindowLabel => UiText.Pick(
        "Ruhige Hand ×{0}",
        "Steady Hand ×{0}",
        "Main sûre ×{0}",
        "ステディハンド×{0}");

    public static string DoneMainWindow => UiText.Pick(
        "erledigt",
        "Done",
        "Terminé",
        "完了");

    public static string CraftNow => UiText.Pick(
        "Jetzt craften##go",
        "Craft now##go",
        "Fabriquer##go",
        "今すぐ製作##go");

    public static string QueueQueue => UiText.Pick(
        "Einreihen##queue",
        "Queue##queue",
        "Ajouter##queue",
        "キューに追加##queue");

    public static string OpenInSolver => UiText.Pick(
        "Im Solver##solver",
        "Open in solver##solver",
        "Voir dans le solveur##solver",
        "計算画面へ##solver");

    public static string ComponentMainWindow => UiText.Pick(
        "Vorprodukt: {0}",
        "Component: {0}",
        "Composant : {0}",
        "中間素材：{0}");

    public static string Tiers => UiText.Pick(
        "Stufen {0} / {1} / {2} %",
        "Tiers {0} / {1} / {2}%",
        "Paliers {0} / {1} / {2} %",
        "評価基準 {0} / {1} / {2}%");

    public static string InStockMainWindow => UiText.Pick(
        "im Inventar: {0}",
        "In stock: {0}",
        "Stock : {0}",
        "所持数：{0}");

    public static string GeneratingMacros => UiText.Pick(
        "Berechne Makros##mm",
        "Generating macros…##mm",
        "Création…##mm",
        "マクロ作成中…##mm");

    public static string GenerateMacros => UiText.Pick(
        "Makros erzeugen##mm",
        "Generate macros##mm",
        "Créer les macros##mm",
        "マクロ作成##mm");

    public static string GenerateMacrosForEachComponentAnd => UiText.Pick(
        "Berechnet für jeden Craft der Mission (Vorprodukte und jedes Hauptstück) die Rotation mit deinen Werten\nund erzeugt die Ingame-Makros. Ladungen der Stellaren Ruhigen Hand werden auf die Stücke verteilt.",
        "Generate macros for each component and final item using your stats. Stellar Steady Hand charges are shared across items.",
        "Crée des macros selon vos valeurs pour chaque composant et objet final. Les charges de Main sûre stellaire sont réparties entre les objets.",
        "ステータスに合わせて中間素材と納品物のマクロを作成し、ステラステディハンドを各製作に配分します。");

    public static string NotLoggedInMainWindow => UiText.Pick(
        "Nicht eingeloggt.",
        "Not logged in.",
        "Hors ligne.",
        "未ログインです。");

    public static string MacrosFor => UiText.Pick(
        "Makros für {0}",
        "Macros for {0}",
        "Macros pour {0}",
        "{0}のマクロ");

    public static string MissionItem => UiText.Pick(
        "{0} – Stück {1}",
        "{0} – item {1}",
        "{0} – objet {1}",
        "{0} – {1}個目");

    public static string MissionRange => UiText.Pick(
        "{0} – Stück {1}–{2}",
        "{0} – items {1}–{2}",
        "{0} – objets {1} à {2}",
        "{0} – {1}～{2}個目");

    public static string StepsMainWindow => UiText.Pick(
        "{0} Schritte",
        "{0} steps",
        "{0} étapes",
        "{0}工程");

    public static string Macro => UiText.Pick(
        "Makro {0}/{1}##{2}",
        "Macro {0}/{1}##{2}",
        "Macro {0}/{1}##{2}",
        "マクロ{0}/{1}##{2}");

    public static string Copied => UiText.Pick(
        "kopiert!",
        "Copied!",
        "Copié !",
        "コピー完了！");

    public static string FoodMedicineAndManuals => UiText.Pick(
        "Food, Pots und Handbücher",
        "Food, medicine and manuals",
        "Plats, potions et manuels",
        "食事・薬・マニュアル");

    public static string BeforeEachCraftBuffsAreRefreshed => UiText.Pick(
        "Vor jedem Craft wird geprüft, ob der Buff noch aktiv ist und genug Restzeit hat. Wenn nicht, wird er automatisch erneuert.",
        "Before each craft, buffs are refreshed if missing or about to expire.",
        "Les effets absents ou proches de l’expiration sont renouvelés avant chaque synthèse.",
        "製作前に効果がない場合や残り時間が短い場合、自動で更新します。");

    // ProgressWindow

    public static string ProgressTitle => UiText.Pick(
        "MeisterCraft – Fortschritt###MeisterCraftProgress",
        "MeisterCraft – Progress###MeisterCraftProgress",
        "MeisterCraft – Progression###MeisterCraftProgress",
        "MeisterCraft – 進捗###MeisterCraftProgress");

    public static string ComponentProgressWindow => UiText.Pick(
        "{0} · Vorprodukt",
        "{0} · Component",
        "{0} · Composant",
        "{0} · 中間素材");

    public static string ComponentFor => UiText.Pick(
        "Vorprodukt für {0}",
        "Component for {0}",
        "Composant de {0}",
        "{0}の中間素材");

    public static string PauseAfterThisCraftProgressWindow => UiText.Pick(
        "Nach diesem Craft pausieren",
        "Pause after this craft",
        "Pause après cette synthèse",
        "今回の製作後に一時停止");

    public static string StopNow => UiText.Pick(
        "Sofort anhalten",
        "Stop now",
        "Arrêter immédiatement",
        "今すぐ停止");

    public static string Resume => UiText.Pick(
        "Fortsetzen",
        "Resume",
        "Reprendre",
        "再開");

    public static string ClearQueue => UiText.Pick(
        "Warteschlange leeren",
        "Clear queue",
        "Vider la file",
        "キューをクリア");

    public static string OpenMeisterCraft => UiText.Pick(
        "MeisterCraft-Hauptfenster öffnen",
        "Open MeisterCraft",
        "Ouvrir MeisterCraft",
        "MeisterCraftを開く");

    public static string CraftsProgressWindow => UiText.Pick(
        "{0} / {1} Crafts · {2} %",
        "{0} / {1} crafts · {2}%",
        "{0} / {1} synthèses · {2} %",
        "{0} / {1}回 · {2}%");

    public static string ItemsCrafted => UiText.Pick(
        "{0} Stück hergestellt\n",
        "{0} items crafted\n",
        "{0} objets fabriqués\n",
        "{0}個製作\n");

    public static string AtTargetQuality => UiText.Pick(
        "{0}× Zielqualität",
        "{0} at target quality",
        "{0} à la qualité cible",
        "目標品質達成{0}回");

    public static string FailedProgressWindow => UiText.Pick(
        "\n{0}× fehlgeschlagen",
        "\n{0} failed",
        "\n{0} échecs",
        "\n失敗{0}回");

    public static string TotalCraftsOrdersLeft => UiText.Pick(
        "Gesamt {0} / {1} Crafts · {2} Aufträge offen",
        "Total {0} / {1} crafts · {2} orders left",
        "Total {0} / {1} synthèses · {2} commandes restantes",
        "合計{0} / {1}回 · 残り{2}件");

    public static string ProgressProgressWindow => UiText.Pick(
        "Fortschritt {0} / {1}",
        "Progress {0} / {1}",
        "Progression {0} / {1}",
        "工数 {0} / {1}");

    public static string QualityProgressWindow => UiText.Pick(
        "Qualität {0} / {1} · {2} %",
        "Quality {0} / {1} · {2}%",
        "Qualité {0} / {1} · {2} %",
        "品質 {0} / {1} · {2}%");

    public static string DurabilityProgressWindow => UiText.Pick(
        "Haltbarkeit {0}/{1}",
        "Durability {0}/{1}",
        "Solidité {0}/{1}",
        "耐久 {0}/{1}");

    public static string CPProgressWindow => UiText.Pick(
        "CP {0}/{1}",
        "CP {0}/{1}",
        "PS {0}/{1}",
        "CP {0}/{1}");

    public static string DragToMove => UiText.Pick(
        "Ziehen zum Verschieben",
        "Drag to move",
        "Glisser pour déplacer",
        "ドラッグで移動");

    public static string TimeLeft => UiText.Pick(
        "Restzeit",
        "Time left",
        "Temps restant",
        "残り時間");

    public static string TimeLeftPaused => UiText.Pick(
        "Restzeit (pausiert)",
        "Time left (paused)",
        "Temps restant (pause)",
        "残り時間（一時停止）");

    public static string FinishAround => UiText.Pick(
        "fertig ca. {0:HH:mm}",
        "Finish around {0:HH:mm}",
        "Fin vers {0:HH:mm}",
        "{0:HH:mm}頃に完了");

    public static string AllCraftsIncludingComponents => UiText.Pick(
        "Für alle {0} Crafts des Auftrags (Vorprodukte eingerechnet).\n",
        "All {0} crafts, including components.\n",
        "Les {0} synthèses, composants inclus.\n",
        "中間素材を含む全{0}回。\n");

    public static string AboutPerCraftBasedOnThe => UiText.Pick(
        "Geschätzt aus der Rotation, ca. {0} pro Craft;\ngleicht sich mit jedem fertigen Craft an die echte Dauer an.",
        "About {0} per craft based on the rotation. Updated after each craft.",
        "Environ {0} par synthèse selon la rotation. Ajusté après chaque synthèse.",
        "手順に基づく予測は1回約{0}。製作ごとに補正します。");

    public static string CraftsEach => UiText.Pick(
        "{0} Crafts · ca. {1} pro Craft",
        "{0} crafts · ~{1} each",
        "{0} synthèses · ~{1} chacune",
        "{0}回 · 1回約{1}");

    public static string Elapsed => UiText.Pick(
        " · läuft seit {0}",
        " · elapsed {0}",
        " · écoulé {0}",
        " · 経過{0}");

    public static string UpNext => UiText.Pick(
        "Als Nächstes: ",
        "Up next ",
        "À suivre ",
        "次の製作 ");

    public static string FoodProgressWindow => UiText.Pick(
        "Food",
        "Food",
        "Plat",
        "食事");

    public static string MedicineProgressWindow => UiText.Pick(
        "Pot",
        "Medicine",
        "Potion",
        "薬");

    public static string LowestGearConditionDarkMatterFree => UiText.Pick(
        "Zustand der Ausrüstung (schlechtestes Teil)\nDunkle Materie: {0} · Freie Inventarplätze: {1}",
        "Lowest gear condition. Dark matter: {0} · Free slots: {1}",
        "État minimal de l’équipement. Matière sombre : {0} · Places libres : {1}",
        "最低装備耐久度。ダークマター：{0} · 空き：{1}");

    public static string AvgQualityAtTarget => UiText.Pick(
        "Ø Qualität · {0}× Zielqualität",
        "Avg. quality · {0} at target",
        "Qualité moy. · {0} à l’objectif",
        "平均品質 · 目標達成{0}回");

    public static string InactiveWillUseBeforeTheNext => UiText.Pick(
        "{0}: nicht aktiv, wird vor dem nächsten Craft benutzt",
        "{0} inactive. Will use before the next craft.",
        "{0} inactif. Utilisation avant la prochaine synthèse.",
        "{0}は無効。次の製作前に使用します。");

    public static string Left => UiText.Pick(
        "{0}: Restzeit {1}",
        "{0} · {1} left",
        "{0} · reste {1}",
        "{0} · 残り{1}");

    public static string NoOrders => UiText.Pick(
        "Keine Aufträge",
        "No orders",
        "Aucune commande",
        "依頼なし");

    public static string DoneProgressWindow => UiText.Pick(
        "Fertig!",
        "Done!",
        "Terminé !",
        "完了！");

    public static string Close => UiText.Pick(
        "Schließen",
        "Close",
        "Fermer",
        "閉じる");

    public static string StartAnOrderFromTheCrafting => UiText.Pick(
        "Starte einen Auftrag über die Leiste am Rezeptbuch oder im Hauptfenster.",
        "Start an order from the crafting log panel or the main window.",
        "Lancez une commande depuis le carnet ou la fenêtre principale.",
        "製作手帳の横のパネルまたはメイン画面から開始してください。");

    public static string CraftsIn => UiText.Pick(
        "{0} Crafts in {1}",
        "{0} crafts in {1}",
        "{0} synthèses en {1}",
        "{0}回製作（{1}）");

    public static string AvgPerCraft => UiText.Pick(
        "Ø {0} pro Craft",
        "Avg. {0} per craft",
        "Moy. {0} par synthèse",
        "平均{0}／回");

    public static string Avg => UiText.Pick(
        " · Ø {0:F0} %",
        " · Avg. {0:F0}%",
        " · Moy. {0:F0} %",
        " · 平均{0:F0}%");

    public static string FailedProgressWindowLabel => UiText.Pick(
        "{0}× fehlgeschlagen",
        "{0} failed",
        "{0} échecs",
        "失敗{0}回");

    public static string SkippedLast => UiText.Pick(
        "{0} übersprungen, zuletzt: {1}",
        "{0} skipped, last: {1}",
        "{0} ignorées, dernière : {1}",
        "{0}件スキップ、直近：{1}");

    public static string Normal => UiText.Pick(
        "Normal",
        "Normal",
        "Normal",
        "通常");

    public static string Good => UiText.Pick(
        "Gut",
        "Good",
        "Bon",
        "高品質");

    public static string Excellent => UiText.Pick(
        "Exzellent",
        "Excellent",
        "Excellent",
        "最高品質");

    public static string Poor => UiText.Pick(
        "Schlecht",
        "Poor",
        "Mauvais",
        "低品質");

    public static string Centered => UiText.Pick(
        "Konzentriert",
        "Centered",
        "Centré",
        "安定");

    public static string Sturdy => UiText.Pick(
        "Robust",
        "Sturdy",
        "Solide",
        "頑丈");

    public static string Pliant => UiText.Pick(
        "Effizient",
        "Pliant",
        "Économe",
        "高能率");

    public static string Malleable => UiText.Pick(
        "Formbar",
        "Malleable",
        "Malléable",
        "高進捗");

    public static string Primed => UiText.Pick(
        "Vorbereitet",
        "Primed",
        "Préparé",
        "長持続");

    public static string GoodOmen => UiText.Pick(
        "Gutes Omen",
        "Good Omen",
        "Bon présage",
        "良兆候");

    public static string Robust => UiText.Pick(
        "Widerstandsfähig",
        "Robust",
        "Robuste",
        "超頑丈");

    // RecipeLogOverlay

    public static string QuantityTitle => UiText.Pick(
        "MeisterCraft Menge###MeisterCraftRecipeLog",
        "MeisterCraft quantity###MeisterCraftRecipeLog",
        "MeisterCraft quantité###MeisterCraftRecipeLog",
        "MeisterCraft 数量###MeisterCraftRecipeLog");

    public static string Ctrl => UiText.Pick(
        "-{0} (mit Strg: 10)",
        "−{0} (Ctrl: 10)",
        "−{0} (Ctrl : 10)",
        "−{0}（Ctrlで10）");

    public static string ItemsScrollCtrl => UiText.Pick(
        "Anzahl Stück. Mausrad: ±1, mit Strg ±10",
        "Items. Scroll ±1, Ctrl ±10",
        "Objets. Molette ±1, Ctrl ±10",
        "個数。ホイール±1、Ctrlで±10");

    public static string CraftsScrollCtrl => UiText.Pick(
        "Anzahl Crafts. Mausrad: ±1, mit Strg ±10",
        "Crafts. Scroll ±1, Ctrl ±10",
        "Synthèses. Molette ±1, Ctrl ±10",
        "製作回数。ホイール±1、Ctrlで±10");

    public static string CtrlRecipeLogOverlay => UiText.Pick(
        "+{0} (mit Strg: 10)",
        "+{0} (Ctrl: 10)",
        "+{0} (Ctrl : 10)",
        "+{0}（Ctrlで10）");

    public static string MaxCrafts => UiText.Pick(
        "Max ({0} Crafts)##max",
        "Max ({0} crafts)##max",
        "Max ({0} synthèses)##max",
        "最大（{0}回）##max");

    public static string MaximumWithCurrentInventory => UiText.Pick(
        "So viel, wie das Material im Inventar hergibt",
        "Maximum with current inventory",
        "Maximum selon le stock",
        "所持素材での最大数");

    public static string IncludingCraftableComponents => UiText.Pick(
        " (fehlende Vorprodukte mitgerechnet).",
        " (including craftable components).",
        " (composants à fabriquer inclus).",
        " （製作可能な中間素材を含む）。");

    public static string NotEnoughMaterialsForOneCraft => UiText.Pick(
        "Für keinen einzigen Craft genug Material.",
        "Not enough materials for one craft.",
        "Matériaux insuffisants pour une synthèse.",
        "1回分の素材がありません。");

    public static string CraftGo => UiText.Pick(
        "{0}× craften##go",
        "Craft ×{0}##go",
        "Fabriquer ×{0}##go",
        "{0}回製作##go");

    public static string HandlesGearSetsBuffsRepairsComponents => UiText.Pick(
        "Job, Food/Pots, Reparatur, Vorprodukte und Rotation werden automatisch erledigt.",
        "Handles gear sets, buffs, repairs, components and rotations automatically.",
        "Gestion automatique des tenues, effets, réparations, composants et rotations.",
        "ギアセット、食事・薬、修理、中間素材、製作手順を自動管理します。");

    public static string AddToQueueQueue => UiText.Pick(
        "Nur einreihen##queue",
        "Add to queue##queue",
        "Mettre en file##queue",
        "キューに追加##queue");

    public static string CraftsYieldItems => UiText.Pick(
        "{0} Crafts, ergibt {1} Stück",
        "{0} crafts yield {1} items",
        "{0} synthèses donnent {1} objets",
        "{0}回で{1}個製作");

    public static string EnoughForCrafts => UiText.Pick(
        "Material reicht für {0} Crafts",
        "Enough for {0} crafts",
        "Stock pour {0} synthèses",
        "{0}回分の素材あり");

    public static string MissingMaterialsRecipeLogOverlay => UiText.Pick(
        "Material fehlt",
        "Missing materials",
        "Matériaux manquants",
        "素材不足");

    public static string MissingRecipeLogOverlay => UiText.Pick(
        "{0}: fehlt {1}",
        "{0} · missing {1}",
        "{0} · manque {1}",
        "{0}：{1}個不足");

    public static string ComponentCraftsRecipeLogOverlay => UiText.Pick(
        "+{0} Vorprodukt-Crafts",
        "+{0} component crafts",
        "+{0} synthèses de composants",
        "中間素材+{0}回");

    public static string About => UiText.Pick(
        "Dauer ca. {0}",
        "About {0}",
        "Environ {0}",
        "約{0}");

    public static string BasedOnTheSavedRotationIncluding => UiText.Pick(
        "Geschätzt aus der gespeicherten Rotation (Vorprodukte eingerechnet).\nIm Fortschrittsfenster läuft sie rückwärts.",
        "Based on the saved rotation, including components. See the countdown in the progress window.",
        "Estimation selon la rotation enregistrée, composants inclus. Décompte dans la fenêtre de progression.",
        "保存済みの手順から中間素材を含めて予測。進捗画面に残り時間を表示します。");

    public static string InStockRecipeLogOverlay => UiText.Pick(
        "Im Inventar: {0}",
        "In stock: {0}",
        "Stock : {0}",
        "所持数：{0}");

    public static string QueueLeft => UiText.Pick(
        "Warteschlange: {0} offen",
        "Queue: {0} left",
        "File : {0} restantes",
        "キュー：残り{0}回");

    public static string ClickToStartQueue => UiText.Pick(
        "Klick: Warteschlange starten",
        "Click to start queue",
        "Cliquer pour démarrer la file",
        "クリックでキュー開始");

    public static string Total => UiText.Pick(
        "Gesamt: {0} / {1}",
        "Total: {0} / {1}",
        "Total : {0} / {1}",
        "合計：{0} / {1}");

    public static string Pause => UiText.Pick(
        "Pause##pause",
        "Pause##pause",
        "Pause##pause",
        "一時停止##pause");

    public static string StopStop => UiText.Pick(
        "Stopp##stop",
        "Stop##stop",
        "Arrêter##stop",
        "停止##stop");

    public static string ProgressWindowProgress => UiText.Pick(
        "Fortschrittsfenster##progress",
        "Progress window##progress",
        "Progression##progress",
        "進捗ウィンドウ##progress");

    public static string ExitGameWhenDone => UiText.Pick(
        "Danach Spiel beenden##shutdown",
        "Exit game when done##shutdown",
        "Quitter le jeu à la fin##shutdown",
        "完了後にゲームを終了##shutdown");

    public static string WhenAllQueuedCraftsFinishA => UiText.Pick(
        "Sind alle Crafts dieses Auftrags (und der Warteschlange) fertig, startet ein 30-s-Countdown mit Abbrechen-Knopf. Danach wird das Rezeptbuch geschlossen und das Spiel über „Spiel beenden“ verlassen. Bei einem Halt oder Fehler passiert nichts. Gilt nur für die aktuellen Aufträge.",
        "When all queued crafts finish, a 30-second countdown starts. You can cancel before the game closes. Stops and errors prevent exit. Applies to current orders only.",
        "À la fin de la file, un compte à rebours de 30 secondes permet d’annuler la fermeture du jeu. Aucun arrêt du jeu en cas d’erreur ou d’interruption. Commandes actuelles uniquement.",
        "全製作完了後、30秒のカウントダウンを経てゲームを終了します。途中でキャンセル可能です。停止・エラー時は終了しません。現在の依頼のみ有効です。");

    // SettingsPanel

    public static string Execution => UiText.Pick(
        "Ausführung",
        "Execution",
        "Exécution",
        "実行");

    public static string BulkOrders => UiText.Pick(
        "Großaufträge",
        "Bulk orders",
        "Séries",
        "一括製作");

    public static string MacrosSettingsPanel => UiText.Pick(
        "Makros",
        "Macros",
        "Macros",
        "マクロ");

    public static string Appearance => UiText.Pick(
        "Darstellung",
        "Appearance",
        "Apparence",
        "表示");

    public static string AboutSettingsPanel => UiText.Pick(
        "Über",
        "About",
        "À propos",
        "情報");

    public static string IfMeisterCraftHelpsYouYouCan => UiText.Pick(
        "Wenn dir MeisterCraft hilft, kannst du mir auf Ko-fi einen Kaffee ausgeben. Danke!",
        "If MeisterCraft helps you, you can buy me a coffee on Ko-fi. Thank you!",
        "Si MeisterCraft vous aide, vous pouvez m’offrir un café sur Ko-fi. Merci !",
        "MeisterCraftがお役に立ったら、Ko-fiで応援していただけるとうれしいです！");

    public static string SupportColvarOnKoFi => UiText.Pick(
        "Colvar auf Ko-fi unterstützen##{0}",
        "Support Colvar on Ko-fi##{0}",
        "Soutenir Colvar sur Ko-fi##{0}",
        "Ko-fiでColvarを応援##{0}");

    public static string CPUUsage => UiText.Pick(
        "Rechenleistung",
        "CPU usage",
        "Processeur",
        "CPU使用量");

    public static string MoreThreadsSpeedUpCalculationsBut => UiText.Pick(
        "Mehr Threads = schnellere Berechnung, aber mehr CPU-Last während des Rechnens.",
        "More threads speed up calculations but increase CPU usage.",
        "Plus de threads accélèrent les calculs mais sollicitent davantage le processeur.",
        "スレッドを増やすと計算が速くなりますが、CPU負荷が上がります。");

    public static string Auto => UiText.Pick(
        "automatisch ({0})",
        "Auto ({0})",
        "Auto ({0})",
        "自動（{0}）");

    public static string DThreads => UiText.Pick(
        "%d Threads",
        "%d threads",
        "%d threads",
        "%d スレッド");

    public static string ThinkAheadDuringAnimations => UiText.Pick(
        "Während der Animation vorausrechnen##look",
        "Think ahead during animations##look",
        "Anticiper pendant les animations##look",
        "演出中に先読み##look");

    public static string PlanForEachPossibleConditionDuring => UiText.Pick(
        "Solange eine Aktion im Spiel läuft, rechnet MeisterCraft die nächste Entscheidung für jeden möglichen Zustand schon aus (wichtig bei Experten-Rezepten). Dann geht es ohne Wartezeit weiter. Kostet während des Craftens etwas mehr CPU.",
        "Plan for each possible condition during the current action. Reduces delays on expert recipes at the cost of extra CPU time.",
        "Prévoit chaque état pendant l’action. Réduit les délais des recettes expertes mais sollicite le processeur.",
        "アクション中に次の各状態を予測します。高難易度レシピの待ち時間が減る代わりにCPU負荷が上がります。");

    public static string PrecomputeTheNextOrder => UiText.Pick(
        "Nächsten Auftrag vorab berechnen##nextjob",
        "Precompute the next order##nextjob",
        "Précalculer la commande suivante##nextjob",
        "次の依頼を事前計算##nextjob");

    public static string SolveTheNextRecipeWhileCrafting => UiText.Pick(
        "Während ein Auftrag craftet, rechnet MeisterCraft schon die Rotation des nächsten Rezepts in der Warteschlange (z. B. das Hauptstück einer Cosmic-Mission, während das Vorprodukt läuft). Der nächste Auftrag startet dann ohne Wartezeit.",
        "Solve the next recipe while crafting the current one to avoid waiting between orders.",
        "Calcule la recette suivante pendant la synthèse pour éviter l’attente entre les commandes.",
        "製作中に次のレシピを計算し、依頼間の待ち時間を減らします。");

    public static string Gear => UiText.Pick(
        "Ausrüstung",
        "Gear",
        "Équipement",
        "装備");

    public static string AutoDetectsYourSoulCrystalAnd => UiText.Pick(
        "„Automatisch“ erkennt Seelenkristall und Werkzeug aus der angelegten Ausrüstung. Beim Werkzeug misst MeisterCraft beim ersten „Good“ nach, ob es +75 % oder +50 % Qualität gibt, und rechnet für dieses Werkzeug danach immer richtig.",
        "Auto detects your soul crystal and tool. The first Good condition reveals whether the tool gives +75% or +50% quality.",
        "Le mode auto détecte le cristal et l’outil. Le premier état Bon indique si l’outil donne +75 % ou +50 % de qualité.",
        "自動ではソウルクリスタルと道具を判定し、初回の高品質時に品質上昇が+75%か+50%か確認します。");

    public static string SpecialistSoulCrystal => UiText.Pick(
        "Spezialist (Seelenkristall)",
        "Specialist (soul crystal)",
        "Spécialiste (cristal)",
        "マイスター（クリスタル）");

    public static string SplendorousCosmicToolSettingsPanel => UiText.Pick(
        "Prunk-/Kosmo-Werkzeug",
        "Splendorous/Cosmic tool",
        "Outil prodigieux/cosmique",
        "モーエン／コスモツール");

    public static string SpecialistsOnlyAtMostOncePer => UiText.Pick(
        "Nur für Spezialisten. Werden pro Craft höchstens einmal genutzt.",
        "Specialists only. At most once per craft.",
        "Spécialistes uniquement. Une fois par synthèse au maximum.",
        "マイスター専用。製作ごとに最大1回。");

    public static string ForLowLevelRecipes => UiText.Pick(
        "{0} bei niedrigstufigen Rezepten##te",
        "{0} for low-level recipes##te",
        "{0} sur les recettes de bas niveau##te",
        "低レベルレシピで{0}を使用##te");

    public static string StartAtFullQualityWhenAt => UiText.Pick(
        "Bringt sofort volle Qualität, wenn deine Stufe mindestens 10 über dem Rezept liegt (nicht bei Experten-Rezepten).",
        "Start at full quality when at least 10 levels above the recipe. Excludes expert recipes.",
        "Qualité maximale si vous dépassez la recette de 10 niveaux ou plus. Hors recettes expertes.",
        "レシピより10レベル以上高いと品質を最大にします。高難易度は対象外です。");

    public static string SolveAllRecipes => UiText.Pick(
        "Rotationen für alle Rezepte",
        "Solve all recipes",
        "Calculer toutes les recettes",
        "全レシピを計算");

    public static string SaveRotationsForEveryRecipeWithin => UiText.Pick(
        "Berechnet die Rotation für jedes Rezept, das du mit deiner Stufe craften kannst, und speichert sie. Später startet jeder Craft dann ohne Rechenzeit. Rezepte, die schon gespeichert sind, werden übersprungen.",
        "Save rotations for every recipe within your level. Skips recipes already cached.",
        "Enregistre les rotations de toutes les recettes de votre niveau, sauf celles déjà en cache.",
        "現在のレベルで製作できる全レシピの手順を保存します。保存済みのものは除外します。");

    public static string CurrentJob => UiText.Pick(
        "Aktueller Job",
        "Current job",
        "Classe actuelle",
        "現在のクラス");

    public static string AllJobs => UiText.Pick(
        "Alle Jobs",
        "All jobs",
        "Toutes les classes",
        "全クラス");

    public static string UseYourCurrentJobAndStats => UiText.Pick(
        "Nur der Job, den du gerade trägst, mit deinen aktuellen Werten.",
        "Use your current job and stats.",
        "Utilise la classe et les valeurs actuelles.",
        "現在のクラスとステータスを使用します。");

    public static string CycleThroughCrafterGearSetsSolve => UiText.Pick(
        "Wechselt nacheinander zu jedem Handwerker mit Ausrüstungsset und rechnet mit dessen Werten. Am Ende geht es zurück zu deinem Job. Nicht starten, während ICE läuft (die Jobwechsel kämen ihm in die Quere).",
        "Cycle through crafter gear sets, solve with each set and switch back. Do not start while ICE is running.",
        "Équipe chaque tenue d’artisan, calcule puis rétablit votre classe. Ne lancez pas pendant qu’ICE fonctionne.",
        "各クラフターのギアセットに切り替えて計算後、元のクラスに戻ります。ICE実行中は開始しないでください。");

    public static string FinishingThePreviousSearch => UiText.Pick(
        "Die letzte Suche wird noch beendet",
        "Finishing the previous search",
        "Fin du calcul précédent",
        "前回の探索を終了中");

    public static string SwitchToACrafterFirst => UiText.Pick(
        "Wechsle zuerst auf einen Handwerker.",
        "Switch to a crafter first.",
        "Passez d’abord à une classe d’artisan.",
        "先にクラフターに変更してください。");

    public static string SolveAllRotations => UiText.Pick(
        "Alle Rotationen berechnen##batchStart",
        "Solve all rotations##batchStart",
        "Calculer les rotations##batchStart",
        "全手順を計算##batchStart");

    public static string SavedRotations => UiText.Pick(
        "Gespeicherte Rotationen: {0:N0}",
        "Saved rotations: {0:N0}",
        "Rotations enregistrées : {0:N0}",
        "保存済み手順：{0:N0}");

    public static string RecipesFor => UiText.Pick(
        "{0:N0} Rezepte für {1}",
        "{0:N0} recipes for {1}",
        "{0:N0} recettes pour {1}",
        "{0:N0}レシピ（{1}）");

    public static string WithConfiguredFoodAndMedicine => UiText.Pick(
        " (mit eingestelltem Food/Pot)",
        " (with configured food and medicine)",
        " (plats et potions inclus)",
        " （設定した食事・薬込み）");

    public static string AboutRecipesAcrossJobsEquipsEach => UiText.Pick(
        "Etwa {0:N0} Rezepte für {1} Jobs ({2}). Dafür wird nacheinander jedes Ausrüstungsset angelegt; ist das Rezeptbuch offen, wird es geschlossen.",
        "About {0:N0} recipes across {1} jobs ({2}). Equips each gear set and closes the crafting log if open.",
        "Environ {0:N0} recettes pour {1} classes ({2}). Équipe chaque tenue et ferme le carnet si nécessaire.",
        "約{0:N0}レシピ、{1}クラス（{2}）。製作手帳を閉じ、各ギアセットに切り替えます。");

    public static string NoGearSetSkipping => UiText.Pick(
        " Ohne Ausrüstungsset (wird übersprungen): {0}.",
        " No gear set, skipping {0}.",
        " Sans tenue, ignoré : {0}.",
        " ギアセットなしでスキップ：{0}。");

    public static string SolveAllRotationsSettingsPanel => UiText.Pick(
        "Wirklich alle Rotationen berechnen?",
        "Solve all rotations?",
        "Calculer toutes les rotations ?",
        "すべての手順を計算しますか？");

    public static string AllowMinutesPerJobAndPotentially => UiText.Pick(
        "Je nach CPU und Werten etwa 10–30 Minuten pro Job, zusammen also eher Stunden. ",
        "Allow 10–30 minutes per job and potentially several hours total. ",
        "Comptez 10 à 30 minutes par classe, parfois plusieurs heures au total. ",
        "1クラス約10～30分、合計数時間かかる場合があります。 ");

    public static string AllowAboutMinutes => UiText.Pick(
        "Je nach CPU und Werten etwa 10–30 Minuten. ",
        "Allow about 10–30 minutes. ",
        "Comptez environ 10 à 30 minutes. ",
        "約10～30分かかります。 ");

    public static string HeavyCPUUsagePausesWhileCrafting => UiText.Pick(
        "Der Prozessor ist dabei ausgelastet (Threads siehe „Rechenleistung“ oben). Craftet MeisterCraft in der Zeit, wird pausiert. Stoppen geht jederzeit, schon Berechnetes bleibt gespeichert.",
        "Heavy CPU usage. Pauses while crafting. You can stop anytime and keep saved results.",
        "Forte charge processeur. Pause pendant la synthèse. Arrêt possible sans perdre les résultats enregistrés.",
        "CPU負荷が高くなります。製作中は一時停止します。途中で停止しても結果は残ります。");

    public static string StartBatchyes => UiText.Pick(
        "Ja, starten##batchYes",
        "Start##batchYes",
        "Démarrer##batchYes",
        "開始##batchYes");

    public static string MeisterCraftLogInAndUnlockA => UiText.Pick(
        "[MeisterCraft] Konnte nicht starten: nicht eingeloggt oder kein Handwerker freigeschaltet.",
        "[MeisterCraft] Log in and unlock a crafting job first.",
        "[MeisterCraft] Connectez-vous et débloquez une classe d’artisan.",
        "[MeisterCraft] ログインし、クラフターを開放してください。");

    public static string Cancel => UiText.Pick(
        "Abbrechen##batchNo",
        "Cancel##batchNo",
        "Annuler##batchNo",
        "キャンセル##batchNo");

    public static string Job => UiText.Pick(
        "Job {0} / {1}",
        "Job {0} / {1}",
        "Classe {0} / {1}",
        "クラス {0} / {1}");

    public static string RecipesSettingsPanel => UiText.Pick(
        "{0:N0} / {1:N0} Rezepte",
        "{0:N0} / {1:N0} recipes",
        "{0:N0} / {1:N0} recettes",
        "{0:N0} / {1:N0}レシピ");

    public static string Preparing => UiText.Pick(
        "Vorbereitung",
        "Preparing",
        "Préparation",
        "準備中");

    public static string NewCachedImpossible => UiText.Pick(
        "{0:N0} neu berechnet · {1:N0} schon gespeichert · {2:N0} nicht machbar · ",
        "{0:N0} new · {1:N0} cached · {2:N0} impossible · ",
        "{0:N0} nouvelles · {1:N0} en cache · {2:N0} impossibles · ",
        "新規{0:N0} · 保存済み{1:N0} · 不可{2:N0} · ");

    public static string ElapsedSettingsPanel => UiText.Pick(
        "läuft seit {0}",
        "Elapsed {0}",
        "Durée {0}",
        "経過{0}");

    public static string StopBatchstop => UiText.Pick(
        "Stoppen##batchStop",
        "Stop##batchStop",
        "Arrêter##batchStop",
        "停止##batchStop");

    public static string Workflow => UiText.Pick(
        "Ablauf",
        "Workflow",
        "Déroulement",
        "製作手順");

    public static string CraftMissingComponentsFirst => UiText.Pick(
        "Fehlende Vorprodukte automatisch zuerst craften##inter",
        "Craft missing components first##inter",
        "Fabriquer les composants manquants##inter",
        "不足した中間素材を先に製作##inter");

    public static string SwitchGearSetsAutomatically => UiText.Pick(
        "Automatisch zum passenden Ausrüstungsset wechseln##gs",
        "Switch gear sets automatically##gs",
        "Changer de tenue automatiquement##gs",
        "ギアセットを自動変更##gs");

    public static string ReportProgressInChat => UiText.Pick(
        "Fortschritt im Chat melden##chat",
        "Report progress in chat##chat",
        "Afficher la progression dans le chat##chat",
        "チャットに進捗を表示##chat");

    public static string Timing => UiText.Pick(
        "Tempo",
        "Timing",
        "Délais",
        "間隔");

    public static string ExtraDelayAfterEachActionIncrease => UiText.Pick(
        "Zusätzliche Pause nach jeder Aktion. Erhöhen, wenn Aktionen bei hoher Latenz verschluckt werden.",
        "Extra delay after each action. Increase if actions are skipped at high latency.",
        "Délai après chaque action. Augmentez-le si la latence fait perdre des actions.",
        "アクション後の追加待機時間。通信遅延で抜ける場合は増やしてください。");

    public static string SelfRepair => UiText.Pick(
        "Selbstreparatur",
        "Self-repair",
        "Réparation",
        "自分で修理");

    public static string CheckGearBeforeEachCraftAnd => UiText.Pick(
        "Vor jedem Craft wird der Zustand der Ausrüstung geprüft und bei Bedarf mit Dunkler Materie repariert.",
        "Check gear before each craft and repair with dark matter when necessary.",
        "Vérifie l’équipement avant chaque synthèse et utilise de la matière sombre si nécessaire.",
        "製作前に装備の耐久度を確認し、必要ならダークマターで修理します。");

    public static string RepairAutomatically => UiText.Pick(
        "Automatisch reparieren##rep",
        "Repair automatically##rep",
        "Réparation automatique##rep",
        "自動修理##rep");

    public static string RepairAt => UiText.Pick(
        "Reparieren ab##repT",
        "Repair at##repT",
        "Réparer à##repT",
        "修理開始##repT");

    public static string StopIfRepairFails => UiText.Pick(
        "Anhalten, wenn die Reparatur nicht klappt##repStop",
        "Stop if repair fails##repStop",
        "Arrêter si la réparation échoue##repStop",
        "修理失敗時に停止##repStop");

    public static string ForExampleWhenOutOfDark => UiText.Pick(
        "Z. B. keine Dunkle Materie im Inventar oder Stufe zu niedrig für die Selbstreparatur.",
        "For example, when out of dark matter or below the required level.",
        "Par exemple sans matière sombre ou si le niveau est insuffisant.",
        "ダークマター不足やレベル不足などの場合。");

    public static string InventoryAndQuantities => UiText.Pick(
        "Inventar und Mengen",
        "Inventory and quantities",
        "Stock et quantités",
        "所持品と数量");

    public static string StopWhenInventoryIsFull => UiText.Pick(
        "Anhalten, wenn das Inventar voll ist##invFull",
        "Stop when inventory is full##invFull",
        "Arrêter si l’inventaire est plein##invFull",
        "所持品がいっぱいなら停止##invFull");

    public static string EnterOrdersIn => UiText.Pick(
        "Mengen im Solver eingeben als",
        "Enter orders in",
        "Unité des commandes",
        "依頼の単位");

    public static string MacroFormat => UiText.Pick(
        "Makro-Format",
        "Macro format",
        "Format des macros",
        "マクロ形式");

    public static string StartWithMlock => UiText.Pick(
        "/mlock an den Anfang##mlock",
        "Start with /mlock##mlock",
        "Commencer par /mlock##mlock",
        "先頭に/mlock##mlock");

    public static string EndWithEchoAndASound => UiText.Pick(
        "/echo mit Ton am Ende##echo",
        "End with /echo and a sound##echo",
        "Terminer par /echo et un son##echo",
        "最後に効果音付き/echo##echo");

    public static string WaitForBuffs => UiText.Pick(
        "<wait> für Buffs##wb",
        "<wait> for buffs##wb",
        "<wait> pour les effets##wb",
        "バフの<wait>##wb");

    public static string WaitForSynthesisAndTouch => UiText.Pick(
        "<wait> für Synthese/Berührung##wa",
        "<wait> for synthesis and touch##wa",
        "<wait> pour travail et ouvrage##wa",
        "作業・加工の<wait>##wa");

    public static string WithArtisanDisabledMeisterCraftProvidesIts => UiText.Pick(
        "ICE steuert das Craften über die Schnittstelle von Artisan. Ist Artisan deaktiviert, übernimmt MeisterCraft sie: ICE nimmt Missionen an und gibt sie ab, MeisterCraft craftet.",
        "With Artisan disabled, MeisterCraft provides its interface. ICE accepts and turns in missions while MeisterCraft crafts.",
        "Si Artisan est désactivé, MeisterCraft fournit son interface. ICE accepte et rend les missions, MeisterCraft fabrique les objets.",
        "Artisanが無効ならMeisterCraftが連携を代行します。受注・納品はICE、製作はMeisterCraftが行います。");

    public static string ProvideArtisanInterfaceForICE => UiText.Pick(
        "Artisan-Schnittstelle für ICE bereitstellen##ipc",
        "Provide Artisan interface for ICE##ipc",
        "Fournir l’interface Artisan à ICE##ipc",
        "ICE用Artisan連携を有効化##ipc");

    public static string LastICECall => UiText.Pick(
        "Letzter Aufruf von ICE: {0} ({1:HH:mm:ss})",
        "Last ICE call: {0} ({1:HH:mm:ss})",
        "Dernier appel ICE : {0} ({1:HH:mm:ss})",
        "最終ICE呼出：{0}（{1:HH:mm:ss}）");

    public static string ICEIsPollingStatus => UiText.Pick(
        "ICE fragt gerade den Status ab (läuft).",
        "ICE is polling status.",
        "ICE consulte l’état.",
        "ICEが状態を確認中です。");

    public static string LastICEQueryAgo => UiText.Pick(
        "ICE hat zuletzt vor {0} nachgefragt.",
        "Last ICE query {0} ago.",
        "Dernière requête ICE il y a {0}.",
        "前回のICE照会：{0}前");

    public static string Reconnect => UiText.Pick(
        "Neu verbinden##reconnect",
        "Reconnect##reconnect",
        "Reconnecter##reconnect",
        "再接続##reconnect");

    public static string ICEWatchdog => UiText.Pick(
        "ICE-Wächter",
        "ICE watchdog",
        "Surveillance ICE",
        "ICE監視");

    public static string IceWatchHelp => UiText.Pick(
        "ICE wartet in seiner Hub-Runde (zurück zum Hub, Drohnen oder Shop kaufen, Relic abgeben, Reparatur, Rückweg zum Craftplatz) ohne Zeitlimit und bleibt dort manchmal hängen. Steht ICE so lange in einem dieser Schritte, während MeisterCraft nichts zu tun hat, ",
        "If ICE gets stuck at a hub step while MeisterCraft is idle, ",
        "Si ICE se bloque au point central pendant que MeisterCraft est inactif, ",
        "MeisterCraftの待機中にICEが拠点で停止した場合、 ");

    public static string IceWatchLimit => UiText.Pick(
        "stoppt MeisterCraft ICE und startet es neu – wie von Hand, höchstens {0}× hintereinander.",
        "restart ICE up to {0} times in a row.",
        "redémarrer ICE au maximum {0} fois de suite.",
        "最大{0}回連続でICEを再起動します。");

    public static string RestartICEIfStuck => UiText.Pick(
        "ICE neu anstoßen, wenn es hängt##iceWatch",
        "Restart ICE if stuck##iceWatch",
        "Relancer ICE en cas de blocage##iceWatch",
        "停止時にICEを再起動##iceWatch");

    public static string RestartAfter => UiText.Pick(
        "Neu anstoßen nach##iceWatchMin",
        "Restart after##iceWatchMin",
        "Relancer après##iceWatchMin",
        "再起動まで##iceWatchMin");

    public static string ICEFor => UiText.Pick(
        "ICE: {0} seit {1}",
        "ICE: {0} for {1}",
        "ICE : {0} depuis {1}",
        "ICE：{0}（{1}経過）");

    public static string Restarts => UiText.Pick(
        " · {0}× neu gestartet",
        " · {0} restarts",
        " · {0} redémarrages",
        " · 再起動{0}回");

    public static string IceIdle => UiText.Pick(
        "ICE läuft gerade nicht.",
        "ICE is not running.",
        "ICE n’est pas en cours.",
        "ICE停止中。");

    public static string IceUnavailable => UiText.Pick(
        "ICE nicht gefunden (nicht geladen oder ohne Schnittstelle).",
        "ICE unavailable. Check the plugin and its interface.",
        "ICE introuvable. Vérifiez le plugin et son interface.",
        "ICEが見つかりません。プラグインと連携を確認してください。");

    public static string AccentColour => UiText.Pick(
        "Akzentfarbe",
        "Accent colour",
        "Couleur d’accent",
        "アクセントカラー");

    public static string Preview => UiText.Pick(
        "Vorschau",
        "Preview",
        "Aperçu",
        "プレビュー");

    public static string WindowsAndAnimations => UiText.Pick(
        "Fenster und Animationen",
        "Windows and animations",
        "Fenêtres et animations",
        "ウィンドウとアニメーション");

    public static string OpenProgressWindowOnStart => UiText.Pick(
        "Fortschrittsfenster beim Start automatisch öffnen##pw",
        "Open progress window on start##pw",
        "Afficher la progression au démarrage##pw",
        "開始時に進捗を表示##pw");

    public static string QuantityPanelByCraftingLog => UiText.Pick(
        "Mengen-Leiste am Rezeptbuch##rlb",
        "Quantity panel by crafting log##rlb",
        "Quantités près du carnet##rlb",
        "製作手帳の横に数量パネル##rlb");

    public static string SetQuantitiesChooseMaxCraftOr => UiText.Pick(
        "Rechts neben dem Rezeptbuch des Spiels (auch Cosmic) erscheint eine Leiste: Menge wählen, „Max“, craften oder einreihen.",
        "Set quantities, choose Max, craft or queue beside either crafting log.",
        "Réglez la quantité, utilisez Max, fabriquez ou ajoutez à la file depuis les deux carnets.",
        "通常・コスモ製作手帳の横で数量や最大数を指定し、製作またはキュー追加ができます。");

    public static string Animations => UiText.Pick(
        "Animationen##anim",
        "Animations##anim",
        "Animations##anim",
        "アニメーション##anim");

    public static string SmoothBarsSwitchesAndPageTransitions => UiText.Pick(
        "Weiche Balken, gleitende Schalter und Seitenübergänge. Aus = alles springt sofort auf den neuen Wert.",
        "Smooth bars, switches and page transitions. Disable for instant changes.",
        "Anime les barres, interrupteurs et transitions. Désactivez pour un affichage immédiat.",
        "バー、スイッチ、ページ切替を滑らかにします。オフでは即時に切り替わります。");

    public static string AutoSettingsPanel => UiText.Pick(
        "Automatisch",
        "Auto",
        "Auto",
        "自動");

    public static string Yes => UiText.Pick(
        "Ja",
        "Yes",
        "Oui",
        "はい");

    public static string No => UiText.Pick(
        "Nein",
        "No",
        "Non",
        "いいえ");

    public static string SettingsTitle => UiText.Pick(
        "MeisterCraft – Einstellungen###MeisterCraftSettings",
        "MeisterCraft – Settings###MeisterCraftSettings",
        "MeisterCraft – Réglages###MeisterCraftSettings",
        "MeisterCraft – 設定###MeisterCraftSettings");

    // ShutdownWindow

    public static string ExitTitle => UiText.Pick(
        "MeisterCraft – Spiel beenden###MeisterCraftShutdown",
        "MeisterCraft – Exit game###MeisterCraftShutdown",
        "MeisterCraft – Quitter le jeu###MeisterCraftShutdown",
        "MeisterCraft – ゲーム終了###MeisterCraftShutdown");

    public static string TheGameWillCloseWhenAll => UiText.Pick(
        "Das Spiel wird beendet, sobald alle Crafts abgeschlossen sind.",
        "The game will close when all crafts finish.",
        "Le jeu se fermera après la dernière synthèse.",
        "全製作完了後にゲームを終了します。");

    public static string GameExitCancelled => UiText.Pick(
        "Beenden des Spiels abgebrochen.",
        "Game exit cancelled.",
        "Fermeture du jeu annulée.",
        "ゲーム終了をキャンセルしました。");

    public static string CountdownCancelledForNewOrdersThe => UiText.Pick(
        "Neue Aufträge: Countdown abgebrochen. Das Spiel wird beendet, wenn auch diese fertig sind.",
        "Countdown cancelled for new orders. The game will exit when they finish.",
        "Nouvelles commandes. Décompte annulé, fermeture du jeu après leur exécution.",
        "新しい依頼のためカウントダウンを解除しました。全依頼完了後にゲームを終了します。");

    public static string OrdersWereSkippedTheGameWill => UiText.Pick(
        "Nicht alle Aufträge wurden erledigt (übersprungen), das Spiel wird nicht beendet.",
        "Orders were skipped. The game will stay open.",
        "Commandes ignorées. Le jeu reste ouvert.",
        "スキップされた依頼があるため、ゲームを終了しません。");

    public static string OrderStoppedTheGameWillStay => UiText.Pick(
        "Auftrag angehalten, das Spiel wird nicht beendet. Geht es weiter und wird alles fertig, wird es danach beendet.",
        "Order stopped. The game will stay open until crafting resumes and finishes.",
        "Commande interrompue. Le jeu restera ouvert jusqu’à la reprise et la fin des synthèses.",
        "依頼が停止しました。再開してすべて完了するまでゲームを終了しません。");

    public static string ICEControlsCraftingTheGameWill => UiText.Pick(
        "ICE steuert das Craften: Das Spiel wird nicht beendet.",
        "ICE controls crafting. The game will stay open.",
        "ICE gère la synthèse. Le jeu reste ouvert.",
        "ICEが製作を管理中のため、ゲームを終了しません。");

    public static string AllCraftsCompleteExitingInS => UiText.Pick(
        "Alle Crafts abgeschlossen. Das Spiel wird in {0} s beendet. Abbrechen: Knopf im Fenster oder /mcraft stop",
        "All crafts complete. Exiting in {0} s. Cancel in the window or use /mcraft stop.",
        "Synthèses terminées. Fermeture dans {0} s. Annulez dans la fenêtre ou avec /mcraft stop.",
        "全製作完了。{0}秒後にゲームを終了します。画面のボタンまたは /mcraft stop で中止できます。");

    public static string CouldNotCloseTheCraftingLog => UiText.Pick(
        "Das Rezeptbuch ließ sich nicht schließen: Das Spiel wird nicht beendet.",
        "Could not close the crafting log. The game will stay open.",
        "Impossible de fermer le carnet. Le jeu reste ouvert.",
        "製作手帳を閉じられないため、ゲームを終了しません。");

    public static string ExitingGame => UiText.Pick(
        "Spiel wird beendet",
        "Exiting game",
        "Fermeture du jeu",
        "ゲーム終了中");

    public static string ExitNotConfirmedCloseTheGame => UiText.Pick(
        "Das Spiel hat das Beenden nicht bestätigt. Bitte von Hand beenden.",
        "Exit not confirmed. Close the game manually.",
        "Fermeture non confirmée. Quittez le jeu manuellement.",
        "終了を確認できませんでした。手動で終了してください。");

    public static string AllCraftsComplete => UiText.Pick(
        "Alle Crafts abgeschlossen",
        "All crafts complete",
        "Synthèses terminées",
        "全製作完了");

    public static string ExitingGameInS => UiText.Pick(
        "Das Spiel wird in {0:F0} s beendet.",
        "Exiting game in {0:F0} s.",
        "Fermeture du jeu dans {0:F0} s.",
        "{0:F0}秒後にゲームを終了します。");

    public static string ClosingCraftingLog => UiText.Pick(
        "Schließe das Rezeptbuch",
        "Closing crafting log",
        "Fermeture du carnet",
        "製作手帳を閉じています");

    public static string ExitingGameShutdownWindow => UiText.Pick(
        "Beende das Spiel",
        "Exiting game",
        "Fermeture du jeu",
        "ゲームを終了しています");

    public static string CancelCancel => UiText.Pick(
        "Abbrechen##cancel",
        "Cancel##cancel",
        "Annuler##cancel",
        "キャンセル##cancel");

    public static string ExitNow => UiText.Pick(
        "Jetzt beenden##now",
        "Exit now##now",
        "Quitter maintenant##now",
        "今すぐ終了##now");

    // Ui

    public static string Gold => UiText.Pick(
        "Gold",
        "Gold",
        "Or",
        "ゴールド");

    public static string Azure => UiText.Pick(
        "Azur",
        "Azure",
        "Azur",
        "アジュール");

    public static string Emerald => UiText.Pick(
        "Smaragd",
        "Emerald",
        "Émeraude",
        "エメラルド");

    public static string Violet => UiText.Pick(
        "Violett",
        "Violet",
        "Violet",
        "バイオレット");

    public static string Rose => UiText.Pick(
        "Rosé",
        "Rose",
        "Rose",
        "ローズ");
}
