using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using MeisterCraft.Crafting;
using MeisterCraft.Data;
using MeisterCraft.Game;
using MeisterCraft.Ipc;
using MeisterCraft.Solver.Simulation;

namespace MeisterCraft.Windows;

/// <summary>Animated settings: sidebar with sliding selection, cards, switches and page transitions.</summary>
public sealed class SettingsPanel
{
    private static readonly (FontAwesomeIcon Icon, string Name)[] Pages =
    [
        (FontAwesomeIcon.Brain, "Solver"),
        (FontAwesomeIcon.Play, "Ausführung"),
        (FontAwesomeIcon.Boxes, "Großaufträge"),
        (FontAwesomeIcon.Scroll, "Makros"),
        (FontAwesomeIcon.Satellite, "ICE"),
        (FontAwesomeIcon.Palette, "Darstellung"),
        (FontAwesomeIcon.InfoCircle, "Über"),
    ];

    private readonly Configuration _config;
    private readonly SolverService _solver;
    private readonly ArtisanIpcBridge _ipc;
    private readonly IceWatchdog _iceWatchdog;
    private readonly RotationBatch _batch;
    private readonly string _id;
    private int _page;
    private bool _changed;

    // "rotations for all recipes": chosen scope and the confirmation step
    private int _batchScope = 1; // 0 = current job, 1 = all jobs
    private bool _batchConfirm;
    private string _batchConfirmText = "";

    public SettingsPanel(string id, Configuration config, SolverService solver, ArtisanIpcBridge ipc, IceWatchdog iceWatchdog, RotationBatch batch)
    {
        _id = id;
        _config = config;
        _solver = solver;
        _ipc = ipc;
        _iceWatchdog = iceWatchdog;
        _batch = batch;
    }

    public void Draw()
    {
        _changed = false;
        var sidebarW = Ui.S(170);
        DrawSidebar(sidebarW);
        ImGui.SameLine(0, Ui.S(10));
        if (ImGui.BeginChild($"##settingsPage{_id}", new Vector2(-1, -1), false, ImGuiWindowFlags.None))
        {
            Ui.BeginPage($"{_id}.{_page}");
            switch (_page)
            {
                case 0: DrawSolver(); break;
                case 1: DrawExecution(); break;
                case 2: DrawBigOrders(); break;
                case 3: DrawMacros(); break;
                case 4: DrawIce(); break;
                case 5: DrawAppearance(); break;
                case 6: DrawAbout(); break;
            }
            Ui.EndPage();
        }
        ImGui.EndChild();
        if (_changed)
            _config.Save();
    }

    private void DrawSidebar(float width)
    {
        if (!ImGui.BeginChild($"##settingsSidebar{_id}", new Vector2(width, -1), false, ImGuiWindowFlags.NoScrollbar))
        {
            ImGui.EndChild();
            return;
        }
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var rowH = ImGui.GetFrameHeight() + Ui.S(10);
        var y = Anim.To($"sidebar.{_id}", _page * rowH, 14f);
        // sliding highlight
        var hlMin = start + new Vector2(0, y);
        dl.AddRectFilled(hlMin, hlMin + new Vector2(width, rowH), Ui.Col(Ui.Accent, 0.18f), Ui.S(8));
        dl.AddRectFilled(hlMin + new Vector2(0, Ui.S(6)), hlMin + new Vector2(Ui.S(3), rowH - Ui.S(6)), Ui.Col(Ui.Accent), Ui.S(2));
        for (var i = 0; i < Pages.Length; i++)
        {
            var pos = start + new Vector2(0, i * rowH);
            ImGui.SetCursorScreenPos(pos);
            if (ImGui.InvisibleButton($"##page{_id}{i}", new Vector2(width, rowH), ImGuiButtonFlags.None) && _page != i)
            {
                _page = i;
                Ui.ResetPage($"{_id}.{i}");
            }
            var hv = Anim.To($"sidebarh.{_id}.{i}", ImGui.IsItemHovered() && _page != i ? 1f : 0f, 12f);
            if (hv > 0.01f)
                dl.AddRectFilled(pos, pos + new Vector2(width, rowH), Ui.Col(new Vector4(1, 1, 1, 0.05f * hv)), Ui.S(8));
            var selected = _page == i;
            var color = selected ? Ui.Accent : Ui.Lerp(Ui.Muted, new Vector4(1, 1, 1, 1), hv);
            var textY = pos.Y + (rowH - ImGui.GetTextLineHeight()) / 2;
            Ui.DrawIcon(dl, new Vector2(pos.X + Ui.S(12) + hv * Ui.S(3), textY), Pages[i].Icon, Ui.Col(color));
            dl.AddText(new Vector2(pos.X + Ui.S(38) + hv * Ui.S(3), textY), Ui.Col(selected ? new Vector4(1, 1, 1, 1) : color), Pages[i].Name);
        }
        ImGui.EndChild();
    }

