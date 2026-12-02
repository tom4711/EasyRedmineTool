# Oberflächensprache: Deutsch und Englisch

## Ziel

Die Desktop-App und die iPhone-App lassen sich auf Deutsch oder Englisch umstellen. Die Wahl gilt sofort, ohne Neustart, und ist auf beiden Plattformen dieselbe, weil die Texte im gemeinsamen Core liegen. Weitere Sprachen sollen später als zusätzliche Datei hinzukommen, ohne die Ansichten erneut umzubauen.

## Entscheidungen

Die Sprache ist eine eigene Einstellung, analog zum Hell/Dunkel-Modus in der Wirkung. Der Startwert folgt dem System: beginnt die Systemsprache mit `en`, ist die Oberfläche Englisch, sonst Deutsch. `de-DE`, `de-AT` und `de-CH` sind Deutsch. Nicht unterstützte Systemsprachen fallen auf Deutsch. Sobald ein Wert gespeichert ist, wird das System nicht mehr gefragt.

Datum und Stunden folgen der Oberflächensprache. Deutsch bleibt bei der heutigen Darstellung. Englisch nutzt die Kultur `en-GB`, das Datum aber das Muster `d MMM yyyy` (`2 Dec 2026`), nicht das kurze britische `02/12/2026`.

Die Texte liegen als eine JSON-Datei pro Sprache in Core. RESX-Satelliten scheiden aus, weil die iOS-App ahead-of-time kompiliert und solche Assemblies dort leicht fehlen. Jedes Label zu einer ViewModel-Property zu machen scheidet aus, weil eine neue Sprache dann an den Ansichten nichts ändern muss und der Katalog trotzdem nötig wäre.

## Umfang

Übersetzt wird jeder Text, den die App selbst erzeugt: Beschriftungen, leere Zustände, Dialoge, Fehlermeldungen, Fortschritt und Zusammenfassungen in den AXAML-Ansichten von Desktop und Mobile sowie in den ViewModels. Die Startmeldungen, die vor dem Laden der Einstellungen erscheinen (`Einstellungen werden geladen …` und die beiden Initialisierungsfehler), gehören dazu. Dafür gilt vor dem Laden der Datei schon die Systemregel oben.

Nicht übersetzt wird, was vom Redmine-Server kommt: Tickettitel, Aktivitäten, Status. README, übrige Docs und App-Store-Texte bleiben, wie sie sind. Die Stundeneingabe akzeptiert weiterhin Komma und Punkt; `TimeEntryHours` bleibt unverändert. API-Payloads und die gespeicherten Einstellungen bleiben bei der invarianten Kultur.

## Sprache anwenden

`AppSettings.UiLanguage` ist eine Zeichenkette, `"de"` oder `"en"`. Bei bestehenden Installationen ist sie leer.

`Resolve(systemCulture, savedId)` ist eine reine Funktion: eine bekannte gespeicherte Id gewinnt, eine leere Id folgt der Systemregel, eine unbekannte Id wird `de`. Der Startpfad nutzt nur diese Funktion.

`UiLanguage` im Core kennt die registrierten Sprachen. Jeder Eintrag hat Id, Anzeigenamen, `CultureInfo` und die Datums- und Stundenmuster. Die Anzeigenamen sind Eigennamen und stehen nicht im Übersetzungskatalog: `Deutsch` und `English`. Die Auswahlliste in den Einstellungen entsteht aus dieser Registrierung.

`Apply(languageId, persist)` setzt `CultureInfo.CurrentCulture` und `CurrentUICulture` auf `de-DE` oder `en-GB` und benachrichtigt die Oberfläche. Nur bei `persist: true` schreibt es die Id in die Einstellungen. `UiLanguage` liest die Datei nicht selbst; der Startpfad und das Einstellungs-ViewModel übergeben die Id. Eine unbekannte Id wird wie Deutsch behandelt. Ist `persist` gesetzt, wird sie als `de` zurückgeschrieben.

Ablauf beim Start, in `EasyRedmineTool.Desktop/App.axaml.cs` und `EasyRedmineTool.Mobile/App.axaml.cs` (die iOS-App nutzt die Mobile-App):

1. Bevor die Einstellungsdatei da ist, `Apply` mit der Systemregel und `persist: false`. Die Lade- und Fehlermeldung liest den Katalog dann schon in der passenden Sprache.
2. Nach `InitializeAsync` die gespeicherte Id mit `persist: false` anwenden, weil sie schon in der Datei steht. Ist sie leer, die Systemregel verwenden und mit `persist: true` speichern. Eine unbekannte Id wird mit `persist: true` auf `de` korrigiert.
3. Erst danach die ViewModels erzeugen, damit die erste Ansicht schon die endgültige Sprache zeigt.

Ein Wechsel in den Einstellungen ruft denselben `Apply`-Pfad auf dem UI-Thread auf. Es gibt keinen eigenen Thread-Wechsel.

## Formate

Eine Hilfe `UiFormats` ersetzt die festen `GetCultureInfo("de-DE")`-Aufrufe. Die Muster:

| Inhalt | Deutsch | Englisch |
|---|---|---|
| Datum | `dd.MM.yyyy` → `02.12.2026` | `d MMM yyyy` → `2 Dec 2026` |
| Kurzes Datum | `dd.MM.` → `02.12.` | `d MMM` → `2 Dec` |
| Wochentag mit Datum | `dddd, dd.MM.yyyy` | `dddd, d MMM yyyy` |
| Kurzer Wochentag | `ddd, dd.MM.` | `ddd, d MMM` |
| Stunden | `0.##` mit `de-DE` und Suffix ` h` → `7,5 h` | `0.##` mit `en-GB` und Suffix ` h` → `7.5 h` |

