# Installiert Channel 8 wie eyt, macht ein Update bei laufendem Programm und entfernt es wieder.
# Aufruf: pwsh build/installer-testen.ps1 -Setup setup-out/Channel8-Setup.exe -Version 0.7.0
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $Version
)

$ErrorActionPreference = 'Stop'
$Setup = (Resolve-Path $Setup).Path
$ordner = "$env:LOCALAPPDATA\Programs\Channel 8"
$desktop = "$([Environment]::GetFolderPath('Desktop'))\Channel 8.lnk"
$startmenue = "$([Environment]::GetFolderPath('Programs'))\Channel 8.lnk"
$einstellungen = "$env:LOCALAPPDATA\Channel8\einstellungen.json"
$script:fehler = 0

function Pruefe([bool] $ok, [string] $was) {
    if ($ok) { Write-Host "OK     $was" } else { Write-Host "FEHLER $was"; $script:fehler++ }
}
function Warte([scriptblock] $bis, [double] $sekunden = 20) {
    $ende = [DateTime]::UtcNow.AddSeconds($sekunden)
    do { if (& $bis) { return $true }; Start-Sleep -Milliseconds 200 } while ([DateTime]::UtcNow -lt $ende)
    return $false
}
function Lauf([string] $programm, [string] $schalter) {
    $p = Start-Process $programm $schalter -PassThru
    $null = $p.Handle
    if (-not $p.WaitForExit(120000)) { $p.Kill(); throw "$programm hängt" }
    return $p.ExitCode
}
function Laufend() { Get-Process Channel8 -ErrorAction SilentlyContinue }

# /CURRENTUSER, weil der Testrechner Adminrechte hat. Sonst ist das der Standard
Pruefe ((Lauf $Setup '/SILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER') -eq 0) 'Installieren'
Pruefe ((Test-Path "$ordner\Channel8.exe") -and (Test-Path "$ordner\obs.dll") -and (Test-Path "$ordner\unins000.exe")) "Programm liegt in $ordner"
Pruefe ((Get-Item "$ordner\Channel8.exe").VersionInfo.FileVersion -like "$Version*") "Version ist $Version"
Pruefe ((Test-Path $desktop) -and (Test-Path $startmenue)) 'Symbole auf Desktop und im Startmenü'

# Wie beim Update-Knopf: Das Programm läuft noch, wenn der Installer startet. Er wartet, bis es zu ist, und startet es danach neu
Remove-Item $desktop
Start-Process "$ordner\Channel8.exe"
Pruefe (Warte { (Laufend).MainWindowHandle -gt 0 }) 'Installiertes Programm startet'
$alt = (Laufend).Id
Set-Content "$ordner\alt.txt" 'x'
Remove-Item "$ordner\LIESMICH.txt"
$update = Start-Process $Setup '/SILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL /UPDATE' -PassThru
$null = $update.Handle
Start-Sleep 3
Pruefe (-not $update.HasExited -and -not (Test-Path "$ordner\LIESMICH.txt")) 'Update wartet auf das laufende Programm'
$null = (Laufend).CloseMainWindow()
Pruefe ($update.WaitForExit(120000) -and $update.ExitCode -eq 0) 'Update läuft durch'
Pruefe (Test-Path "$ordner\LIESMICH.txt") 'Update hat die Dateien ersetzt'
Pruefe (Warte { (Laufend) -and (Laufend).Id -ne $alt -and (Laufend).MainWindowHandle -gt 0 }) 'Channel 8 ist nach dem Update wieder da'
Pruefe (-not (Test-Path $desktop)) 'Gelöschtes Desktop-Symbol kommt nicht wieder'

$null = (Laufend).CloseMainWindow()
Pruefe (Warte { -not (Laufend) }) 'Programm geht zu'
Remove-Item "$ordner\alt.txt"
# Der Deinstaller startet eine Kopie von sich und ist selbst gleich fertig
$null = Lauf "$ordner\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Pruefe (Warte { -not (Test-Path "$ordner\Channel8.exe") -and -not (Test-Path $startmenue) }) 'Entfernt'
Pruefe (Test-Path $einstellungen) 'Einstellungen bleiben beim Entfernen'

if ($script:fehler) { Write-Host "$script:fehler Prüfungen fehlgeschlagen"; exit 1 }