    // ------------------------------------------------------------------ pages

    private void DrawAbout()
    {
        const string koFiUrl = "https://ko-fi.com/colvar";
        Ui.BeginCard($"{_id}.about", FontAwesomeIcon.InfoCircle,
            $"MeisterCraft {typeof(Plugin).Assembly.GetName().Version}",
            "Wenn dir MeisterCraft hilft, kannst du mir auf Ko-fi einen Kaffee ausgeben. Danke!");
        if (Ui.Button($"Colvar auf Ko-fi unterstützen##{_id}", icon: FontAwesomeIcon.Heart))
            Util.OpenLink(koFiUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(koFiUrl);
        Ui.EndCard();
    }

    private void DrawSolver()
    {
        Ui.BeginCard($"{_id}.threads", FontAwesomeIcon.Microchip, "Rechenleistung", "Mehr Threads = schnellere Berechnung, aber mehr CPU-Last während des Rechnens.");
        var threads = _config.SolverThreads;
        if (Ui.Slider("##threads", ref threads, 0, Environment.ProcessorCount, threads == 0 ? $"automatisch ({_solver.Threads})" : "%d Threads"))
        {
            _config.SolverThreads = threads;
            _changed = true;
        }
        var look = _config.LookAhead;
        if (Ui.Switch("Während der Animation vorausrechnen##look", ref look,
                "Solange eine Aktion im Spiel läuft, rechnet MeisterCraft die nächste Entscheidung für jeden möglichen Zustand schon aus " +
                "(wichtig bei Experten-Rezepten). Dann geht es ohne Wartezeit weiter. Kostet während des Craftens etwas mehr CPU."))
        {
            _config.LookAhead = look;
            _changed = true;
        }
        var next = _config.PrecomputeNextJob;
        if (Ui.Switch("Nächsten Auftrag vorab berechnen##nextjob", ref next,
                "Während ein Auftrag craftet, rechnet MeisterCraft schon die Rotation des nächsten Rezepts in der Warteschlange " +
                "(z. B. das Hauptstück einer Cosmic-Mission, während das Vorprodukt läuft). Der nächste Auftrag startet dann ohne Wartezeit."))
        {
            _config.PrecomputeNextJob = next;
            _changed = true;
        }
        Ui.EndCard();

        Ui.BeginCard($"{_id}.gear", FontAwesomeIcon.UserCog, "Ausrüstung",
            "„Automatisch“ erkennt Seelenkristall und Werkzeug aus der angelegten Ausrüstung. Beim Werkzeug misst MeisterCraft beim " +
            "ersten „Good“ nach, ob es +75 % oder +50 % Qualität gibt, und rechnet für dieses Werkzeug danach immer richtig.");
        AutoSegment("Spezialist (Seelenkristall)", _config.Specialist, v => _config.Specialist = v);
        AutoSegment("Prunk-/Kosmo-Werkzeug", _config.SplendorousTool, v => _config.SplendorousTool = v);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.actions", FontAwesomeIcon.Magic, "Aktionen");
        var b = _config.UseSpecialistActions;
        if (Ui.Switch($"{GameData.ActionName(CraftAction.HeartAndSoul)} / {GameData.ActionName(CraftAction.QuickInnovation)}##spec", ref b, "Nur für Spezialisten. Werden pro Craft höchstens einmal genutzt."))
        {
            _config.UseSpecialistActions = b;
            _changed = true;
        }
        b = _config.UseTrainedEye;
        if (Ui.Switch($"{GameData.ActionName(CraftAction.TrainedEye)} bei niedrigstufigen Rezepten##te", ref b, "Bringt sofort volle Qualität, wenn deine Stufe mindestens 10 über dem Rezept liegt (nicht bei Experten-Rezepten)."))
        {
            _config.UseTrainedEye = b;
            _changed = true;
        }
        Ui.EndCard();

        DrawBatch();
    }

    // ------------------------------------------------------------------ rotations for all recipes

    private void DrawBatch()
    {
        Ui.BeginCard($"{_id}.batch", FontAwesomeIcon.Cubes, "Rotationen für alle Rezepte",
            "Berechnet die Rotation für jedes Rezept, das du mit deiner Stufe craften kannst, und speichert sie. " +
            "Später startet jeder Craft dann ohne Rechenzeit. Rezepte, die schon gespeichert sind, werden übersprungen.");
        if (_batch.Running)
            DrawBatchProgress();
        else if (_batchConfirm)
            DrawBatchConfirm();
        else
            DrawBatchStart();
        Ui.EndCard();
    }

    private void DrawBatchStart()
    {
        Ui.Segmented($"{_id}.batchScope", ["Aktueller Job", "Alle Jobs"], ref _batchScope, Ui.S(240));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12));
        ImGui.TextColored(Ui.Muted, _batchScope == 0
            ? "Nur der Job, den du gerade trägst, mit deinen aktuellen Werten."
            : "Wechselt nacheinander zu jedem Handwerker mit Ausrüstungsset und rechnet mit dessen Werten. Am Ende geht es zurück zu deinem Job. " +
              "Nicht starten, während ICE läuft (die Jobwechsel kämen ihm in die Quere).");
        ImGui.PopTextWrapPos();

