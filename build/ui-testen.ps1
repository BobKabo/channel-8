# Bedient Channel 8 unter echtem Windows über UI Automation: erst mit künstlicher Karte (--demo), dann einmal mit echtem OBS-Kern.
# Eine Karte, HDR und Tongeräte gibt es auf dem Testrechner nicht, das kann nur ein echter PC zeigen.
# Aufbau nach src/ClippyRekorder/aufnahme-testen.ps1 aus BobKabo/clip-manager (GPL-2.0).
# Aufruf: pwsh build/ui-testen.ps1 -Programm publish -Out artifacts
param(
    [Parameter(Mandatory)] [string] $Programm,
    [Parameter(Mandatory)] [string] $Out
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
$bilder = "$Out/bilder"
New-Item -ItemType Directory -Force $bilder | Out-Null
$Out = (Resolve-Path $Out).Path
$bilder = (Resolve-Path $bilder).Path
$exe = (Resolve-Path "$Programm/Channel8.exe").Path
$daten = "$env:LOCALAPPDATA/Channel8"
$echteDatei = "$daten/einstellungen.json"
$demoDatei = "$daten/einstellungen-demo.json" # wie in App.xaml.cs
$script:fehler = 0
$script:app = $null

function Notiz([string] $text) { Write-Host $text; Add-Content "$Out/ergebnis.txt" $text -Encoding utf8 }
function Pruefe([bool] $ok, [string] $was) {
    if ($ok) { Notiz "OK     $was" } else { Notiz "FEHLER $was"; $script:fehler++ }
}
function Warte([scriptblock] $bis, [double] $sekunden = 5) {
    $ende = [DateTime]::UtcNow.AddSeconds($sekunden)
    do { if (& $bis) { return $true }; Start-Sleep -Milliseconds 100 } while ([DateTime]::UtcNow -lt $ende)
    return $false
}

Add-Type -Namespace Test -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, int data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr window);
'@
$breite = [Test.Win]::GetSystemMetrics(0)
$hoehe = [Test.Win]::GetSystemMetrics(1)

