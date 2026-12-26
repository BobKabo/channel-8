# Lädt OBS und legt nur das neben das gebaute Programm, was Channel 8 braucht: Kern, Zeichnen über Direct3D 11 und das Lesen der Karte.
# Die Dateien bleiben unverändert.
# Neue Version: beide Werte unten ändern (Prüfsumme = SHA-256 des ZIPs). Ändern sich die Nummern der FFmpeg-Dateien, bricht das Skript ab.
param([Parameter(Mandatory)][string]$Ziel)
$ErrorActionPreference = 'Stop'

$version = '33.0.3'
$sha256 = '18a68c325adbda6f6082d5281021a8d1e35a6432842800618e8690b71925c107'

# obs.dll und win-dshow.dll laden den Rest beim Start mit. avcodec entpackt MJPEG, x264, srt und librist hängen fest an FFmpeg
$kern = 'obs.dll', 'libobs-d3d11.dll', 'libobs-winrt.dll', 'w32-pthreads.dll', 'zlib.dll',
  'avcodec-62.dll', 'avformat-62.dll', 'avutil-60.dll', 'swresample-6.dll', 'swscale-9.dll',
  'libx264-164.dll', 'librist.dll', 'srt.dll'

$temp = Join-Path ([IO.Path]::GetTempPath()) "obs-kern-$version"
$zip = "$temp.zip"
Invoke-WebRequest "https://github.com/obsproject/obs-studio/releases/download/$version/OBS-Studio-$version-Windows-x64.zip" -OutFile $zip
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $sha256) { throw "Prüfsumme von OBS $version stimmt nicht" }
if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
Expand-Archive $zip -DestinationPath $temp

# Reste eines früheren Laufs weg, sonst landen die Ordner beim Kopieren ineinander
foreach ($ordner in 'data/libobs', 'core') { if (Test-Path "$Ziel/$ordner") { Remove-Item "$Ziel/$ordner" -Recurse -Force } }
New-Item -ItemType Directory -Force "$Ziel/data", "$Ziel/core/win-dshow/data/locale" | Out-Null
foreach ($datei in $kern) { Copy-Item "$temp/bin/64bit/$datei" $Ziel }
Copy-Item "$temp/data/libobs" "$Ziel/data" -Recurse

# Ohne die virtuelle Kamera, die im selben Ordner liegt
Copy-Item "$temp/core/win-dshow/win-dshow.dll" "$Ziel/core/win-dshow"
Copy-Item "$temp/core/win-dshow/data/locale/en-US.ini" "$Ziel/core/win-dshow/data/locale"

# OBS braucht die Visual-C++-Laufzeit, die nicht auf jedem PC installiert ist. Microsoft erlaubt das Mitliefern dieser Dateien.
$crt = Get-ChildItem "$env:ProgramFiles/Microsoft Visual Studio/*/*/VC/Redist/MSVC/*/x64/Microsoft.VC*.CRT" -Directory |
  Where-Object { $_.Parent.Parent.Name -match '^\d+(\.\d+)+$' } | # daneben liegen auch Ordner wie "v143"
  Sort-Object { [version]$_.Parent.Parent.Name } -Descending | Select-Object -First 1
if (-not $crt) { throw 'Visual-C++-Laufzeit nicht gefunden' }
Copy-Item "$crt/vcruntime140.dll", "$crt/vcruntime140_1.dll", "$crt/msvcp140.dll" $Ziel

foreach ($datei in $kern + 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll', 'data/libobs/default.effect', 'data/libobs/format_conversion.effect',
  'core/win-dshow/win-dshow.dll', 'core/win-dshow/data/locale/en-US.ini') {
  if (-not (Test-Path "$Ziel/$datei")) { throw "$datei fehlt" }
}

$commit = if ($env:GITHUB_SHA) { $env:GITHUB_SHA } else { 'selbst gebaut' }
(Get-Content "$PSScriptRoot/LIESMICH.txt" -Raw -Encoding utf8).Replace('@OBS@', $version).Replace('@COMMIT@', $commit) |
  Set-Content "$Ziel/LIESMICH.txt" -Encoding utf8BOM -NoNewline
Copy-Item "$PSScriptRoot/../LICENSE" "$Ziel/LICENSE.txt"
