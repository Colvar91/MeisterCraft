# MeisterCraft

![MeisterCraft](src/MeisterCraft/images/banner.png)

Dalamud-Plugin für FINAL FANTASY XIV (Dawntrail, Dalamud API 15): exakter Crafting-Solver mit
100 % Qualität, Makro-Erzeugung, automatischem Buff Food / Pots, Rezeptketten und vollständiger
Unterstützung für Cosmic Exploration – auch zusammen mit **Ice's Cosmic Exploration (ICE)**.

[Installation über Dalamud](#installation-über-dalamud) · [Colvar auf Ko-fi unterstützen](https://ko-fi.com/colvar)

## Installation über Dalamud

1. Öffne mit `/xlsettings` die Dalamud-Einstellungen und wechsle zu „Experimentell“.
2. Füge bei den benutzerdefinierten Plugin-Repositories diese Adresse hinzu und speichere die Einstellungen.

   ```text
   https://raw.githubusercontent.com/Colvar91/MeisterCraft/main/repo.json
   ```

3. Öffne `/xlplugins`, suche nach **MeisterCraft** und klicke auf „Installieren“.
4. Öffne das Plugin mit `/mcraft`. Falls du es schon als Dev-Plugin verwendest, deaktiviere diese Kopie vor der Installation.

## Was es kann

- **Deine Werte automatisch**: Kunstfertigkeit, Kontrolle, CP, Stufe, Spezialist (Seelenkristall),
  Prunk-/Kosmo-Werkzeug und ob Manipulation freigeschaltet ist, werden direkt aus dem Spiel gelesen.
  Ob dein Werkzeug bei „Good“ +75 % oder nur +50 % Qualität gibt, misst MeisterCraft beim ersten
  „Good“ nach und rechnet für dieses Werkzeug danach immer mit dem richtigen Wert.
- **Exakter Solver**: sucht die Rotation mit der höchsten Qualität (100 %, sofern mit deinen Werten
  möglich), danach mit den wenigsten Schritten und der kürzesten Dauer. Unterstützt alle Aktionen
  bis Stufe 100 inkl. der Spezialisten-Aktionen (Heart and Soul, Quick Innovation),
  Trained Perfection und **Stellar Steady Hand** aus Cosmic-Missionen.
  (Ingame und in den Makros stehen die Namen in deiner Spielsprache.)
- **Makros**: Die Rotation wird als Ingame-Makros (max. 15 Zeilen, Aktionsnamen in deiner
  Spielsprache) erzeugt und per Klick in die Zwischenablage kopiert.
- **Automatisches Craften**: Job/Ausrüstungsset wechseln, Rezept öffnen (normales Rezeptbuch oder
  Cosmic-Notizbuch), Synthese starten, Aktionen ausführen. Nach **jeder** Aktion wird der echte
  Zustand (Fortschritt, Qualität, Haltbarkeit, CP, Zustand) mit dem Plan verglichen:
  - Normaler Zustand und alles wie geplant → nächste Aktion des Plans.
  - Sonderzustände (Good, Excellent, Sturdy, Pliant, Malleable, Primed, Good Omen, Centered,
    Robust …) → jede mögliche Aktion wird unter dem echten Zustand bewertet (Branch-and-Bound mit
    dem Solver) und die beste genommen, z. B. Precise Touch oder Tricks of the Trade bei „Good“.
  - Weicht etwas ab → der Rest wird neu berechnet (dauert meist Millisekunden).
- **Buff Food, Pots, Handbücher**: im Tab „Food & Pots“ einstellen. Vor jedem Craft wird geprüft,
  ob der Buff noch aktiv ist bzw. noch genug Restzeit hat (Standard: 60 s). Wenn nicht, wird das
  Rezeptbuch kurz geschlossen, das Food/der Pot benutzt und weitergecraftet.
- **Rezeptketten**: Fehlen Zwischenprodukte, werden sie automatisch zuerst gecraftet
  (rekursiv, z. B. Vorprodukte von Cosmic-Missionen).
- **Materialwahl**: Das Spiel trägt von selbst nur NQ-Material ein. MeisterCraft füllt fehlende
  Plätze mit HQ-Material auf (z. B. das HQ-Vorprodukt aus dem Schritt davor) und rechnet die
  Startqualität aus HQ-Material gleich in die Rotation ein.
- **Rotationen werden gemerkt**: Jede gefundene Rotation wird gespeichert (auch über einen
  Neustart hinweg, Datei `rotations.json` im Konfigurationsordner des Plugins). Das gleiche Rezept
  mit den gleichen Werten wird nicht noch einmal berechnet.
- **Cosmic Exploration**: alle Handwerker-Missionen aller vier Gebiete (Sinus Ardorum, Phaenna,
  Oizys, Auxesia) mit Rezepten, Mengen, Vorprodukten und Ladungen der Stellaren Ruhigen Hand.
  „Aktive Mission abarbeiten“ craftet alles, was die Mission braucht, in der richtigen Reihenfolge.
  Ziel ist immer die maximale Punktzahl (siehe unten).
- **Jeder andere Content**: Himmelsstadt (Experten-Rezepte, Sammelobjekte), Raid-Food und
  -Tränke, Ausrüstung, Möbel … – einfach im Tab „Solver“ suchen.

## Großaufträge (z. B. 500 Pots)

**Direkt im Rezeptbuch des Spiels:** Rechts neben dem Rezeptbuch (auch dem Cosmic-Notizbuch) hängt
eine schmale Mengen-Leiste von MeisterCraft. Rezept anklicken, Menge wählen (Eingabe, −/+ oder Mausrad, mit
Strg in Zehnerschritten), **Max** nimmt so viel, wie das Material hergibt, und **„… × craften“**
startet. Daneben stehen der Materialstand, nötige Vorprodukt-Crafts und wie viele Stück du schon
hast. Während MeisterCraft craftet, zeigt die Leiste den Fortschritt mit Pause und Stopp. Ist rechts
kein Platz, erscheint sie links vom Rezeptbuch. Abschalten lässt sie sich in den Einstellungen unter
„Darstellung“.

**Danach Spiel beenden:** In der Leiste am Rezeptbuch und im Fortschrittsfenster gibt es den
Schalter „Danach Spiel beenden“. Ist er an und sind alle Aufträge fertig, startet ein Countdown von
30 Sekunden mit den Knöpfen „Abbrechen“ und „Jetzt beenden“ (abbrechen geht auch mit
`/mcraft stop`). Schon zu Beginn des Countdowns schließt MeisterCraft das Rezeptbuch; danach
beendet es das Spiel über „Spiel beenden“ aus dem Systemmenü, inklusive der Bestätigung. Hält ein Auftrag vorher an (Fehler,
Stopp, Pause), passiert nichts; wird er fortgesetzt und fertig, greift der Schalter danach. Kommen
während des Countdowns neue Aufträge dazu und starten, bricht er ab und das Spiel wird erst nach diesen beendet. Der
Schalter gilt nur für die aktuellen Aufträge und wird nicht gespeichert. Steuert ICE das Craften,
wird das Spiel nicht beendet.

Alternativ im Tab „Solver“ ein Rezept wählen, dann in der Karte **Auftrag**:

- Menge in **Stück** oder **Crafts** eingeben (bei Rezepten mit mehreren Stück pro Craft wird
  umgerechnet). **Max** setzt die Menge, die das Material im Inventar hergibt.
- Die **Materialliste** zeigt für den ganzen Auftrag, was benötigt wird, was da ist und was fehlt.
  Vorprodukte, die gecraftet werden, stehen mit ihrer Anzahl Crafts dabei. Die Liste wird jede
  Sekunde mit dem Inventar abgeglichen.
- **„… × craften“** startet den Auftrag, **„Nur einreihen“** hängt ihn an die Warteschlange.

Während des Auftrags läuft vor jedem Craft automatisch:
- Food/Pots/Handbücher auffrischen,
- **Selbstreparatur** mit Dunkler Materie, sobald die Ausrüstung unter die eingestellte Grenze
  fällt (Standard 10 %); klappt die Reparatur nicht, wird angehalten,
- Anhalten, wenn das Inventar voll ist.

## Oberfläche

Das Hauptfenster (`/mcraft`) beginnt mit einem **animierten Banner**, das direkt unter der
Titelleiste von Rand zu Rand reicht: Sternenhimmel mit wandernden Sternen, fließende Polarlichter in
der Akzentfarbe und ein schimmernder Titel. Links steht eine Schmiede: Ein Hammer schlägt im Takt
auf ein glühendes Werkstück auf dem Amboss, mit Funken bei jedem Schlag (während des Craftens
doppelt so schnell). Nach jedem fertigen Craft sprüht ein großer Funkenregen. Rechts zeigt das
Banner den Status (Klick öffnet das Fortschrittsfenster) und die Rechen-Anzeige, unten einen
Fortschrittsstreifen während des Craftens. Mit dem Pfeil oben rechts lässt es sich auf eine schmale
Leiste verkleinern.

Darunter wechselt eine **Navigationsleiste** mit gleitender Markierung zwischen den Seiten:
- **Solver**: links Rezeptsuche (mit Item-Icons), zuletzt gewählte Rezepte und manuelle Werte,
  rechts das Rezept mit Kennzahlen, der Rotation als Aktions-Icons aus dem Spiel, den Makros und
  dem Auftrag (Menge, „Max“, Materialliste).
- **Warteschlange**: Aufträge mit Fortschrittsbalken, der laufende Craft mit den nächsten
  Aktionen; die Anzahl offener Crafts steht als Zähler in der Navigation.
- **Cosmic**: aktive Mission, alle Missionen nach Gebiet, aufklappbar mit Rezepten, Punktestufen
  und Makros.
- **Food & Pots** und **Einstellungen**.

Alle Fenster nutzen dasselbe dunkle Design in der gewählten Akzentfarbe. Das Plugin-Icon für
`/xlplugins` liegt in `src/MeisterCraft/images/icon.png`; im Plugin selbst wird es nicht mehr
verwendet.

## Fortschrittsfenster und Rechen-Anzeige

Das **Fortschrittsfenster** (`/mcraft progress`) ist ein eigenständiges Panel. Es lässt sich an
eine beliebige Stelle ziehen (am Pfeilkreuz oben rechts oder an einer freien Fläche); die Position
wird gemerkt. Beim ersten Öffnen steht es rechts am Bildschirmrand, aus dem Bild geschoben wird es
automatisch zurückgeholt. Seine Breite richtet sich nach dem Inhalt (breiter sofort, schmaler erst
nach ein paar Sekunden, damit es nicht springt); lange Texte werden umgebrochen statt abgeschnitten.
Es öffnet sich beim Start eines Auftrags von selbst, auch wenn ICE das Craften startet. Es zeigt:
- das Item mit Status und Knöpfen für **„Nach diesem Craft pausieren“**, Stopp (bzw. Fortsetzen und
  Warteschlange leeren) und das Hauptfenster,
- einen Balken für den Auftrag (z. B. „1 / 5 Crafts · 20 %“), darunter einen schmalen Balken für die
  ganze Warteschlange,
- **Fortschritt** und **Qualität** des laufenden Crafts als Balken, dazu Zustand, Haltbarkeit und CP,
- einen **Countdown für den ganzen Auftrag** (alle Crafts, Vorprodukte eingerechnet) mit der
  voraussichtlichen Uhrzeit, zu der er fertig ist. Die Zeit wird aus der Rotation geschätzt
  (gemessen im Spiel: etwa 5,5 s pro Craft plus 2,05 s je Synthese/Berührung und 1,25 s je Buff,
  bei 150 ms Zusatzpause), mit jedem fertigen Craft an die echte Dauer angeglichen und läuft beim
  Craften in Echtzeit rückwärts. Neue Schätzungen werden über ein paar Sekunden übernommen statt
  zu springen,
- was MeisterCraft gerade tut oder berechnet,
- die nächsten Aktionen als Icons aus dem Spiel,
- Restzeit von Food und Pot, Zustand der Ausrüstung und Ø Qualität (Details beim Überfahren),
- bei einem Halt die Fehlermeldung und Knöpfe zum Fortsetzen.

Sind alle Aufträge erledigt, schließt sich das Panel zusammen mit dem Synthese-Fenster; die
Zusammenfassung (Anzahl, Dauer, Zielqualität) steht im Chat.

Die geschätzte Dauer steht auch schon vor dem Start da: im Tab „Solver“ in der Karte **Auftrag**
(sobald die Rotation berechnet ist) und in der Mengen-Leiste am Rezeptbuch (wenn für das Rezept
schon eine Rotation gespeichert ist).

Läuft ein Auftrag und ist das Panel offen, blendet sich die Mengen-Leiste am Rezeptbuch aus, damit
nichts doppelt erscheint.

Rechnet der Solver gerade (Rotation, Entscheidung bei einem Sonderzustand, Missions-Makros),
erscheint im Haupt- und im Fortschrittsfenster eine **Rechen-Anzeige** mit dem Rezept und der
bisherigen Rechenzeit.

## Einstellungen

Die Einstellungen (`/mcraft settings`, das Zahnrad in `/xlplugins` oder der Tab „Einstellungen“)
sind nach Themen sortiert: Solver, Ausführung, Großaufträge, Makros, ICE und Darstellung.
Food, Pots und Handbücher stellst du im eigenen Tab „Food & Pots“ des Hauptfensters ein.
Unter **Darstellung** lassen sich die Akzentfarbe wählen und die Animationen abschalten.

**Rotationen für alle Rezepte** (Einstellungen → Solver): Nach einer Bestätigung berechnet
MeisterCraft im Hintergrund die Rotation für jedes Rezept, das du mit deiner Stufe craften kannst,
und speichert sie (höchste Stufe zuerst; schon gespeicherte werden übersprungen). Danach startet
jeder Craft ohne Rechenzeit. Auf Stufe 100 sind das je nach Job 1 100–2 250 Rezepte, zusammen knapp
14 000. Fast die ganze Rechenzeit geht in Rezepte ab Stufe 90 und Cosmic-Rezepte; Rezepte darunter
dauern Millisekunden. Gemessen (Koch, Stufe 100, starke Werte): etwa 12 Minuten für den ganzen Job.
- **Aktueller Job**: nur der Job, den du trägst, mit deinen aktuellen Werten.
- **Alle Jobs**: legt nacheinander das Ausrüstungsset jedes Handwerkers an (ein offenes
  Rezeptbuch wird dafür geschlossen), rechnet mit dessen Werten und wechselt am Ende zurück.
  Handwerker ohne Ausrüstungsset werden übersprungen. Nicht starten, während ICE läuft.
- Eingestelltes Food und eingestellte Pots werden wie beim Craften eingerechnet. Ändern sich
  deine Werte später (neue Ausrüstung, anderes Food), passen die gespeicherten Rotationen nicht
  mehr und werden beim Craften wie gewohnt neu berechnet.
- Craftet MeisterCraft währenddessen, wird pausiert. Stoppen geht jederzeit; was schon berechnet
  ist, bleibt gespeichert. Gespeichert werden bis zu 40 000 Rotationen.

## Maximale Punktzahl bei Cosmic Exploration

- **Punkte = Qualität**: Die meisten Hauptstücke von Cosmic-Missionen werden wie Sammelobjekte bewertet.
  Es gibt drei Punktestufen (je nach Missionsrang z. B. ab 20/40/70 % oder 60/70/90 % der maximalen
  Qualität), in der höchsten Stufe steigen die Punkte bis zur **vollen Punktzahl bei 100 %**. Der
  Solver rechnet deshalb bei allen Cosmic-Rezepten auf 100 % Qualität. Die Stufen stehen im Tab
  „Cosmic Exploration“ bei jedem Hauptstück, die erreichte Stufe im Solver und nach jedem Craft im Chat.
- **Stellar Steady Hand**: Die Ladungen gelten für die ganze Mission, nicht pro Craft. Vorprodukte
  (zählen nicht für die Punkte) bekommen keine Ladung. Folgen noch weitere Stücke, wird nur so viel
  verbraucht, wie für 100 % nötig ist, und zwar für jedes Stück gleich viele: So bekommen alle Stücke
  dieselbe Rotation, und nach dem ersten Stück wird nichts mehr neu berechnet. Ist 100 % auch mit
  allen Ladungen nicht drin, bekommt jedes verbleibende Stück einen gleichen Anteil.
- **Mit ICE**: In ICE pro Mission als Abgabeziel *Gold* wählen und nicht den Level-Modus nutzen. Im
  Level-Modus schaltet ICE auf „nur fertigstellen“, dann zählt Geschwindigkeit statt Punkte.
- **Makros**: Im Tab „Cosmic Exploration“ erzeugt **„Makros erzeugen“** für eine Mission die Makros
  aller Crafts (Vorprodukte und jedes Hauptstück, mit der passenden Zahl an Ladungen) zum Kopieren.
  Beim automatischen Craften (selbst oder über ICE) braucht MeisterCraft keine Makros: Es führt die
  Aktionen direkt aus und reagiert auf Zustände wie „Good“, was Makros nicht können.

## Installation (als Dev-Plugin)

1. Paket bauen (siehe unten) oder den Ordner `src/MeisterCraft/bin/Release/MeisterCraft/` nehmen.
2. Im Spiel `/xlsettings` öffnen, Reiter *Experimental*, bei *Dev Plugin Locations* den
   vollständigen Pfad zu `src/MeisterCraft/bin/Release/MeisterCraft.dll` eintragen und speichern.
3. Im Plugin-Installer (`/xlplugins`) unter *Dev Tools* MeisterCraft aktivieren.
4. Mit `/meistercraft` (oder `/mcraft`) öffnen.

## Zusammenspiel mit ICE

ICE steuert das Craften ausschließlich über die Schnittstelle von Artisan. MeisterCraft stellt
genau diese Schnittstelle bereit, **sobald Artisan nicht geladen ist**:

1. Artisan in `/xlplugins` **deaktivieren** (nicht deinstallieren nötig).
2. MeisterCraft aktivieren. Unter „Einstellungen → Ice's Cosmic Exploration“ steht dann
   „aktiv – ICE crafted über MeisterCraft“.
3. ICE wie gewohnt starten. ICE nimmt Missionen an und gibt sie ab; MeisterCraft craftet mit
   100 % Qualität, kümmert sich um Food/Pots und Vorprodukte.

Bricht ein Craft mitten in der Synthese ab, übernimmt MeisterCraft die offene Synthese beim nächsten
Auftrag und macht sie zu Ende. Nach dem dritten Fehler in derselben Synthese (oder nach einem
Neuladen des Plugins) muss sie von Hand beendet werden; das steht dann im Chat. ICE-Aufträge,
Abbrüche und übersprungene Aufträge stehen im Dalamud-Log (`/xllog`).

ICE wartet ohne Zeitlimit, solange MeisterCraft „beschäftigt“ meldet. Jeder Wechsel dieser Meldung
steht deshalb im Log (`[IPC] IsBusy → …`), und unter „Einstellungen → ICE“ steht, wann ICE zuletzt
nachgefragt hat. Bleibt ICE stehen (z. B. nach einer Relic-Abgabe), zeigt das, auf welcher Seite es
hängt: Meldet MeisterCraft „nicht beschäftigt“ und ICE fragt nicht mehr nach, steckt ICE in einem
eigenen Schritt fest.

**ICE-Wächter** (Einstellungen → ICE, standardmäßig an): ICE arbeitet nach Missionen eine Hub-Runde
ab (zurück zum Hub, Drohnen oder Shop kaufen, Relic abgeben, Reparatur, Rückweg zum Craftplatz).
Keiner dieser Schritte hat ein Zeitlimit, und manchmal bleibt ICE darin stehen (Anzeige „HubReturn“,
„No mission“). Steht ICE länger als eingestellt (Standard 4 Minuten) in einem solchen Schritt,
während MeisterCraft nichts zu tun hat, stoppt MeisterCraft ICE über dessen eigene Schnittstelle und
startet es drei Sekunden später neu – genau wie von Hand. Das passiert höchstens dreimal
hintereinander; jede gecraftete Mission setzt den Zähler zurück. Hilft es nicht, steht ein Hinweis im
Chat. Neu gestartet wird nur auf einem Handwerker-Job und nicht während Ladebildschirm, Teleport oder
Kampf. In der Karte steht laufend, in welchem Zustand ICE gerade ist und seit wann.

Was ICE pro Rezept einstellt, wird übernommen: Food, Pot, Handbuch, Staffel-Handbuch und der
Leveling-Modus („Progress Only Solver“ → nur fertigstellen, ohne Qualität).

## Befehle

| Befehl | Wirkung |
| --- | --- |
| `/meistercraft` oder `/mcraft` | Fenster öffnen/schließen |
| `/mcraft craft 5` | das im Rezeptbuch gewählte Rezept 5× craften |
| `/mcraft mission` | aktive Cosmic-Mission komplett abarbeiten |
| `/mcraft stop` | anhalten (eine laufende Synthese bitte von Hand beenden); bricht auch „Danach Spiel beenden“ ab |
| `/mcraft pause` | nach dem laufenden Craft pausieren |
| `/mcraft start` | Warteschlange fortsetzen |
| `/mcraft clear` | anhalten und Warteschlange leeren |
| `/mcraft progress` | Fortschrittsfenster öffnen/schließen |
| `/mcraft settings` | Einstellungen öffnen/schließen |

## Hinweise

- **Rechenzeit**: Pro Rezept und Wertekombination dauert die erste Berechnung je nach Rezept und
  CPU etwa 1–10 Sekunden, bei schweren Cosmic-Expertenrezepten bis etwa 20 Sekunden (vor dem Start
  der Synthese). Danach wird die Rotation sofort aus dem Speicher genommen. Neu gerechnet wird nur,
  wenn sich deine Werte ändern (anderes Food, andere Ausrüstung) oder anderes HQ-Material eingesetzt
  wird.
  - **Nächster Auftrag vorab**: Während ein Auftrag craftet, rechnet MeisterCraft schon die Rotation
    des nächsten Rezepts in der Warteschlange (gleicher Job), z. B. das Hauptstück einer
    Cosmic-Mission, während das Vorprodukt läuft. Startqualität aus HQ-Vorprodukten, übrige
    Ladungen der Stellaren Ruhigen Hand und Werte werden dafür vorhergesagt. Stimmt eine Vorhersage
    nicht (z. B. anderes Food), wird beim Start wie bisher gerechnet. Abschaltbar unter
    Einstellungen → Solver → „Nächsten Auftrag vorab berechnen“.

  Während des Crafts gilt:
  - **Vorausrechnen**: Solange eine Aktion im Spiel läuft, rechnet MeisterCraft die nächste
    Entscheidung schon für jeden Zustand aus, den das Rezept haben kann (wahrscheinlichste zuerst).
    Kommt der Zustand, geht es meist ohne Wartezeit weiter. Abschaltbar unter Einstellungen →
    Solver → „Während der Animation vorausrechnen“.
  - **Zwischenspeicher**: Einmal getroffene Entscheidungen merkt sich MeisterCraft, bis das Spiel
    beendet oder das Plugin neu geladen wird. Gleiche Situationen in späteren Crafts desselben Rezepts kosten keine Rechenzeit.
  - **Zeitgrenze**: Eine Entscheidung dauert höchstens etwa 3 Sekunden. Danach nimmt MeisterCraft
    die beste bis dahin gefundene Lösung.
  - Gemessen bei schweren Cosmic-Expertenrezepten (Stufe 4/5) mit 2 Sekunden Animation pro Aktion:
    im Schnitt 1–3 Sekunden Wartezeit pro Craft statt vorher 5–11 Sekunden.
- **Nicht erreichbare 100 %**: Reichen deine Werte nicht, findet der Solver die höchstmögliche
  Qualität und meldet das im Chat.
- **Spielregeln**: Automatisierung durch Drittanbieter-Tools verstößt gegen die Nutzungsbedingungen
  von FINAL FANTASY XIV. Die Nutzung erfolgt auf eigenes Risiko.
- **Ingame testen**: Das Plugin ist gegen die echten Dalamud-Bibliotheken gebaut und die Daten
  (Rezepte, Missionen, Aktionen, Food) wurden gegen die Spieldateien geprüft. Die Fenstersteuerung
  (Rezeptbuch, Cosmic-Notizbuch, Synthese-Fenster) kann aber nur im laufenden Spiel getestet
  werden – bitte zuerst mit wenigen, günstigen Crafts ausprobieren.

## Selbst bauen

Voraussetzungen: .NET 10 SDK und eine Dalamud-Installation (XIVLauncher bzw. XIVLauncher.Core).
Unter Linux findet das Dalamud-SDK die Bibliotheken in `~/.xlcore/dalamud/Hooks/dev/`; sonst
`DALAMUD_HOME` auf den `Hooks/dev`-Ordner setzen.

```bash
dotnet build src/MeisterCraft/MeisterCraft.csproj -c Release
```

Das fertige Paket liegt danach in `src/MeisterCraft/bin/Release/MeisterCraft/latest.zip`.

## Tests

```bash
dotnet run -c Release --project tests/MeisterCraft.Solver.Tests
```

Simulator und Solver (69 Prüfungen): 12 Simulator-Prüfungen, 24 Referenzfälle aus raphael-rs
(exakte Qualität, Schritte, Dauer), Neuberechnungen mitten im Craft, Sonderzustand „Sturdy“ und die
„Muss-schlagen“-Suche für Entscheidungen.

```bash
dotnet run -c Release --project tests/MeisterCraft.DataCheck
```

Prüft die Plugin-Datenschicht gegen die installierten Spieldateien (nur lesend): Rezeptwerte,
Startqualität aus HQ-Materialien, alle Cosmic-Missionen, Aktions-IDs aller Jobs, Food/Pots,
Solver mit echten Rezepten und je 20 komplette Crafts mit zufälligen Zuständen (dauert einige
Minuten). Pfad zu `sqpack` optional als Argument. Mit `MC_PLAN=1` wird nur die Materialplanung
für einen Großauftrag (500 Crafts) geprüft.

## Lizenz und Danksagung

Simulator und Solver sind eine C#-Portierung von [raphael-rs](https://github.com/KonaeAkira/raphael-rs)
(Apache-2.0) – siehe `NOTICE` und `LICENSE-APACHE-2.0.txt`.
