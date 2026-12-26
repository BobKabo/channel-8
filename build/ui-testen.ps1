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
    $bild = [Drawing.Bitmap]::new($breite, $hoehe)
    $g = [Drawing.Graphics]::FromImage($bild)
    $g.CopyFromScreen(0, 0, 0, 0, $bild.Size)
    $bild.Save("$bilder/$name.png")
    $g.Dispose(); $bild.Dispose()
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
    elseif ($e.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern, [ref] $p)) { $p.Toggle() }
    elseif ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref] $p)) { $p.Select() }
    else { throw "$id lässt sich nicht bedienen" }
    Start-Sleep -Milliseconds 400
}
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
# Windows lässt nur nach einem Tastendruck ein anderes Fenster nach vorne
function NachVorne() {
    [Test.Win]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    [Test.Win]::SetForegroundWindow([IntPtr](Hole MainWindow).Current.NativeWindowHandle) | Out-Null
    [Test.Win]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}

function Starte([string[]] $schalter) {
    $a = @{ FilePath = $exe; PassThru = $true }
    if ($schalter) { $a.ArgumentList = $schalter }
    $script:app = Start-Process @a
    $null = $script:app.Handle # sonst fehlt später der Exit-Code
    $uhr = [Diagnostics.Stopwatch]::StartNew()
    $da = Warte { $null -ne (Finde MainWindow) } 20
    Pruefe $da "Fenster da nach $([int]$uhr.ElapsedMilliseconds) ms ($schalter)"
    if ($da) { NachVorne }
    return
}
function Beende([string] $was) {
    if (-not $script:app.HasExited) {
        try { (Hole MainWindow).GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close() }
        catch { Notiz "       Schließen: $($_.Exception.Message)" }
    }
    $zu = $script:app.WaitForExit(10000)
    Pruefe $zu "${was}: Programm ist nach dem Schließen weg"
    if ($zu) { Pruefe ($script:app.ExitCode -eq 0) "${was}: Exit-Code $($script:app.ExitCode)" }
    else { $script:app.Kill(); $script:app.WaitForExit() }
}
# Ein Fehler in einem Abschnitt darf die anderen nicht verhindern
function Abschnitt([string] $name, [string[]] $schalter, [scriptblock] $tue) {
    Notiz "== $name"
    try { Starte $schalter; & $tue }
    catch { Pruefe $false "${name}: $($_.Exception.Message) (Zeile $($_.InvocationInfo.ScriptLineNumber))"; Foto "fehler-$name" }
    finally { Beende $name }
}

Remove-Item $daten -Recurse -Force -ErrorAction SilentlyContinue

Abschnitt 'demo' @('--demo') {
    MausBewegen
    Pruefe (Warte { $null -ne (Finde BarWindow) } 3) 'Mausbewegung zeigt die Leiste'
    Foto '1-bild-mit-leiste'
    [Test.Win]::SetCursorPos($breite - 1, $hoehe - 1) | Out-Null
    Pruefe (Warte { $null -eq (Finde BarWindow) } 6) 'Leiste verschwindet nach Ruhe'
    Foto '2-bild-ohne-leiste'

    MausBewegen; Druecke SettingsButton
    Hole SettingsWindow | Out-Null
    Start-Sleep -Milliseconds 500; Foto '3-einstellungen'
    Start-Sleep 3
    Pruefe ($null -ne (Finde BarWindow)) 'Offene Einstellungen halten die Leiste'

    (Regler VolumeSlider).SetValue(35)
    Pruefe (Warte { (Hole VolumeText).Current.Name -match '35' } 2) "Lautstärke steht auf $((Hole VolumeText).Current.Name)"
    Druecke MuteButton; Foto '4-stumm'; Druecke MuteButton
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 35) 'Stumm ändert die Lautstärke nicht'

    foreach ($id in 'ScaleFill', 'ScaleOneToOne', 'ScaleFit', 'HdrOff', 'HdrAuto', 'BlackFull', 'BlackAuto') { Druecke $id }
    (Regler DelaySlider).SetValue(50)
    Druecke StatsBox; Start-Sleep 1; Foto '5-messwerte'; Druecke StatsBox
    Druecke FormatButton; Hole Mode_Auto | Out-Null; Foto '6-formate'; Druecke Mode_Auto
    Druecke CopyReportButton
    Druecke ClosePanelButton
    Pruefe (Warte { $null -eq (Finde SettingsWindow) } 2) 'Einstellungen gehen zu'

    MausBewegen; Druecke SourceButton
    Hole Video_Auto | Out-Null; Foto '7-quellen'
    Druecke Video_0
    Pruefe (-not $script:app.HasExited) 'Quelle gewählt'

    $vorher = FensterGroesse
    MausBewegen; Druecke FullscreenButton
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
    MausBewegen
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 35) 'Lautstärke bleibt nach dem Neustart'
    Hole HdrBadge | Out-Null
    Start-Sleep -Milliseconds 500; Foto '9-hdr'
}

foreach ($z in 'Searching', 'NoDevice', 'DeviceLost', 'Starting', 'NoSignal', 'Busy', 'FormatFailed', 'AccessDenied', 'Failed') {
    Abschnitt $z @('--demo', "--zustand=$z") {
        $titel = (Hole StateTitle).Current.Name
        Pruefe ($titel.Length -gt 0) "${z}: $titel"
        Start-Sleep -Milliseconds 500; Foto "zustand-$z"
    }
}

# Kaputte Einstellungen dürfen den Start nicht verhindern
New-Item -ItemType Directory -Force "$daten/demo" | Out-Null
Set-Content "$daten/demo/einstellungen.json" '{ "Volume": 35, kaputt' -Encoding utf8NoBOM
Abschnitt 'kaputte-einstellungen' @('--demo') {
    MausBewegen
    Pruefe ([int](Regler VolumeSlider).Current.Value -eq 70) 'Kaputte Einstellungen: Standardwerte'
}

# Echter Kern: Ohne Karte muss genau das dastehen, was eyt ohne Karte sieht
Abschnitt 'echter-kern' @() {
    $erwartet = 'KEINE KARTE'
    $da = Warte { $t = Finde StateTitle; $t -and $t.Current.Name -match $erwartet } 20
    Foto 'echter-kern'
    $t = Finde StateTitle
    Pruefe $da "Ohne Karte steht da: $(if ($t) { $t.Current.Name } else { 'nichts' })"
}

foreach ($datei in Get-ChildItem $daten -Recurse -Filter protokoll.txt -ErrorAction SilentlyContinue) {
    $name = [IO.Path]::GetRelativePath((Resolve-Path $daten).Path, $datei.FullName) -replace '[\\/]', '-'
    Copy-Item $datei.FullName "$Out/$name"
    $schlecht = @(Select-String $datei.FullName -Pattern 'Fehler|Exception|error' )
    Pruefe ($schlecht.Count -eq 0) "${name}: keine Fehler im Protokoll"
    $schlecht | Select-Object -First 20 | ForEach-Object { Notiz "       $($_.Line)" }
}
$log = "$daten/protokoll.txt"
Pruefe ((Test-Path $log) -and (Get-Content $log -Raw) -match 'OBS') 'OBS-Kern steht im Protokoll'

Notiz "Fehler: $script:fehler"
exit [int]($script:fehler -gt 0)
