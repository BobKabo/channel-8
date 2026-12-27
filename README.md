# Channel 8

[English](README.en.md)

Zeigt Bild und Ton einer Capture Card in einem Fenster oder im Vollbild, ohne OBS Studio. Gemacht für die AVerMedia Live Gamer ULTRA S (GC553Pro) und die Switch 2 unter Windows 11. Aufnehmen und Streamen kann Channel 8 nicht.

eyt hat die erste Testversion mit der eigenen Karte ausprobiert, sie lief. Was genau geprüft ist und was nicht, steht in [docs/abnahme.md](docs/abnahme.md).

## Installieren

1. **[Channel8-Setup.exe](https://github.com/BobKabo/channel-8/releases/latest)** bei der neuesten Version herunterladen und starten.
2. OBS und andere Programme schließen, die die Karte benutzen.

Gibt es eine neue Version, erscheint in der Leiste der Knopf **Update**. Einstellungen bleiben erhalten. Wer nichts installieren will, nimmt `Channel8-ohne-Installer.zip`, entpackt es ganz und startet `Channel8.exe`.

Beim ersten Start warnt Windows vielleicht mit „Der Computer wurde durch Windows geschützt“ (SmartScreen), weil das Programm nicht signiert ist. **Weitere Informationen**, dann **Trotzdem ausführen**.

Gibt die Konsole HDR aus, in den Einstellungen HDR auf „An“ stellen. Von selbst schaltet Channel 8 nicht um.

## Design

In den Einstellungen unter „Design“ stehen zwei zur Wahl: **eyt.to** und **Clippy**. Clippy ist dem Aussehen von [KevOnFires Clippy](https://github.com/KevOnFire/clip-manager) nachgebaut und lässt sich wie dort einstellen:

- **Farbverlauf** hinter Titelzeile, Leiste und Einstellungen: sieben Vorlagen oder zwei bis fünf eigene Farben, dazu Richtung und Stärke
- **Akzentfarbe** für Knöpfe, Schalter und Regler: passend zum Verlauf, die Farbe von Windows oder eine eigene
- **Aus Clippy übernehmen** holt die Farben aus einem installierten Clippy. Der Knopf erscheint nur, wenn es eins gibt

![Einstellungen mit dem Design Clippy](docs/design-clippy.png)

## Sprache

Deutsch und Englisch. Channel 8 nimmt die Sprache von Windows, umstellen geht in den Einstellungen unter „Sprache“. Protokoll und Bericht bleiben deutsch.

## Tasten

| Taste | Wirkung |
|---|---|
| Maus bewegen | Leiste zeigen |
| Mausrad, Pfeil hoch/runter | Lautstärke (mit Strg in 1er-Schritten) |
| M | Stumm |
| F11, F, Doppelklick | Vollbild |
| Esc | Einstellungen zu, Vollbild verlassen, beendet nie das Programm |
| Q | Quelle wählen |
| Strg + , | Einstellungen |
| F3 | Messwerte |
| F5 | Neu verbinden |

## Bauen

    dotnet test tests/Channel8.Tests
    dotnet publish src/Channel8.App -c Release -r win-x64 --self-contained -o publish
    pwsh build/obs-kern-holen.ps1 -Ziel publish
    ISCC.exe /DAppVersion=0.0.1 installer/Channel8.iss

Tests und Bauen gehen auch unter Linux, starten nur unter Windows. Ohne Karte: `Channel8.exe --demo`.

## Lizenz

GPL-2.0-only, siehe [LICENSE](LICENSE). Enthält Teile von OBS Studio und ObsKit.NET (GPL) sowie NAudio (MIT).