Wochentagsnamen kommen aus der gewählten Kultur. `KW {Woche}` wird ein normaler Katalogtext, auf Englisch `W {Woche}`.

Das gilt für jeden Text, den die Oberfläche anzeigt, auch dort, wo heute `InvariantCulture` nur zufällig ein deutsches Datum erzeugt (`TicketListItemViewModel`). Werte, die an die API gehen, bleiben invariant. Eingabefelder, die eine Stunden-Zahl zum Bearbeiten halten, bleiben bei der punktbasierten Schreibweise (`7.5`). Ein Sprachwechsel schreibt ein offenes Eingabefeld nicht um. Die Anzeige daneben (`7,5 h` bzw. `7.5 h`) läuft über `UiFormats`.

## Katalog

`de.json` und `en.json` liegen als eingebettete Ressourcen unter `src/EasyRedmineTool.Core/Localization/`. Die Schlüssel sind flach, zum Beispiel `settings.apiKey`. Platzhalter sind `{0}`, `{1}` und werden mit `string.Format` und der Kultur der aktiven Sprache eingesetzt. Deutsch ist die Quelle: `en.json` enthält dieselben Schlüssel.

JSON wird über einen source-generated `JsonSerializerContext` für `Dictionary<string, string>` gelesen, passend zum bestehenden AOT-Vorgehen in Core.

`UiText` hält die Wörterbücher und bietet:

- einen Indexer `this[string key]` für XAML
- `Get(key, args…)` für Sätze mit Platzhaltern
- `INotifyPropertyChanged` mit `Item[]`, damit Bindings nach einem Wechsel neu lesen
- ein schwaches `LanguageChanged`, damit zerstörte Zeilen-ViewModels die App nicht am Leben halten

Sichtbarer, gebundener Text aktualisiert sich sofort. Text, der schon als fertige Zeichenkette in einen Dialog kopiert wurde und nicht bindet, bleibt bis der Dialog neu aufgebaut wird.

Fehlt ein Schlüssel in der aktiven Sprache oder ist der Wert leer, gilt der deutsche Text. Fehlt er auch auf Deutsch, zeigt die Oberfläche den Schlüssel und wirft nicht. Eine JSON-Datei, die sich nicht lesen lässt, wird geloggt; die App startet mit dem verbleibenden Katalog und zeigt notfalls Schlüssel statt Texte.

XAML bindet so:

```xml
Text="{Binding [settings.apiKey], Source={x:Static loc:UiText.Instance}}"
```

Desktop und Mobile setzen kompilierte Bindings standardmäßig ein. Wenn der Compiler den String-Indexer ablehnt, wird die Kompilierung nur an diesen Bindings ausgeschaltet.

C# verwendet Schlüsselkonstanten, keine frei getippten Zeichenketten. Ein- und Mehrzahl sind zwei Schlüssel, und nur dort, wo der Satz sich wirklich ändert. Ein Plural-Framework gibt es nicht.

Jedes Objekt, an dem eine Bindung auf einen übersetzten oder formatierten Text hängt, abonniert `LanguageChanged` schwach und ruft `OnPropertyChanged(string.Empty)` auf. Das gilt für `ViewModelBase` und zusätzlich für `SeriesCalendarCellViewModel`, `TicketListItemViewModel`, `WeeklyChartBarViewModel`, `TicketShareRowViewModel` und `WeeklyTicketHoursDto`.

## Einstellung in der Oberfläche

Die Auswahl steht in den Einstellungen von Desktop und iPhone. Hell/Dunkel bleibt auf dem Desktop der Schalter in der Seitenleiste; das iPhone hat diesen Schalter nicht, deshalb ist die Sprache nicht an ihn gebunden.

Die Liste zeigt immer `Deutsch` und `English`, unabhängig von der gerade aktiven Sprache, damit man zurückschalten kann. Die Beschriftung des Feldes selbst kommt aus dem Katalog.

## Tests

In `EasyRedmineTool.Tests`:

- `de.json` und `en.json` haben dieselben Schlüssel.
- Jede Schlüsselkonstante und jeder in Desktop- und Mobile-AXAML gebundene Indexer-Schlüssel existiert in beiden Dateien. Der Test findet das Repo über das übergeordnete `EasyRedmineTool.slnx`.
- Ein fehlender englischer Schlüssel liefert den deutschen Text. Ein in beiden fehlender Schlüssel liefert den Schlüssel. Ein leerer Wert zählt als fehlend.
- Systemauflösung: `en-US` → `en`, `de-AT` → `de`, `fr-FR` → `de`. Eine gespeicherte Id gewinnt gegen das System. Eine unbekannte Id wird `de`.
- `UiFormats` formatiert den 2. Dezember 2026 als `02.12.2026` bzw. `2 Dec 2026` und `7.5` als `7,5 h` bzw. `7.5 h`.
- Ein lebendes ViewModel ändert ein betroffenes Label nach `Apply`, ohne neu erzeugt zu werden.
- `UiLanguage` wird über den bestehenden Einstellungsdienst gelesen und geschrieben.

## Abgrenzung

Keine dritte Sprache, kein Plural-Framework, kein neues NuGet-Paket, keine Übersetzung von Serverdaten und keine Übersetzung der Dokumentation.
