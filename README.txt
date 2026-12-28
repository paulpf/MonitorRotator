MonitorRotator - Windows 11 / C# / .NET 10 WinForms

1. MonitorRotator.csproj in Visual Studio 2026 mit .NET 10 Desktop-Workload öffnen.
2. Projekt erstellen und starten (F5).
3. Auf "Identifizieren" klicken und den gewünschten Monitor anhand des angezeigten Gerätenamens auswählen.
4. Hochformat: Strg+Alt+H; Querformat: Strg+Alt+Q.
5. Schließen minimiert in den Infobereich; Rechtsklick auf Tray-Symbol > Beenden.

Die Auswahl wird unter %LOCALAPPDATA%\MonitorRotator\settings.json gespeichert.
Die Anwendung verändert nur das gewählte Display-Gerät.
Bei geänderter Verkabelung oder Dock-Konfiguration Monitor erneut prüfen.
Die Windows-Anzeigenummer muss nicht mit DISPLAY1/DISPLAY2 übereinstimmen.

Hinweis: In dieser Umgebung konnte das Projekt mangels Windows/.NET SDK nicht kompiliert oder unter Windows getestet werden.

Autostart und Infobereich:
- In der App "Mit Windows starten (im Infobereich)" aktivieren.
- Dies legt einen Eintrag unter HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run an.
- Beim Windows-Login startet das Programm mit --tray ohne offenes Fenster.
- Das Tray-Symbol ist im Infobereich neben der Uhr (eventuell hinter ^).
- Ein Klick auf X schließt nur das Fenster; Rechtsklick auf das Symbol > Beenden beendet die App.
- Die Anwendung muss an einem dauerhaften Speicherort liegen; EXE danach nicht verschieben.
