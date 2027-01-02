# MonitorRotator

Windows 11-Anwendung mit C# und .NET 10 WinForms zum Drehen einzelner Monitore.

## Installation und Updates

Das Windows-Setup (`MonitorRotator-win-Setup.exe`) wird auf der [GitHub-Releases-Seite](https://github.com/paulpf/MonitorRotator/releases) veröffentlicht. Nach der Installation kann über **Nach Updates suchen** im Hauptfenster oder im Tray-Kontextmenü nach einer neueren Version gesucht werden. Vor dem Installieren wird um Bestätigung gebeten; danach startet die Anwendung mit der neuen Version neu.

Neue Installer und Updatepakete erzeugt der GitHub-Release-Workflow, sobald ein Versions-Tag im Format `vX.Y.Z` gepusht wird. Die Releases sind derzeit nicht code-signiert. SmartScreen kann deshalb warnen, und die intelligente App-Steuerung (Smart App Control) von Windows 11 kann die Anwendung blockieren. Die Signierung über SignPath ist vorbereitet, siehe [Code signing policy](#code-signing-policy).

## Starten

1. `MonitorRotator.csproj` in Visual Studio 2026 mit der .NET 10 Desktop-Workload öffnen.
2. Projekt erstellen und starten (F5).
3. Auf **Identifizieren** klicken und den gewünschten Monitor anhand des angezeigten Gerätenamens auswählen.

## Ausrichtung ändern

Standard-Hotkeys:

- **Hochformat:** `Strg+Umschalt+H`
- **Querformat:** `Strg+Umschalt+Q`
- **Hochformat, 180° gedreht:** `Strg+Umschalt+U`

Damit bleibt `AltGr+Q` auf deutschen Tastaturen für `@` frei. Bereits gespeicherte Hotkeys bleiben unverändert und lassen sich unter **Hotkeys einstellen** anpassen.

Die drei Ausrichtungen lassen sich außerdem über die Schaltflächen im Hauptfenster und direkt im Kontextmenü des Infobereich-Symbols auswählen. Die aktuelle Ausrichtung ist dort markiert.

Über **Hotkeys einstellen** im Hauptfenster lassen sich die drei globalen Hotkeys ändern. Bei **Übernehmen** prüft MonitorRotator doppelte Belegungen und ob Windows die neuen Kombinationen registrieren kann. Ist eine Kombination bereits belegt oder nicht verfügbar, erscheint eine Warnung und alle bisherigen Einstellungen bleiben unverändert.

Die Anwendung verändert nur das ausgewählte Display-Gerät. Ob eine bestimmte Drehung unterstützt wird, hängt vom Monitor und Grafiktreiber ab. Bei geänderter Verkabelung oder Dock-Konfiguration den Monitor erneut prüfen. Die Windows-Anzeigenummer muss nicht mit `DISPLAY1` oder `DISPLAY2` übereinstimmen.

## Infobereich und Autostart

- Schließen minimiert das Fenster in den Infobereich. Rechtsklick auf das Tray-Symbol > **Beenden** beendet die Anwendung.
- Zum automatischen Start beim Windows-Login die Option **Mit Windows starten (im Infobereich)** aktivieren.
- Dies legt einen Eintrag unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` an und startet die Anwendung mit `--tray` ohne geöffnetes Fenster.
- Das Tray-Symbol befindet sich neben der Uhr, eventuell hinter `^`.
- Zielmonitor und Hotkeys werden unter `%LOCALAPPDATA%\MonitorRotator\settings.json` gespeichert.
- Die Anwendung muss an einem dauerhaften Speicherort liegen; die EXE danach nicht verschieben.

## Code signing policy

Code signing through the SignPath Foundation is planned; current releases are not signed yet. Once the project has been accepted, the following applies:

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- Committers and reviewers: [paulpf](https://github.com/paulpf)
- Approvers: [paulpf](https://github.com/paulpf)

Privacy policy: This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. When the user selects **Nach Updates suchen**, the program contacts GitHub to look for a newer release; see the [GitHub Privacy Statement](https://docs.github.com/site-policy/privacy-policies/github-privacy-statement).

### Signierung einrichten (Maintainer)

1. Im SignPath-Projekt `MonitorRotator` das Trusted Build System „GitHub.com“ verknüpfen.
2. Die Artifact Configurations `app-files` und `setup` aus dem Ordner `.signpath` anlegen und die Signing Policy `release-signing` verwenden.
3. In GitHub das Secret `SIGNPATH_API_TOKEN` und danach die Variable `SIGNPATH_ORGANIZATION_ID` anlegen. Ohne die Variable entstehen weiterhin unsignierte Releases.
4. Bei jedem Release zwei Signieranfragen in SignPath freigeben: zuerst die Programmdateien, danach das Setup. Der Workflow wartet jeweils bis zu zwei Stunden.

## Lizenz

MonitorRotator steht unter der [MIT-Lizenz](LICENSE).
