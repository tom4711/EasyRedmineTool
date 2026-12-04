# Time Tracker for Redmine

[![CI](https://github.com/tom4711/TimeTrackerForRedmine/actions/workflows/ci.yml/badge.svg)](https://github.com/tom4711/TimeTrackerForRedmine/actions/workflows/ci.yml)
[![Download](https://img.shields.io/github/v/release/tom4711/TimeTrackerForRedmine?label=Download&color=2ea44f)](https://github.com/tom4711/TimeTrackerForRedmine/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/tom4711/TimeTrackerForRedmine/total?label=Downloads&color=2ea44f)](https://github.com/tom4711/TimeTrackerForRedmine/releases)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-12.2.0-7C3AED?logo=avalonia&logoColor=white)](https://avaloniaui.net/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Plattform-macOS%20%7C%20Windows%20%7C%20Linux%20%7C%20iPhone-blue)](https://avaloniaui.net/)

Desktop-Anwendung (macOS, Windows, Linux) und [iPhone-App](https://apps.apple.com/de/app/time-tracker-for-redmine/id6841851429) für **Redmine**: offene Tickets verwalten, Zeiteinträge schnell buchen und Arbeitszeiten auswerten — ohne Browser-Tab-Chaos. Funktioniert auch mit Easy-Redmine-Servern.

> Früher hieß das Projekt *EasyRedmineTool*. Alte GitHub-Links leiten automatisch hierher weiter. Projekt- und Einstellungsordner behalten den alten Namen (siehe [Konfiguration](#konfiguration)), damit bestehende Installationen ihre Daten behalten.

> **Hinweis:** API-Schlüssel und Einstellungen werden ausschließlich lokal im Benutzerverzeichnis gespeichert. Niemals Zugangsdaten in Code oder Git committen.

---

## Screenshots

### Ticketliste
Offene und zuletzt gebuchte Tickets in einer kompakten Tabelle, umschaltbar zwischen Alle, Favoriten und Mit Buchungen; Buchen springt direkt ins Formular.

![Ticketliste](docs/screenshots/tickets.png)

### Zeit buchen
Ticket links wählen, rechts mit Stunden-Chips, Aktivität, Datum und Kommentar buchen. Der gewählte Tag bleibt beim Ticketwechsel, und für diesen Tag stehen die schon gebuchten Tickets und Stunden.

![Zeit buchen](docs/screenshots/time-entries.png)

### Auswertung
Wochenbalken mit Ziel-Linie und Kennzahlen fürs Quartal; ein Klick auf eine Woche zeigt deren Tickets, ein Klick aufs Ticket springt zur Zeiteingabe.

![Auswertung](docs/screenshots/weekly-summary.png)

### Einstellungen
Basis-URL und API-Schlüssel hinterlegen und Verbindung testen, dazu Wochenziel und Standard-Aktivität — alles nur lokal im Benutzerverzeichnis.

![Einstellungen](docs/screenshots/settings.png)

### iPhone
Dieselbe Buchung für unterwegs: Favoriten, heutige Einträge, Tickets und Einstellungen, inklusive Sprache. Serienbuchung und Auswertung gibt es in der Desktop-App. Der API-Schlüssel liegt im Schlüsselbund.

[![Laden im App Store](https://tools.applemediaservices.com/api/badges/download-on-the-app-store/black/de-de?size=250x83)](https://apps.apple.com/de/app/time-tracker-for-redmine/id6841851429)

Aufbau und TestFlight: [docs/ios.md](docs/ios.md).

---

## Funktionen

| Bereich | Beschreibung |
|---------|--------------|
| **Ticketliste** | Offene und kürzlich gebuchte Tickets laden, nach ID ergänzen, in Redmine öffnen |
| **Favoriten** | Häufig genutzte Tickets markieren. Sie bleiben sichtbar, auch wenn die Liste mit einem anderen Zeitfilter neu geladen wird |
| **Zeit buchen** | Stunden, Aktivität, Datum und Kommentar buchen. Am gewählten Tag siehst du die schon gebuchten Tickets und Stunden; der Tag bleibt beim Wechsel des Tickets. „Heute gebucht“ in der Seitenleiste kommt aus Redmine |
| **Serienbuchung** | Mehrere Tage rückwirkend auf ein Ticket buchen, mit Kalender-Vorschau und Konflikterkennung (Desktop) |
| **Auswertung** | Quartalsübersicht nach Kalenderwochen mit Wochenziel-Linie, Kennzahlen und Stunden pro Ticket (Desktop) |
| **Sprache** | Deutsch und Englisch. Datum und Stunden folgen der gewählten Sprache |
| **Einstellungen** | Basis-URL, API-Schlüssel, Verbindungstest, Wochenziel, Standard-Aktivität, Sprache, Hell/Dunkel-Modus (persistiert) |

---

## Voraussetzungen

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Zugang zu einer Redmine-/Easy-Redmine-Instanz
- Persönlicher **API-Schlüssel** (Redmine: *Mein Konto → API-Zugangsschlüssel*)

---

## Schnellstart (Entwicklung)

```bash
git clone https://github.com/tom4711/TimeTrackerForRedmine.git
cd TimeTrackerForRedmine

dotnet restore EasyRedmineTool.slnx
dotnet build
dotnet test
dotnet run --project src/EasyRedmineTool.Desktop
```

Beim ersten Start öffnet sich die **Einstellungen**-Ansicht. Dort Basis-URL und API-Schlüssel eintragen, speichern und den Verbindungstest ausführen.

---

## Konfiguration

Alle Einstellungen liegen **nur im Benutzerverzeichnis** — nicht neben der Anwendung und nicht im Repository. Der Ordnername `EasyRedmineTool` stammt noch vom alten Projektnamen und bleibt bewusst so, damit Einstellungen und API-Schlüssel beim Update erhalten bleiben:

| Plattform | Pfad |
|-----------|------|
| **macOS** | `~/Library/Application Support/EasyRedmineTool/settings.json` |
| **Windows** | `%AppData%\EasyRedmineTool\settings.json` |
| **Linux** | `~/.config/EasyRedmineTool/settings.json` *(je nach System)* |

Gespeichert werden u. a.:

- Basis-URL der Redmine-Instanz
- API-Schlüssel
- Hell/Dunkel-Modus (`IsDarkMode`) und Oberflächensprache — bleiben über Neustarts erhalten
- Zwischengespeicherte Ticketliste
- Favoriten und Vorlage für den letzten Zeiteintrag

Die Ticketliste liegt in separaten, verbindungsbezogenen Dateien neben `settings.json`. Bestehende kombinierte Einstellungen werden beim Start automatisch migriert. Einstellungen verweisen auf einen vollständig geschriebenen Ticket-Snapshot; kleine Änderungen wie der Themewechsel schreiben die Ticketdatei nicht erneut.

Ein Wechsel von Server oder API-Schlüssel setzt die aktive Ticketliste, Favoriten und Zusatzfeldvorgaben zurück. Das gilt vorsichtshalber auch bei Schlüsselrotation, weil die App offline nicht feststellen kann, ob der neue Schlüssel zum selben Konto gehört. Nach dem Wechsel die Tickets erneut laden.

Bei beschädigten oder unlesbaren Einstellungen bleiben die Originaldateien erhalten und automatisches Speichern wird gesperrt. Die App zeigt einen Hinweis; die Datei muss wiederhergestellt und die Anwendung neu gestartet werden. Für eine Sicherung den gesamten Konfigurationsordner kopieren, damit Einstellungen und referenzierte Ticketdateien zusammenbleiben.

---

## Sicherheit

- Der API-Schlüssel wird **unverschlüsselt** in `settings.json` abgelegt.
- Die Datei gehört nur in dein Benutzerprofil — **nicht** in Cloud-Sync-Ordner oder Git.
- Verwende einen persönlichen Schlüssel mit den **minimal nötigen Rechten**.
- Nach Deinstallation bleibt `settings.json` erhalten, bis du sie manuell löschst.
- **Keine Secrets in ViewModels, Tests oder Commits** — nur Platzhalter wie `"secret"` in Unit-Tests.

---

## Architektur

```mermaid
graph TB
    subgraph Desktop["EasyRedmineTool.Desktop"]
        Views[Avalonia Views]
        DI[Dependency Injection]
    end

    subgraph Core["EasyRedmineTool.Core"]
        VM[ViewModels]
        SVC[Services]
        API[EasyRedmineApiClient]
    end

    Redmine[(Redmine REST API)]

    Views --> VM
    DI --> VM
    DI --> SVC
    VM --> SVC
    SVC --> API
    API --> Redmine
```

| Projekt | Rolle |
|---------|-------|
| `EasyRedmineTool.Desktop` | Avalonia-UI, Styles, Einstiegspunkt |
| `EasyRedmineTool.Mobile` | Gemeinsame Telefon-Oberfläche |
| `EasyRedmineTool.iOS` | iPhone-Host, nicht Teil der Solution (siehe [docs/ios.md](docs/ios.md)) |
| `EasyRedmineTool.Core` | ViewModels, Services, API-Client, Modelle |
| `EasyRedmineTool.Tests` | Unit-Tests für Kernlogik |
| `EasyRedmineTool.Desktop.Tests` | Avalonia-Headless-Tests für Layout, Binding und Virtualisierung |

**Tech-Stack:** Avalonia 12 · CommunityToolkit.Mvvm · Microsoft.Extensions.DependencyInjection / Http / Logging · Material Icons

---

## Tests

```bash
dotnet test EasyRedmineTool.slnx
```

Abgedeckt u. a.: asynchrone Einstellungen und Migration, Datums-Helfer (`RedmineDates`), vollständige API-Pagination, Cache-Invalidierung, Verbindungswechsel sowie Buchungs- und Bearbeitungszustände. Der Avalonia-Headless-Test prüft 500 Tickets, begrenztes Laden und den Erhalt von Eingaben beim Scrollen. Die Tests verwenden Fake-Dienste und führen keine echten Redmine-Buchungen aus.

---

## Git nach History-Rewrite

Wurde die Branch-Historie neu geschrieben (z. B. nach Entfernen versehentlich committeter Secrets), auf anderen Rechnern:

```bash
git fetch origin
git checkout main
git reset --hard origin/main
```

Lokale `settings.json` im Benutzerverzeichnis ist davon **nicht** betroffen.

---

## Release

Das neueste Paket liegt unter [Releases](https://github.com/tom4711/TimeTrackerForRedmine/releases/latest). Ein Release entsteht automatisch, wenn auf `main` ein Tag im Format `v*` gepusht wird (z. B. `v1.0.0`):

```bash
git checkout main
git pull origin main
git tag v1.0.0
git push origin v1.0.0
```

Der [Release-Workflow](.github/workflows/release.yml) führt Tests aus und veröffentlicht self-contained Pakete als GitHub Release:

| Plattform | Artefakt |
|-----------|----------|
| **Windows** | `TimeTrackerForRedmine-v*-win-x64.zip` |
| **macOS (Universal)** | `TimeTrackerForRedmine-v*-osx-universal.zip` |
| **Linux x64** | `TimeTrackerForRedmine-v*-linux-x64.tar.gz` |
| **Linux ARM64** | `TimeTrackerForRedmine-v*-linux-arm64.tar.gz` |

Vorab-Versionen (`v1.0.0-beta.1`) werden als Pre-Release markiert.

### Windows

ZIP entpacken und `EasyRedmineTool.Desktop.exe` starten.

### macOS

ZIP entpacken und `Time Tracker for Redmine.app` per Doppelklick starten (signiert, notarisiert und stapled).

```bash
unzip TimeTrackerForRedmine-v*-osx-universal.zip -d TimeTrackerForRedmine
open "TimeTrackerForRedmine/Time Tracker for Redmine.app"
```

Universal Binary: läuft auf Apple Silicon und Intel. Details zur Signierung: [docs/MACOS_SIGNING.md](docs/MACOS_SIGNING.md).

### Linux

```bash
mkdir -p TimeTrackerForRedmine
tar -xzf TimeTrackerForRedmine-v*-linux-x64.tar.gz -C TimeTrackerForRedmine
chmod +x TimeTrackerForRedmine/EasyRedmineTool.Desktop
./TimeTrackerForRedmine/EasyRedmineTool.Desktop
```

---

## Support

Fragen, Fehler und Wünsche bitte als [GitHub-Issue](https://github.com/tom4711/TimeTrackerForRedmine/issues) melden. Das gilt für die Desktop-App und die iPhone-App. Bitte gib dabei die App-Version, das Betriebssystem und die Schritte an, die zum Fehler führen. API-Schlüssel oder andere Zugangsdaten bitte nie in ein Issue schreiben.

---

## Weitere Dokumentation

- [Redmine Time-Entries API (Referenz)](docs/API-TimeEntries.md)
- [macOS-Signierung und Notarisierung](docs/MACOS_SIGNING.md)

---

## Lizenz

[MIT License](LICENSE) — Copyright © 2026 Thomas Menzl

Redmine ist eine Marke von Jean-Philippe Lang. Easy Redmine ist eine Marke der Easy Software Ltd. Dieses Projekt ist mit keinem der beiden verbunden.
