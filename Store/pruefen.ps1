# Installiert ein signiertes Paket, startet es und prüft Laufwerkszugriff und Deinstallation. Nur für einen Wegwerf-PC gedacht (GitHub Actions).
param([string]$Paket, [string]$Name, [string]$Iso)
$ErrorActionPreference = 'Stop'
$daten = "$env:APPDATA\PhonoCrate"
Add-AppxPackage -Path $Paket
$app = Get-AppxPackage $Name
"Installiert: $($app.PackageFullName)"

Start-Process "shell:AppsFolder\$($app.PackageFamilyName)!PhonoCrate"
Start-Sleep 15
$prozess = Get-Process PhonoCrate
"Läuft aus: $($prozess.Path)"
"--- start.log"; Get-Content "$daten\start.log" -Encoding UTF8
if (Test-Path "$daten\fehler.log") { "--- fehler.log"; Get-Content "$daten\fehler.log" }
$umgeleitet = "$env:LOCALAPPDATA\Packages\$($app.PackageFamilyName)\LocalCache\Roaming\PhonoCrate"
"Umgeleitet: $(Test-Path $umgeleitet)"
if (Test-Path $umgeleitet) { throw 'Einstellungen landen im privaten Bereich des Pakets.' }

# Liest das Inhaltsverzeichnis der Scheibe mit denselben Aufrufen wie Drives.cs, im Umfeld des Pakets.
Stop-Process -Id $prozess.Id -Force
Start-Sleep 2
& "$PSScriptRoot\zugang.ps1" "shell:AppsFolder\$($app.PackageFamilyName)!PhonoCrate"
Mount-DiskImage $Iso | Out-Null
Start-Sleep 5
Get-Volume | Where-Object DriveType -eq CD-ROM | Format-Table DriveLetter, FileSystemLabel, Size | Out-String
$laufwerk = (Get-Volume -FileSystemLabel PROBE).DriveLetter
$probe = "$env:RUNNER_TEMP\laufwerk.ps1"; $ergebnis = "$env:PUBLIC\laufwerk.txt"
@"
Add-Type -Namespace P -Name K -MemberDefinition @'
[DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool DeviceIoControl(IntPtr h, uint c, byte[] i, uint il, byte[] o, uint ol, out uint r, IntPtr v);
[DllImport("kernel32.dll")] public static extern int GetCurrentPackageFullName(ref uint l, IntPtr n);
'@
`$l = 0; `$im = [P.K]::GetCurrentPackageFullName([ref]`$l, 0) -ne 15700
`$h = [P.K]::CreateFileW('\\.\${laufwerk}:', 2147483648, 3, 0, 3, 0, 0)
`$zeilen = @("Offen=`$(`$h -ne -1)")
# Prüfen, Inhaltsverzeichnis, Fähigkeiten, Größe: die Aufrufe des CD- und des DVD-Teils
foreach (`$c in 0x2D0800, 0x24000, 0x24058, 0x7405C) {
  `$b = New-Object byte[] 804; `$r = 0; `$ein = New-Object byte[] 16; [BitConverter]::GetBytes(16).CopyTo(`$ein, 0)
  `$ok = [P.K]::DeviceIoControl(`$h, `$c, `$ein, 16, `$b, 804, [ref]`$r, 0); `$f = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
  `$zeilen += "{0:X}: {1}, {2} Byte, Fehler {3}" -f `$c, `$ok, `$r, `$(if (`$ok) { 0 } else { `$f })
}
"`$im|`$(`$zeilen -join '; ')" | Set-Content `$args[0]
"@ | Set-Content $probe -Encoding UTF8
powershell.exe -NoProfile -ExecutionPolicy Bypass -File $probe "$ergebnis.aussen"
Invoke-CommandInDesktopPackage -PackageFamilyName $app.PackageFamilyName -AppId PhonoCrate -Command powershell.exe -Args "-NoProfile -ExecutionPolicy Bypass -File $probe $ergebnis"
Start-Sleep 8
$aussen, $innen = (Get-Content "$ergebnis.aussen"), (Get-Content $ergebnis)
"Laufwerk ${laufwerk} ohne Paket: $aussen"; "Laufwerk ${laufwerk} im Paket:   $innen"

$vorher = (Get-ChildItem $daten).Name
Remove-AppxPackage $app.PackageFullName
Start-Sleep 3
$nachher = (Get-ChildItem $daten).Name
"Nach dem Deinstallieren noch da: $($nachher -join ', ')"
if (Compare-Object $vorher $nachher) { throw 'Beim Deinstallieren sind Daten verschwunden.' }
# Eine eingebundene ISO-Datei beantwortet nicht jeden Aufruf. Entscheidend ist, dass das Paket nichts einschränkt.
if ($innen -notlike 'True|Offen=True; 2D0800: True*' -or $innen.Split('|')[1] -ne $aussen.Split('|')[1]) { throw 'Das Paket schränkt den Zugriff auf das Laufwerk ein.' }
