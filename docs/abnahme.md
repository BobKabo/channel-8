# Abnahme

Woran Channel 8 gemessen wird. „Nicht geprüft“ zählt nie als bestanden: Auf den Testrechnern gibt es weder Capture Card noch HDR-Monitor noch Tonausgabe.

- **Automatisch geprüft**: Unit-Test (Logik) oder UI-Test unter Windows (`build/ui-testen.ps1`). Gilt nur, wenn der letzte Lauf grün ist.
- **Am Gerät zu prüfen**: kann nur eyt mit GC553Pro und Switch 2.
- **Nicht geprüft**: weder noch, bewusst offen.

**Stand 26.12.2026**: Der erste Lauf unter Windows war grün: echter OBS-Kern ohne Karte, Oberfläche mit künstlicher Karte. Fenster nach 0,5 bis 1 s da, Beenden unter 0,2 s. Danach wurde der UI-Test verschärft (5-s-Grenzen, Pfad mit Umlauten, zweiter Start, Bericht, Stumm), diese Fassung lief noch nicht unter Windows. Mit der echten Karte ist noch nichts geprüft.

| Funktion | Kriterium | Automatisch geprüft | Am Gerät zu prüfen | Nicht geprüft |
|---|---|---|---|---|
| Start | Fenster nach höchstens 5 s da, Bild nach höchstens 5 s | Fenster (UI-Test, rot über 5 s) | Bild | |
| Fremder PC | läuft aus einem Ordner mit Leerzeichen und Umlauten, bringt OBS-Kern und Visual-C++-Laufzeit mit; zweiter Start holt das offene Fenster | UI-Test | Windows-Warnung beim ersten Start | installiertes OBS anderer Version, Smart App Control |
| Ohne Karte | Meldung „keine Karte“, kein Absturz, Beenden mit Exit-Code 0 | Selbsttest und UI-Test mit echtem OBS-Kern | | |
| Quelle | Karte wird gewählt, nie von selbst eine Webcam; Wechsel in höchstens 2 Klicks | Erkennung am Namen, Bedienung in der Demo | echte Gerätenamen | andere Karten als die GC553Pro |
| Format | 1080p60 läuft; 1080p120 und 1440p60 unkomprimiert, sofern die Karte sie meldet | Auswahl aus einer Liste nach Datenblatt | was die Karte wirklich meldet und liefert | 4K |
| HDR | Schalter „HDR: An“ nimmt P010 (bis 1080p60 oder 1440p30), Farben wie in OBS; bei „Aus“ kommt nie P010 | Formatwahl, Schalter (UI-Test) | Farben, HDR in der Konsole an/aus | HDR auf anderen Monitoren |
| Schwarzwert | „Auto“ zeigt Schwarz weder grau noch abgesoffen | | Testbild der Switch 2 | |
| Ton | Ton nach höchstens 5 s da, passt zur gewählten Karte | Zuordnung Bild zu Ton | hörbar, ohne Knacken | |
| Lautstärke | 0 bis 100 %, Stumm wirkt sofort, bleibt nach Neustart | Speichern und Bedienung | hörbar | |
| Ton-Drift | ±200 ppm über 4 h: Puffer bleibt stabil, kein Aussetzer | Simulation mit zwei Uhren | ein Abend, F3: Aussetzer 0 bis 2 | |
| Verzögerung | Median höchstens 5 ms über dem OBS-Vollbild (20 Messungen) | | filmen, siehe unten | |
| Bildfluss | verspätete Bilder unter 0,1 % in 30 min | | F3 | |
| Kabel ab/an | USB ab: „Karte weg“ nach höchstens 3 s, Bild nach dem Anstecken in höchstens 10 s, ohne Klick | Zustände und Wartezeiten (belegt: 1, 2, dann alle 5 s) | USB und HDMI einzeln | |
| Karte belegt | OBS hat die Karte: Meldung statt Schwarzbild; nach OBS-Ende Bild in höchstens 10 s | Zustände | mit OBS | andere Programme |
| Kein Signal | Konsole aus: Hinweis nach höchstens 5 s, Bild kommt von selbst wieder | Zustände | Switch 2 aus/an | |
| Standby | PC schläft und wacht auf: Bild und Ton in höchstens 15 s zurück | Zustände | ja | |
| Vollbild | Tasten und Doppelklick, Esc verlässt nur das Vollbild und beendet nie | UI-Test | zweiter Monitor, andere Skalierung | |
| Leiste | verschwindet ganz, liegt beim Spielen nie über dem Bild | Zeitlogik | Alltag | |
| Einstellungen | kaputte oder fehlende Datei: Standardwerte statt Absturz | Unit-Test | | |
| Bericht | enthält keinen Benutzernamen | Unit-Test, auch Seriennummer der Karte | Bericht kopieren, lesen | |
| Beenden | Prozess weg in höchstens 5 s, Karte danach frei für OBS | Exit-Code und Zeit (UI-Test, rot über 5 s, ohne Karte) | Karte frei | |

## Checkliste für eyt

GC553Pro an USB 3 (5 Gbit/s), Switch 2 am HDMI-Eingang, OBS geschlossen. ZIP ganz entpacken, `Channel8.exe` im neuen Ordner starten. Warnt Windows: „Weitere Informationen“, „Trotzdem ausführen“. Haken setzen oder kurz notieren, was passiert ist.

1. [ ] **Bild und Ton**: Programm öffnen, nichts einstellen. Bild und Ton sind nach 5 s da.
2. [ ] **HDR**: nur mit HDR-Monitor. An der Switch 2 und in Windows HDR einschalten, in den Einstellungen von Channel 8 HDR auf „An“. In der Leiste steht „HDR“, Farben sind nicht blass oder überstrahlt. Danach HDR in Channel 8 und an der Konsole auf „Aus“: normales Bild kommt wieder.
3. [ ] **Kabel und Konsole**: USB ab, 5 s warten, wieder an. Dann HDMI ab und an, dann die Konsole aus und an. Bild und Ton kommen ohne Klick zurück. Notieren, was ohne Signal zu sehen ist: unser „Kein Signal“ oder ein Bild der Karte.
4. [ ] **OBS parallel**: OBS mit der Karte öffnen, dann Channel 8. Es steht da, dass die Karte belegt ist. OBS schließen: Bild kommt von selbst.
5. [ ] **Standby**: PC schlafen legen, 1 min warten, aufwecken. Bild und Ton kommen zurück.
6. [ ] **Zweiter Monitor**: Fenster hinüberziehen, Vollbild. Es füllt den richtigen Monitor. Esc verlässt nur das Vollbild.
7. [ ] **Latenz** (aufwendig, gern zuletzt): Handy auf 240 fps, Controller und Bildschirm zusammen im Bild. 20-mal dieselbe Taste in einem Spiel ohne Netz drücken, einmal mit OBS-Vollbild, einmal mit Channel 8, gleiche Stelle und gleiches Format. Bilder zwischen Drücken und Reaktion zählen, mal 4,2 ms. Mittlere Werte (Median) vergleichen: Ziel höchstens 5 ms mehr als OBS.
8. [ ] **Ein Abend**: mindestens 2 h spielen. Danach F3: Aussetzer, verspätete Bilder und Neuverbindungen notieren. Läuft der Ton am Ende noch synchron?
9. [ ] **Bericht**: „Bericht kopieren“ drücken und hier einfügen, auch wenn alles gut war.
