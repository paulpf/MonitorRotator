# MonitorRotator

Windows 11-Anwendung mit C# und .NET 10 WinForms zum Drehen einzelner Monitore.

## Starten

1. `MonitorRotator.csproj` in Visual Studio 2026 mit der .NET 10 Desktop-Workload öffnen.
2. Projekt erstellen und starten (F5).
3. Auf **Identifizieren** klicken und den gewünschten Monitor anhand des angezeigten Gerätenamens auswählen.

## Ausrichtung ändern

- **Hochformat:** `Strg+Alt+H`
- **Querformat:** `Strg+Alt+Q`
- **Hochformat, 180° gedreht:** `Strg+Alt+U`

Die drei Ausrichtungen lassen sich außerdem über die Schaltflächen im Hauptfenster und direkt im Kontextmenü des Infobereich-Symbols auswählen. Die aktuelle Ausrichtung ist dort markiert.

Die Anwendung verändert nur das ausgewählte Display-Gerät. Ob eine bestimmte Drehung unterstützt wird, hängt vom Monitor und Grafiktreiber ab. Bei geänderter Verkabelung oder Dock-Konfiguration den Monitor erneut prüfen. Die Windows-Anzeigenummer muss nicht mit `DISPLAY1` oder `DISPLAY2` übereinstimmen.

## Infobereich und Autostart

- Schließen minimiert das Fenster in den Infobereich. Rechtsklick auf das Tray-Symbol > **Beenden** beendet die Anwendung.
- Zum automatischen Start beim Windows-Login die Option **Mit Windows starten (im Infobereich)** aktivieren.
- Dies legt einen Eintrag unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` an und startet die Anwendung mit `--tray` ohne geöffnetes Fenster.
- Das Tray-Symbol befindet sich neben der Uhr, eventuell hinter `^`.
- Die Auswahl wird unter `%LOCALAPPDATA%\MonitorRotator\settings.json` gespeichert.
- Die Anwendung muss an einem dauerhaften Speicherort liegen; die EXE danach nicht verschieben.