function Foto([string] $name) {
    # Ohne Desktop oder bei gesperrtem Bildschirm geht das nicht. Dann fehlt nur das Bild, geprüft wird trotzdem
    try {
        $bild = [Drawing.Bitmap]::new($breite, $hoehe)
        $g = [Drawing.Graphics]::FromImage($bild)
        $g.CopyFromScreen(0, 0, 0, 0, $bild.Size)
        $bild.Save("$bilder/$name.png")
        $g.Dispose(); $bild.Dispose()
    } catch { Notiz "       Kein Foto ${name}: $($_.Exception.Message)" }
}
function Taste([byte] $taste) {
    [Test.Win]::keybd_event($taste, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60
    [Test.Win]::keybd_event($taste, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 300
}

$uia = [Windows.Automation.AutomationElement]
function Bedingung($eigenschaft, $wert) { [Windows.Automation.PropertyCondition]::new($uia::$eigenschaft, $wert) }

# Leiste, Tafel und Menüs sind eigene Fenster, deshalb wird in allen Fenstern des Prozesses gesucht
function Finde([string] $id) {
    try {
        foreach ($f in $uia::RootElement.FindAll('Children', (Bedingung ProcessIdProperty $script:app.Id))) {
            if ($f.Current.AutomationId -eq $id) { return $f }
            $treffer = $f.FindFirst('Descendants', (Bedingung AutomationIdProperty $id))
            if ($treffer) { return $treffer }
        }
    } catch [Windows.Automation.ElementNotAvailableException] { } # Fenster ging beim Suchen zu
    return $null
}
function Hole([string] $id, [double] $sekunden = 5) {
    $script:element = $null
    Warte { $script:element = Finde $id; $null -ne $script:element } $sekunden | Out-Null
    if (-not $script:element) { throw "$id nicht gefunden" }
    return $script:element
}
function Druecke([string] $id) {
    $e = Hole $id
    $p = $null
    if ($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern, [ref] $p)) { $p.Invoke() }
    else { throw "$id lässt sich nicht bedienen" }
    Start-Sleep -Milliseconds 400
}
# Auswahl und Häkchen mit der Maus, wie der Nutzer. Dafür müssen sie zu sehen sein, auf dem kleinen Bildschirm passt die Tafel nicht ganz
function Klicke([string] $id) {
    $e = Hole $id
    $tafel = (Hole SettingsWindow).FindFirst('Descendants', (Bedingung IsScrollPatternAvailableProperty $true))
    foreach ($prozent in $null, 0, 25, 50, 75, 100) {
        if ($null -ne $prozent) {
            $tafel.GetCurrentPattern([Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent([Windows.Automation.ScrollPattern]::NoScroll, $prozent)
            Start-Sleep -Milliseconds 200
        }
        # Die Mitte zählt: Halb verdeckt träfe der Klick die Leiste darunter
        $mitte = $e.Current.BoundingRectangle.Y + $e.Current.BoundingRectangle.Height / 2
        $sicht = $tafel.Current.BoundingRectangle
        if (-not $e.Current.IsOffscreen -and $mitte -gt $sicht.Top + 4 -and $mitte -lt $sicht.Bottom - 4) { break }
    }
    $r = $e.Current.BoundingRectangle
    [Test.Win]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 100
    [Test.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [Test.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}
function Gespeichert([string] $feld) { if (Test-Path $demoDatei) { (Get-Content $demoDatei -Raw | ConvertFrom-Json).$feld } }
function Regler([string] $id) { (Hole $id).GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern) }
function FensterGroesse() { (Hole MainWindow).Current.BoundingRectangle }
function IstVollbild() { $r = FensterGroesse; $r.Width -ge $breite -and $r.Height -ge $hoehe -and $r.X -le 0 -and $r.Y -le 0 }
function MausBewegen() {
    $r = FensterGroesse
    $x = [int]($r.X + $r.Width / 2); $y = [int]($r.Y + $r.Height / 3)
    foreach ($i in 0..5) {
        [Test.Win]::SetCursorPos($x + $i * 12, $y) | Out-Null
        [Test.Win]::mouse_event(1, 1, 0, 0, [UIntPtr]::Zero) # echte Bewegung, SetCursorPos allein zählt nicht überall
        Start-Sleep -Milliseconds 30
    }
}
# Ein echter Klick ins Bild holt das Fenster nach vorne, wie beim Nutzer. Immer woanders, zwei an einer Stelle wären ein Doppelklick (Vollbild)
$script:klick = 0
function NachVorne() {
    $r = FensterGroesse
    $script:klick = ($script:klick + 1) % 5
    [Test.Win]::SetCursorPos([int]($r.X + $r.Width * (0.4 + 0.04 * $script:klick)), [int]($r.Y + $r.Height * 0.25)) | Out-Null
    [Test.Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [Test.Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}
# Die Leiste geht nach 2 s von selbst weg: Maus bewegen und sofort zugreifen, bei Pech nochmal
function LeisteHole([string] $id) {
    foreach ($versuch in 1..4) {
        MausBewegen
        if (Warte { $null -ne (Finde $id) } 1) { return (Finde $id) }
    }
    throw "$id nicht gefunden, die Leiste kommt nicht"
}
function LeisteDruecke([string] $id) { LeisteHole $id | Out-Null; Druecke $id }

function Starte([string[]] $schalter) {
    $a = @{ FilePath = $exe; PassThru = $true }
    if ($schalter) { $a.ArgumentList = $schalter }
    $script:app = Start-Process @a
    $null = $script:app.Handle # sonst fehlt später der Exit-Code
    $uhr = [Diagnostics.Stopwatch]::StartNew()
    $da = Warte { $null -ne (Finde MainWindow) } 20
    Pruefe $da "Fenster da nach $([int]$uhr.ElapsedMilliseconds) ms ($schalter)"
    if (-not $da) { throw "kein Fenster$(if ($script:app.HasExited) { ', Programm endete mit {0} (0x{0:X8})' -f $script:app.ExitCode })" }
    NachVorne
}
function Beende([string] $was) {
    if (-not $script:app) { return } # ließ sich nicht starten, der Fehler steht schon da
    if (-not $script:app.HasExited) {
        try { (Hole MainWindow).GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close() }
        catch { Notiz "       Schließen: $($_.Exception.Message)" }
    }
    $uhr = [Diagnostics.Stopwatch]::StartNew()
    $zu = $script:app.WaitForExit(10000)
    Pruefe $zu "${was}: Programm ist nach dem Schließen weg ($($uhr.ElapsedMilliseconds) ms)"
    if ($zu) { Pruefe ($script:app.ExitCode -eq 0) "${was}: Exit-Code $($script:app.ExitCode)" }
    else { $script:app.Kill(); $script:app.WaitForExit() }
}
# Jeder Start beginnt ein neues Protokoll und nur das davor bleibt liegen, deshalb gleich sichern
function PruefeProtokoll([string] $was) {
    if (-not (Test-Path "$daten/protokoll.txt")) { return }
    $kopie = "$Out/protokoll-$was.txt"
    Move-Item "$daten/protokoll.txt" $kopie -Force
    $schlecht = @(Select-String $kopie -Pattern 'Absturz|Exception|Fehler im|startet nicht|gescheitert|nicht sauber')
    Pruefe ($schlecht.Count -eq 0) "${was}: keine Fehler im Protokoll"
    $schlecht | Select-Object -First 20 | ForEach-Object { Notiz "       $($_.Line)" }
}
# Ein Fehler in einem Abschnitt darf die anderen nicht verhindern
function Abschnitt([string] $name, [string[]] $schalter, [scriptblock] $tue) {
    Notiz "== $name"
    $script:app = $null
    try { Starte $schalter; & $tue }
    catch { Pruefe $false "${name}: $($_.Exception.Message) (Zeile $($_.InvocationInfo.ScriptLineNumber))"; Foto "fehler-$name" }
    finally { Beende $name; PruefeProtokoll $name }
}

# Festes Fenster, denn der Testrechner hat einen kleinen Bildschirm (1024x768)
Remove-Item $daten -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $daten | Out-Null
$fenster = '{ "WindowLeft": 30, "WindowTop": 30, "WindowWidth": 940, "WindowHeight": 640 }'
$fenster | Set-Content $echteDatei, $demoDatei -Encoding utf8NoBOM

# Zuerst der echte Kern: Lädt er nicht, ist alles andere egal. Ohne Karte muss genau das dastehen, was eyt ohne Karte sieht
Abschnitt 'echter-kern' @() {
    $da = Warte { $t = Finde StateTitle; $t -and $t.Current.Name -eq 'KEINE KARTE' } 20
    $t = Finde StateTitle
    Foto '0-echter-kern'
    Pruefe $da "Ohne Karte steht da: $(if ($t) { $t.Current.Name } else { 'nichts' })"
    Start-Sleep 3
    Pruefe (-not $script:app.HasExited) 'Läuft weiter'

    # Auf dem Testrechner gibt es vieles schon. Zählt nur, wenn es aus unserem Ordner kommt, sonst fehlt es im ZIP
    $script:app.Refresh()
    $geladen = @{}
    foreach ($m in $script:app.Modules) { $geladen[$m.ModuleName] = $m.FileName }
    $ordner = Split-Path $exe
    foreach ($dll in 'obs.dll', 'libobs-d3d11.dll', 'win-dshow.dll', 'avcodec-62.dll', 'w32-pthreads.dll') {
        Pruefe ("$($geladen[$dll])" -like "$ordner\*") "$dll geladen: $($geladen[$dll])"
    }
    foreach ($dll in 'libobs-winrt.dll', 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll') { Notiz "       ${dll}: $($geladen[$dll])" }
}
$log = "$Out/protokoll-echter-kern.txt"
Pruefe ((Test-Path $log) -and (Get-Content $log -Raw) -match 'OBS-Kern \d+\.\d+') 'OBS-Kern wurde geladen'

Abschnitt 'demo' @('--demo') {
    # Erst warten, bis die Leiste vom Start weg ist, sonst beweist der Test nichts
    [Test.Win]::SetCursorPos($breite - 1, $hoehe - 1) | Out-Null
    Pruefe (Warte { $null -eq (Finde BarWindow) } 8) 'Leiste verschwindet nach dem Start'
    MausBewegen
    Pruefe (Warte { $null -ne (Finde BarWindow) } 3) 'Mausbewegung zeigt die Leiste'
    Foto '1-bild-mit-leiste'
    [Test.Win]::SetCursorPos($breite - 1, $hoehe - 1) | Out-Null
    Pruefe (Warte { $null -eq (Finde BarWindow) } 6) 'Leiste verschwindet nach Ruhe'
    Foto '2-bild-ohne-leiste'

    LeisteDruecke SettingsButton
    Hole SettingsWindow | Out-Null
    Start-Sleep -Milliseconds 500; Foto '3-einstellungen'
    Start-Sleep 3
    Pruefe ($null -ne (Finde BarWindow)) 'Offene Einstellungen halten die Leiste'

    (Regler VolumeSlider).SetValue(35)
    Pruefe (Warte { (Hole VolumeText).Current.Name -match '35' } 2) "Lautstärke steht auf $((Hole VolumeText).Current.Name)"
    Druecke MuteButton; Foto '4-stumm'; Druecke MuteButton
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 35) 'Stumm ändert die Lautstärke nicht'

    foreach ($id in 'ScaleOneToOne', 'ScaleFill', 'HdrOn', 'BlackFull') { Klicke $id }
    (Regler DelaySlider).SetValue(50)
    # Gespeichert wird eine halbe Sekunde nach der letzten Änderung
    Pruefe (Warte { (Gespeichert Scale) -eq 'Fill' -and (Gespeichert Hdr) -eq 'On' -and (Gespeichert BlackLevel) -eq 'Full' -and
        (Gespeichert AudioDelayMs) -eq 50 } 3) 'Bild, HDR, Schwarzwert und Verzögerung werden gespeichert'
    foreach ($id in 'ScaleFit', 'BlackAuto') { Klicke $id } # HDR bleibt an, der Neustart braucht es
    Klicke StatsBox
    Pruefe (Warte { $null -ne (Finde StatsNote) } 2) 'Messwerte erscheinen'
    Foto '5-messwerte'; Klicke StatsBox
    Druecke FormatButton; Hole Mode_Auto | Out-Null; Foto '6-formate'; Druecke Mode_Auto
    Druecke CopyReportButton
    Druecke ClosePanelButton
    Pruefe (Warte { $null -eq (Finde SettingsWindow) } 2) 'Einstellungen gehen zu'

    LeisteDruecke SourceButton
    Hole Video_Auto | Out-Null; Foto '7-quellen'
    Druecke Video_0
    Pruefe (Warte { (Gespeichert VideoDeviceId) -eq 'demo-karte' } 3) 'Quelle gewählt und gespeichert'

    $vorher = FensterGroesse
    LeisteDruecke FullscreenButton
    Pruefe (Warte { IstVollbild } 3) 'Vollbild füllt den Monitor'
    Start-Sleep 1; Foto '8-vollbild'
    NachVorne; Taste 0x1B
    Pruefe (Warte { -not (IstVollbild) } 3) 'Esc verlässt das Vollbild'
    $nachher = FensterGroesse
    Pruefe ([math]::Abs($vorher.Width - $nachher.Width) -le 2 -and [math]::Abs($vorher.X - $nachher.X) -le 2) "Fenster hat die alte Größe: $vorher / $nachher"
    Taste 0x1B; Taste 0x1B; Start-Sleep 1
    Pruefe (-not $script:app.HasExited) 'Esc beendet das Programm nicht'
}

Abschnitt 'neustart' @('--demo', '--hdr', '--geschuetzt') {
    LeisteHole HdrBadge | Out-Null
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 35) 'Lautstärke bleibt nach dem Neustart'
    Start-Sleep -Milliseconds 500; Foto '9-hdr'

    LeisteDruecke SettingsButton
    Klicke HdrOff
    Pruefe (Warte { (Gespeichert Hdr) -eq 'Off' -and $null -eq (Finde HdrBadge) } 3) 'HDR aus: Abzeichen weg und gespeichert'
}

# Der künstliche Kern „startet“ erst kurz, deshalb auf den richtigen Titel warten
$titel = [ordered]@{
    Searching = 'SUCHE KARTE'; NoDevice = 'KEINE KARTE'; DeviceLost = 'KARTE WEG'; Starting = 'GLEICH DA'; NoSignal = 'KEIN SIGNAL'
    Busy = 'KARTE BELEGT'; FormatFailed = 'FORMAT GEHT NICHT'; AccessDenied = 'KEIN ZUGRIFF'; Failed = 'HAT NICHT GEKLAPPT'
}
foreach ($z in $titel.Keys) {
    Abschnitt $z @('--demo', "--zustand=$z") {
        Pruefe (Warte { (Hole StateTitle).Current.Name -eq $titel[$z] } 5) "${z}: $((Hole StateTitle).Current.Name)"
        Start-Sleep -Milliseconds 500; Foto "zustand-$z"
    }
}

# Kaputte Einstellungen dürfen den Start nicht verhindern
Set-Content $demoDatei '{ "Volume": 35, kaputt' -Encoding utf8NoBOM
Abschnitt 'kaputte-einstellungen' @('--demo') {
    LeisteHole VolumeSlider | Out-Null
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 70) 'Kaputte Einstellungen: Standardwerte'
}

Notiz "Fehler: $script:fehler"
exit [int]($script:fehler -gt 0)
