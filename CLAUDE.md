# Channel 8

Einfacher Windows-Viewer für die Capture Card von eyt: öffnen, Bild und Ton sind da. Ersetzt das OBS-Vollbild.
Oberfläche auf Deutsch und Englisch, Kommentare, Protokoll und Bericht auf Deutsch. Plan: https://claude.ai/artifact/LnGvTqD4Jdw8BEBxKkCFSm

## Gerät
AVerMedia Live Gamer ULTRA S (GC553Pro, USB 5 Gbit/s), Nintendo Switch 2, Windows 11. HDR nimmt die Karte nur bis 1080p60 oder 1440p30 auf (P010, Rec. 2100 PQ).
Unkomprimiert passen 1080p120, 1440p60 (NV12). 1440p120 und 4K60 vermutlich nur als MJPEG. Monitor noch unbekannt.

## Aufbau
- `src/Channel8.Logic` (net10.0, unter Linux testbar): Schnittstelle `ICaptureEngine`, Einstellungen, reine Logik. Kein Windows, kein OBS.
- `src/Channel8.App/Engine`: OBS-Kern über ObsKit.NET (Bild) und NAudio/WASAPI (Ton).
- `src/Channel8.App/Ui`, `Theme`: Oberfläche in WPF. Kennt nur `ICaptureEngine`.
- `Theme`: `Common.xaml` = gemeinsame Stile, `Eyt.xaml` und `Clippy.xaml` = je ein Design mit denselben Schlüsseln. `Designs.cs` tauscht sie im laufenden Programm, deshalb Design-Schlüssel immer per `DynamicResource`. Vorlagen nicht per `<StaticResource x:Key>` umbenennen, danach waren Knöpfe unsichtbar.
- Farben von „Clippy“: `ClippyLook` (Einstellung) → `ClippyPalette` (Logik, mit Tests) → `Designs.cs` (Pinsel). Titelzeile, Leiste und Tafel sind eigene Fenster und zeichnen über `Backdrop` je ihren Ausschnitt desselben Verlaufs, immer deckend. Bedient wird das in `Ui/ClippyOptions` und `Ui/ColorWheel`.
- Texte der Oberfläche immer in beiden Sprachen nebeneinander: im Code `T("Ton", "Sound")` (`Translation`), in XAML `{theme:Tr 'Ton', 'Sound'}`. Ein Test findet vergessene Texte in XAML.
- `tests/Channel8.Tests`: xunit für die Logik.
- `build/`: Skripte, OBS-Kern wird beim Bauen geladen (feste Version, Prüfsumme), nie verändert.
- `installer/`: Inno Setup, erzeugt `Channel8-Setup.exe`. `AppId` nie ändern.

## Versionen
Jeder grüne Push auf `main` (außer reine Doku) wird Release `0.<Laufnummer>.0` mit Installer und ZIP. `Updater.cs` fragt beim Start `releases/latest` ab, geht nur bei öffentlichem Repo.
Installiert wird nur auf Knopfdruck: Installer mit `/SILENT /UPDATE`, wartet auf den Mutex aus `App.xaml.cs`.

## Regeln
- Lizenz GPL-2.0-only (OBS, ObsKit.NET). Kein Code aus Clippys `src/ClipManager*` übernehmen, dort fehlt eine Lizenz. Vorlage ist nur `src/ClippyRekorder` (GPL). Das Design „Clippy“ ist KevOnFire/clip-manager nur nachgebaut, auch von dort nichts kopieren, auch nicht Logo und Bilder.
- Nicht in Version 1: Virtual Cam, Aufnahme, Streaming, Szenen, Filter, Verstärkung über 100 %.
- Bild nie durch WPF schicken. Über dem Bild liegt beim Spielen nichts, die Leiste ist ein eigenes deckendes Fenster und wird ganz versteckt.
- Kein automatischer Wechsel auf eine Webcam. Esc beendet nie das Programm.
- „Nicht geprüft“ zählt nie als bestanden. Ohne Capture Card sind Verzögerung, Treiber und HDR hier nicht prüfbar, das testet eyt.
- Bauen unter Linux: `dotnet build src/Channel8.App`, Tests: `dotnet test tests/Channel8.Tests`.
