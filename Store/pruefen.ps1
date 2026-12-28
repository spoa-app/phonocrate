# Installiert das Testpaket, startet es und prüft Laufwerkszugriff und Deinstallation. Nur für einen Wegwerf-PC gedacht (GitHub Actions).
param([string]$Paket, [string]$Iso)
$ErrorActionPreference = 'Stop'
$daten = "$env:APPDATA\PhonoCrate"
Add-AppxPackage -Path $Paket -AllowUnsigned
$app = Get-AppxPackage PhonoCrate.Test
"Installiert: $($app.PackageFullName)"

$laufwerk = (Mount-DiskImage $Iso -PassThru | Get-Volume).DriveLetter
Start-Sleep 3
Start-Process "shell:AppsFolder\$($app.PackageFamilyName)!PhonoCrate"
Start-Sleep 40
$prozess = Get-Process PhonoCrate
"Läuft aus: $($prozess.Path)"
"--- start.log"; Get-Content "$daten\start.log"
if (Test-Path "$daten\fehler.log") { "--- fehler.log"; Get-Content "$daten\fehler.log" }
$umgeleitet = "$env:LOCALAPPDATA\Packages\$($app.PackageFamilyName)\LocalCache\Roaming\PhonoCrate"
"Umgeleitet: $(Test-Path $umgeleitet)"
if (Test-Path $umgeleitet) { throw 'Einstellungen landen im privaten Bereich des Pakets.' }

# Liest das Inhaltsverzeichnis der Scheibe mit denselben Aufrufen wie Drives.cs, im Umfeld des Pakets.
$probe = "$env:RUNNER_TEMP\laufwerk.ps1"; $ergebnis = "$env:PUBLIC\laufwerk.txt"
@"
Add-Type -Namespace P -Name K -MemberDefinition @'
[DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool DeviceIoControl(IntPtr h, uint c, byte[] i, uint il, byte[] o, uint ol, out uint r, IntPtr v);
[DllImport("kernel32.dll")] public static extern int GetCurrentPackageFullName(ref uint l, IntPtr n);
'@
`$l = 0; `$im = [P.K]::GetCurrentPackageFullName([ref]`$l, 0) -ne 15700
`$h = [P.K]::CreateFileW('\\.\${laufwerk}:', 2147483648, 3, 0, 3, 0, 0); `$fehler = [Runtime.InteropServices.Marshal]::GetLastWin32Error()
`$b = New-Object byte[] 804; `$r = 0
`$ok = [P.K]::DeviceIoControl(`$h, 0x24000, `$null, 0, `$b, 804, [ref]`$r, 0)
"ImPaket=`$im Offen=`$(`$h -ne -1) Inhaltsverzeichnis=`$ok Byte=`$r Fehler=`$fehler" | Set-Content '$ergebnis'
"@ | Set-Content $probe -Encoding UTF8
Invoke-CommandInDesktopPackage -PackageFamilyName $app.PackageFamilyName -AppId PhonoCrate -Command powershell.exe -Args "-NoProfile -ExecutionPolicy Bypass -File $probe"
Start-Sleep 15
"Laufwerk ${laufwerk}: $(Get-Content $ergebnis)"

Stop-Process -Id $prozess.Id -Force
Start-Sleep 2
$vorher = (Get-ChildItem $daten).Name
Remove-AppxPackage $app.PackageFullName
Start-Sleep 3
$nachher = (Get-ChildItem $daten).Name
"Nach dem Deinstallieren noch da: $($nachher -join ', ')"
if (Compare-Object $vorher $nachher) { throw 'Beim Deinstallieren sind Daten verschwunden.' }
if ((Get-Content $ergebnis) -notmatch 'ImPaket=True Offen=True Inhaltsverzeichnis=True') { throw 'Kein Zugriff auf das Laufwerk.' }