        var stats = PlayerStats.Current(_config);
        var reason = stats == null ? "Nicht eingeloggt."
            : _batch.Stopping ? "Die letzte Suche wird noch beendet"
            : _batchScope == 0 && !stats.IsCrafter ? "Wechsle zuerst auf einen Handwerker."
            : null;
        ImGui.BeginDisabled(reason != null);
        if (Ui.Button("Alle Rotationen berechnen##batchStart", null, Ui.S(260), FontAwesomeIcon.Calculator) && stats != null)
        {
            _batchConfirmText = ConfirmText(stats, _batchScope == 1);
            _batchConfirm = true;
        }
        ImGui.EndDisabled();
        if (reason != null)
        {
            ImGui.SameLine();
            ImGui.TextColored(Ui.Warn, reason);
        }

        ImGui.TextColored(Ui.Muted, $"Gespeicherte Rotationen: {_solver.CachedPlanCount:N0}");
        if (_batch.LastSummary is { } summary)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12));
            ImGui.TextColored(summary.StartsWith("Fertig") ? Ui.Good : Ui.Warn, summary);
            foreach (var note in _batch.Notes)
                ImGui.TextColored(Ui.Warn, note);
            ImGui.PopTextWrapPos();
        }
    }

    private string ConfirmText(CrafterStats stats, bool allJobs)
    {
        if (!allJobs)
        {
            var effective = _batch.WithConsumables(stats, out var food);
            var count = RotationBatch.RecipesFor(stats.JobId, stats.Level, stats.Specialist).Count;
            return $"{count:N0} Rezepte für {effective}" + (food ? " (mit eingestelltem Food/Pot)" : "") + ".";
        }
        var jobs = RotationBatch.UnlockedCrafters(stats.JobId);
        var total = jobs.Sum(j => RotationBatch.RecipesFor(j, PlayerStats.JobLevel(j), true).Count);
        var missing = jobs.Where(j => GameUi.FindGearset(j) < 0).Select(GameData.JobAbbreviation).ToList();
        return $"Etwa {total:N0} Rezepte für {jobs.Count} Jobs ({string.Join(", ", jobs.Select(GameData.JobAbbreviation))}). " +
               "Dafür wird nacheinander jedes Ausrüstungsset angelegt; ist das Rezeptbuch offen, wird es geschlossen." +
               (missing.Count > 0 ? $" Ohne Ausrüstungsset (wird übersprungen): {string.Join(", ", missing)}." : "");
    }

    private void DrawBatchConfirm()
    {
        var wrap = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - Ui.S(12);
        Ui.Icon(FontAwesomeIcon.ExclamationTriangle, Ui.Warn);
        ImGui.SameLine();
        ImGui.TextColored(Ui.Warn, "Wirklich alle Rotationen berechnen?");
        ImGui.PushTextWrapPos(wrap);
        ImGui.TextUnformatted(_batchConfirmText);
        ImGui.TextColored(Ui.Muted,
            (_batchScope == 1 ? "Je nach CPU und Werten etwa 10–30 Minuten pro Job, zusammen also eher Stunden. " : "Je nach CPU und Werten etwa 10–30 Minuten. ") +
            "Der Prozessor ist dabei ausgelastet (Threads siehe „Rechenleistung“ oben). " +
            "Craftet MeisterCraft in der Zeit, wird pausiert. Stoppen geht jederzeit, schon Berechnetes bleibt gespeichert.");
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if (Ui.Button("Ja, starten##batchYes", Ui.Good, Ui.S(150), FontAwesomeIcon.Play))
        {
            _batchConfirm = false;
            if (!_batch.Start(_batchScope == 1))
                Svc.Chat.PrintError("[MeisterCraft] Konnte nicht starten: nicht eingeloggt oder kein Handwerker freigeschaltet.");
        }
        ImGui.SameLine(0, Ui.S(8));
        if (Ui.Button("Abbrechen##batchNo", Ui.Muted, Ui.S(130), FontAwesomeIcon.Times))
            _batchConfirm = false;
    }

    private void DrawBatchProgress()
    {
        var (index, count, jobId) = _batch.Job;
        var (done, total) = _batch.JobProgress;
        var (solved, cached, failed) = _batch.Counts;
        var width = Math.Max(Ui.S(200), ImGui.GetContentRegionAvail().X - Ui.S(12));

        if (_batch.AllJobs)
        {
            Ui.Bar($"{_id}.batchAll", _batch.Fraction, new Vector2(width, Ui.S(18)), Ui.Accent,
                $"Job {index} / {count}" + (jobId != 0 ? $" · {GameData.JobAbbreviation(jobId)}" : ""), !_batch.Paused);
            ImGui.Spacing();
        }
        Ui.Bar($"{_id}.batchJob", total > 0 ? (float)done / total : 0, new Vector2(width, Ui.S(14)), Ui.ProgressBlue,
            total > 0 ? $"{done:N0} / {total:N0} Rezepte" : "Vorbereitung", !_batch.Paused);

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        if (_batch.Status.Length > 0)
            ImGui.TextColored(_batch.Paused ? Ui.Warn : Ui.Muted, _batch.Status);
        var (name, elapsed) = _batch.Current;
        if (name.Length > 0 && !_batch.Paused)
        {
            Ui.Spinner(ImGui.GetTextLineHeight() / 2, Ui.Accent);
            ImGui.SameLine();
            ImGui.TextUnformatted($"{name} · {elapsed.TotalSeconds:F1} s");
        }
        ImGui.TextColored(Ui.Muted, $"{solved:N0} neu berechnet · {cached:N0} schon gespeichert · {failed:N0} nicht machbar · " +
                                    $"läuft seit {Ui.Duration(DateTime.Now - _batch.Started)}");
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if (Ui.Button("Stoppen##batchStop", Ui.Bad, Ui.S(130), FontAwesomeIcon.Stop))
            _batch.Stop();
    }

    private void DrawExecution()
    {
        Ui.BeginCard($"{_id}.flow", FontAwesomeIcon.Route, "Ablauf");
        var b = _config.CraftIntermediates;
        if (Ui.Switch("Fehlende Vorprodukte automatisch zuerst craften##inter", ref b))
        {
            _config.CraftIntermediates = b;
            _changed = true;
        }
        b = _config.AutoSwitchGearset;
        if (Ui.Switch("Automatisch zum passenden Ausrüstungsset wechseln##gs", ref b))
        {
            _config.AutoSwitchGearset = b;
            _changed = true;
        }
        b = _config.ChatMessages;
        if (Ui.Switch("Fortschritt im Chat melden##chat", ref b))
        {
            _config.ChatMessages = b;
            _changed = true;
        }
        Ui.EndCard();

        Ui.BeginCard($"{_id}.timing", FontAwesomeIcon.Stopwatch, "Tempo", "Zusätzliche Pause nach jeder Aktion. Erhöhen, wenn Aktionen bei hoher Latenz verschluckt werden.");
        var delay = _config.ActionDelayMs;
        if (Ui.Slider("##delay", ref delay, 0, 1000, "%d ms"))
        {
            _config.ActionDelayMs = delay;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawBigOrders()
    {
        Ui.BeginCard($"{_id}.repair", FontAwesomeIcon.Wrench, "Selbstreparatur", "Vor jedem Craft wird der Zustand der Ausrüstung geprüft und bei Bedarf mit Dunkler Materie repariert.");
        var b = _config.AutoRepair;
        if (Ui.Switch("Automatisch reparieren##rep", ref b))
        {
            _config.AutoRepair = b;
            _changed = true;
        }
        ImGui.BeginDisabled(!_config.AutoRepair);
        var t = _config.RepairThresholdPercent;
        if (Ui.Slider("Reparieren ab##repT", ref t, 1, 99, "%d %%"))
        {
            _config.RepairThresholdPercent = t;
            _changed = true;
        }
        b = _config.StopWhenRepairFails;
        if (Ui.Switch("Anhalten, wenn die Reparatur nicht klappt##repStop", ref b, "Z. B. keine Dunkle Materie im Inventar oder Stufe zu niedrig für die Selbstreparatur."))
        {
            _config.StopWhenRepairFails = b;
            _changed = true;
        }
        ImGui.EndDisabled();
        Ui.EndCard();

        Ui.BeginCard($"{_id}.inv", FontAwesomeIcon.Box, "Inventar und Mengen");
        b = _config.StopWhenInventoryFull;
        if (Ui.Switch("Anhalten, wenn das Inventar voll ist##invFull", ref b))
        {
            _config.StopWhenInventoryFull = b;
            _changed = true;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Mengen im Solver eingeben als");
        ImGui.SameLine(0, Ui.S(12));
        var mode = _config.OrderInItems ? 0 : 1;
        if (Ui.Segmented($"{_id}.orderMode", ["Stück", "Crafts"], ref mode, Ui.S(180)))
        {
            _config.OrderInItems = mode == 0;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawMacros()
    {
        Ui.BeginCard($"{_id}.macro", FontAwesomeIcon.Scroll, "Makro-Format");
        var b = _config.MacroLock;
        if (Ui.Switch("/mlock an den Anfang##mlock", ref b))
        {
            _config.MacroLock = b;
            _changed = true;
        }
        b = _config.MacroEcho;
        if (Ui.Switch("/echo mit Ton am Ende##echo", ref b))
        {
            _config.MacroEcho = b;
            _changed = true;
        }
        var w = _config.MacroWaitBuff;
        if (Ui.Slider("<wait> für Buffs##wb", ref w, 1, 5, "%d s"))
        {
            _config.MacroWaitBuff = w;
            _changed = true;
        }
        w = _config.MacroWaitAction;
        if (Ui.Slider("<wait> für Synthese/Berührung##wa", ref w, 1, 5, "%d s"))
        {
            _config.MacroWaitAction = w;
            _changed = true;
        }
        Ui.EndCard();
    }

    private void DrawIce()
    {
        Ui.BeginCard($"{_id}.ice", FontAwesomeIcon.Satellite, "Ice's Cosmic Exploration",
            "ICE steuert das Craften über die Schnittstelle von Artisan. Ist Artisan deaktiviert, übernimmt MeisterCraft sie: ICE nimmt Missionen an und gibt sie ab, MeisterCraft craftet.");
        var b = _config.ArtisanIpcBridge;
        if (Ui.Switch("Artisan-Schnittstelle für ICE bereitstellen##ipc", ref b))
        {
            _config.ArtisanIpcBridge = b;
            _changed = true;
            _ipc.Refresh(b, force: true);
        }
        Ui.Dot(_ipc.Active ? Ui.Good : Ui.Warn, _ipc.Active);
        ImGui.SameLine();
        ImGui.TextColored(_ipc.Active ? Ui.Good : Ui.Warn, _ipc.StatusText);
        if (_ipc.LastCallText.Length > 0)
            ImGui.TextColored(Ui.Muted, $"Letzter Aufruf von ICE: {_ipc.LastCallText} ({_ipc.LastCall:HH:mm:ss})");
        if (_ipc.LastBusyQuery != default)
        {
            var ago = DateTime.Now - _ipc.LastBusyQuery;
            ImGui.TextColored(ago.TotalSeconds < 10 ? Ui.Good : Ui.Muted,
                ago.TotalSeconds < 10 ? "ICE fragt gerade den Status ab (läuft)." : $"ICE hat zuletzt vor {Ui.Duration(ago)} nachgefragt.");
        }
        if (Ui.Button("Neu verbinden##reconnect", null, 0, FontAwesomeIcon.Sync))
            _ipc.Refresh(_config.ArtisanIpcBridge, force: true);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.iceWatch", FontAwesomeIcon.ShieldAlt, "ICE-Wächter",
            "ICE wartet in seiner Hub-Runde (zurück zum Hub, Drohnen oder Shop kaufen, Relic abgeben, Reparatur, Rückweg zum Craftplatz) " +
            "ohne Zeitlimit und bleibt dort manchmal hängen. Steht ICE so lange in einem dieser Schritte, während MeisterCraft nichts zu tun hat, " +
            $"stoppt MeisterCraft ICE und startet es neu – wie von Hand, höchstens {IceWatchdog.MaxRestarts}× hintereinander.");
        b = _config.IceWatchdog;
        if (Ui.Switch("ICE neu anstoßen, wenn es hängt##iceWatch", ref b))
        {
            _config.IceWatchdog = b;
            _changed = true;
        }
        ImGui.BeginDisabled(!_config.IceWatchdog);
        var minutes = _config.IceWatchdogMinutes;
        if (Ui.Slider("Neu anstoßen nach##iceWatchMin", ref minutes, 2, 15, "%d min"))
        {
            _config.IceWatchdogMinutes = minutes;
            _changed = true;
        }
        ImGui.EndDisabled();
        if (_iceWatchdog.State is { } state)
        {
            var limit = TimeSpan.FromMinutes(_config.IceWatchdogMinutes);
            var long_ = _iceWatchdog.IceRunning && _iceWatchdog.IsWatched && _iceWatchdog.StateFor > limit / 2;
            Ui.Dot(!_iceWatchdog.IceRunning ? Ui.Muted : long_ ? Ui.Warn : Ui.Good, _iceWatchdog.IceRunning);
            ImGui.SameLine();
            ImGui.TextColored(long_ ? Ui.Warn : Ui.Muted, _iceWatchdog.IceRunning
                ? $"ICE: {state} seit {Ui.Duration(_iceWatchdog.StateFor)}" + (_iceWatchdog.Restarts > 0 ? $" · {_iceWatchdog.Restarts}× neu gestartet" : "")
                : "ICE läuft gerade nicht.");
        }
        else
        {
            ImGui.TextColored(Ui.Muted, "ICE nicht gefunden (nicht geladen oder ohne Schnittstelle).");
        }
        Ui.EndCard();
    }

    private void DrawAppearance()
    {
        Ui.BeginCard($"{_id}.look", FontAwesomeIcon.Palette, "Akzentfarbe");
        var dl = ImGui.GetWindowDrawList();
        var r = Ui.S(13);
        for (var i = 0; i < Ui.Accents.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine(0, Ui.S(10));
            var pos = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"##accent{_id}{i}", new Vector2(r * 2, r * 2), ImGuiButtonFlags.None))
            {
                _config.AccentIndex = i;
                Ui.Accent = Ui.Accents[i].Color;
                _changed = true;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(Ui.Accents[i].Name);
            var sel = Anim.To($"accent.{_id}.{i}", _config.AccentIndex == i ? 1f : 0f, 12f);
            var c = pos + new Vector2(r, r);
            dl.AddCircleFilled(c, r * (0.75f + 0.1f * sel), Ui.Col(Ui.Accents[i].Color));
            if (sel > 0.01f)
                dl.AddCircle(c, r, Ui.Col(new Vector4(1, 1, 1, sel)), 32, Ui.S(2));
        }
        ImGui.Spacing();
        Ui.Bar($"{_id}.preview", 0.35f + 0.3f * Anim.Pulse(4f), new Vector2(Ui.S(260), Ui.S(18)), Ui.Accent, "Vorschau", true);
        Ui.EndCard();

        Ui.BeginCard($"{_id}.windows", FontAwesomeIcon.WindowRestore, "Fenster und Animationen");
        var b = _config.ShowProgressWindow;
        if (Ui.Switch("Fortschrittsfenster beim Start automatisch öffnen##pw", ref b))
        {
            _config.ShowProgressWindow = b;
            _changed = true;
        }
        b = _config.ShowRecipeLogBar;
        if (Ui.Switch("Mengen-Leiste am Rezeptbuch##rlb", ref b, "Rechts neben dem Rezeptbuch des Spiels (auch Cosmic) erscheint eine Leiste: Menge wählen, „Max“, craften oder einreihen."))
        {
            _config.ShowRecipeLogBar = b;
            _changed = true;
        }
        b = _config.Animations;
        if (Ui.Switch("Animationen##anim", ref b, "Weiche Balken, gleitende Schalter und Seitenübergänge. Aus = alles springt sofort auf den neuen Wert."))
        {
            _config.Animations = b;
            Anim.Enabled = b;
            _changed = true;
        }
        Ui.EndCard();
    }

    // ------------------------------------------------------------------ helpers

    private void AutoSegment(string label, AutoToggle value, Action<AutoToggle> set)
    {
        var index = value switch { AutoToggle.On => 1, AutoToggle.Off => 2, _ => 0 };
        if (Ui.Segmented($"{_id}.{label}", ["Automatisch", "Ja", "Nein"], ref index, Ui.S(240)))
        {
            set(index switch { 1 => AutoToggle.On, 2 => AutoToggle.Off, _ => AutoToggle.Auto });
            _changed = true;
        }
        ImGui.SameLine(0, Ui.S(12));
        ImGui.AlignTextToFramePadding(); // centred on the control, not at its top
        ImGui.TextUnformatted(label);
    }
}

/// <summary>Stand-alone settings window (Dalamud's settings button and "/mcraft settings").</summary>
public sealed class SettingsWindow : Window
{
    private readonly SettingsPanel _panel;

    public SettingsWindow(SettingsPanel panel) : base("MeisterCraft – Einstellungen###MeisterCraftSettings", ImGuiWindowFlags.NoCollapse)
    {
        _panel = panel;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(620, 420), MaximumSize = new Vector2(2000, 2000) };
        Size = new Vector2(760, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private Theme.Pushed _theme;

    public override void PreDraw() => _theme = Theme.Push();

    public override void PostDraw() => Theme.Pop(_theme);

    public override void Draw() => _panel.Draw();
}
