# Channel 8

Zeigt Bild und Ton einer Capture Card in einem Fenster oder im Vollbild, ohne OBS Studio. Gemacht für die AVerMedia Live Gamer ULTRA S (GC553Pro) und die Switch 2 unter Windows 11. Aufnehmen und Streamen kann Channel 8 nicht.

Früher Stand: Mit einer echten Karte ist noch nichts geprüft. Was geprüft ist und was nicht, steht in [docs/abnahme.md](docs/abnahme.md).

## Starten

1. Auf GitHub unter **Actions** den letzten grünen Lauf öffnen und `Channel8-win-x64` herunterladen.
2. ZIP ganz entpacken und `Channel8.exe` starten. Installieren muss man nichts.
3. OBS und andere Programme schließen, die die Karte benutzen.

Beim ersten Start warnt Windows vielleicht mit „Der Computer wurde durch Windows geschützt“ (SmartScreen), weil das Programm nicht signiert ist. **Weitere Informationen**, dann **Trotzdem ausführen**.

Gibt die Konsole HDR aus, in den Einstellungen HDR auf „An“ stellen. Von selbst schaltet Channel 8 nicht um.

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

Tests und Bauen gehen auch unter Linux, starten nur unter Windows. Ohne Karte: `Channel8.exe --demo`.

## Lizenz

GPL-2.0-only, siehe [LICENSE](LICENSE). Enthält Teile von OBS Studio und ObsKit.NET (GPL) sowie NAudio (MIT).
