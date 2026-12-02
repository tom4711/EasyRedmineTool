# iOS-App (Vorschau)

Schlanke iPhone-Version für unterwegs: **Favoriten buchen**, **heutige Einträge** ansehen, bearbeiten und löschen,
**Tickets laden** und als Favorit markieren sowie die **Verbindung einrichten**. Serienbuchung und Auswertung gibt es
weiterhin nur in der Desktop-App.

| Buchen | Zeit buchen | Heute | Tickets | Einstellungen |
|---|---|---|---|---|
| ![](screenshots/ios/1-buchen.png) | ![](screenshots/ios/2-zeit-buchen.png) | ![](screenshots/ios/3-heute.png) | ![](screenshots/ios/4-tickets.png) | ![](screenshots/ios/5-einstellungen.png) |

## Aufbau

| Projekt | Inhalt | Baut auf |
|---|---|---|
| `src/EasyRedmineTool.Core` | API-Client, Services, ViewModels (gemeinsam mit Desktop) | jedem OS |
| `src/EasyRedmineTool.Mobile` | Avalonia-Oberfläche fürs Handy (Tab-Leiste, Buchungsformular) | jedem OS, läuft in CI |
| `src/EasyRedmineTool.iOS` | iOS-Einstieg, Keychain, Links öffnen, App-Icon | nur macOS mit Xcode |
| `tests/EasyRedmineTool.Mobile.Tests` | Headless-Tests der Handy-Oberfläche | jedem OS |

Das iOS-Projekt ist bewusst **nicht** in `EasyRedmineTool.slnx`, weil CI unter Linux baut und dort kein iOS-Workload existiert.

**API-Schlüssel:** liegt auf dem iPhone im Schlüsselbund (`AfterFirstUnlockThisDeviceOnly`), nicht in der
Einstellungsdatei. Er wird nicht über iCloud synchronisiert und nicht auf ein neues Gerät übertragen; dort fragt die App
ihn einmal neu ab, Wochenziel und Standard-Aktivität bleiben erhalten.

**Hinweis:** iOS erlaubt standardmäßig nur `https://`-Adressen (App Transport Security).

## Voraussetzungen

- macOS mit **Xcode 26** (das Avalonia-12-Paket zielt auf das iOS-26-SDK)
- .NET 10 SDK und der iOS-Workload: `sudo dotnet workload install ios`
- Apple-Developer-Konto; im Developer-Portal eine App-ID anlegen und in
  `src/EasyRedmineTool.iOS/EasyRedmineTool.iOS.csproj` als `ApplicationId` eintragen
  (Platzhalter: `com.tom4711.easyredminetool`)

## Im Simulator starten

```bash
dotnet build src/EasyRedmineTool.iOS -c Debug -p:RuntimeIdentifier=iossimulator-arm64 "-t:Build;Run"
```

## Auf dem eigenen iPhone

iPhone per Kabel verbinden, entsperren, Entwicklermodus aktivieren. Die Geräte-ID zeigt `xcrun devicectl list devices`.
Ohne `_DeviceName` baut `Run` nur und installiert nichts:

```bash
dotnet build src/EasyRedmineTool.iOS -c Debug -p:RuntimeIdentifier=ios-arm64 "-t:Build;Run" \
  "-p:CodesignKey=Apple Development: <Name> (<ID>)" \
  "-p:CodesignProvision=iOS Team Provisioning Profile: *" \
  -p:_DeviceName=<Geräte-ID>
```

Alternativ eine bereits gebaute App direkt installieren und starten:

```bash
xcrun devicectl device install app --device <Geräte-ID> src/EasyRedmineTool.iOS/bin/Debug/net10.0-ios/ios-arm64/EasyRedmineTool.iOS.app
xcrun devicectl device process launch --device <Geräte-ID> com.tom4711.easyredminetool
```

Das Wildcard-Profil „iOS Team Provisioning Profile: *“, das Xcode für das eigene Team anlegt, reicht für Entwicklungsbuilds;
eine eigene App-ID ist dafür nicht nötig.

Stürzt die App direkt nach dem Start ab und meldet die Konsole „Failed to load AOT module … cannot be found or it is out
of date“, liegen im Ausgabeordner noch AOT-Dateien eines älteren Builds. Dann `src/EasyRedmineTool.iOS/bin/Debug/net10.0-ios/ios-arm64`
und `src/EasyRedmineTool.iOS/obj/Debug/net10.0-ios/ios-arm64` löschen und neu bauen.

## TestFlight

1. In App Store Connect eine App mit derselben Bundle-ID anlegen.
2. Distribution-Profil (*App Store Connect*) für die Bundle-ID erstellen und herunterladen.
3. Bauen, jede Hochladung braucht eine neue `ApplicationVersion`:

   ```bash
   dotnet publish src/EasyRedmineTool.iOS -c Release \
     -p:ApplicationVersion=2 \
     -p:CodesignKey="Apple Distribution: <Name> (<Team-ID>)" \
     -p:CodesignProvision="<Name des Distribution-Profils>"
   ```

4. Die `.ipa` aus `src/EasyRedmineTool.iOS/bin/Release/net10.0-ios/ios-arm64/publish/` mit der App **Transporter**
   hochladen. Nach der Verarbeitung erscheint der Build in TestFlight; interne Tester brauchen keine Beta-Prüfung.

Für eine öffentliche App-Store-Veröffentlichung verlangt Apple zur Prüfung einen Demo-Zugang. Dafür hat die App einen
eingebauten **Demo-Modus**: In den Einstellungen tippt man auf „Demo starten“ (oder trägt als Adresse `demo` bzw.
`https://demo.invalid` und als API-Schlüssel `demo` ein). Die App zeigt dann Beispiel-Tickets und Zeiteinträge, und
Buchungen funktionieren wie gewohnt. Nichts davon geht an einen Server; Buchungen bleiben bis zum Schließen der App
erhalten. War schon eine Verbindung gespeichert, bleibt sie auf dem Gerät und lässt sich mit
„Vorherige Verbindung wiederherstellen“ zurückholen. Umgesetzt in `DemoRedmineApiClient` (Core), den `DemoAwareRedmineApiClient` für die Demo-Adresse statt des
echten Clients verwendet.

Vorschlag für die App-Review-Informationen in App Store Connect (Anmeldung erforderlich: aus; Notizen):

> This app connects to a user's own Redmine server via its REST API. For review, a built-in demo with sample data is
> available: open the app, go to "Einstellungen" (Settings, last tab) and tap "Demo starten". Alternatively enter the
> address "demo" and the API key "demo" and tap "Speichern". You can then browse tickets ("Tickets" tab), book time
> ("Buchen" button) and see today's entries ("Heute" tab). The demo runs entirely on the device.
