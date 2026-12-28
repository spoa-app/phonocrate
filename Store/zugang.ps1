# Fragt PhonoCrate über die Schnittstelle ab, die auch die Windows-Sprachausgabe nutzt, einmal normal und einmal mit Kontrastdesign und großer Schrift.
param([string]$Start)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace Z -Name W -MemberDefinition @'
[StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct HC { public int cb; public int flags; public string scheme; }
[DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SystemParametersInfoW", SetLastError=true)] public static extern bool Set(uint a, uint b, ref HC c, uint d);
[DllImport("user32.dll")] public static extern uint GetSysColor(int i);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
'@
$maengel = @()
$A = [System.Windows.Automation.AutomationElement]
function Fenster {
  Start-Process $Start; Start-Sleep 12
  $p = Get-Process PhonoCrate | Select-Object -First 1
  $f = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id)))
  if (-not $f) { throw 'Kein Fenster gefunden.' }
  [void][Z.W]::SetForegroundWindow([IntPtr]$f.Current.NativeWindowHandle); $f
}
function Elemente($f) { $f.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.IsKeyboardFocusable } }
function Pruefe($f, $wo) {
  $alle = @(Elemente $f); "${wo}: $($alle.Count) bedienbare Elemente"
  $alle | ForEach-Object { "   $($_.Current.ControlType.ProgrammaticName -replace 'ControlType.') [$($_.Current.Name)]" } | Select-Object -First 45
  $ohne = @($alle | Where-Object { -not $_.Current.Name -and $_.Current.ControlType.ProgrammaticName -notmatch 'Window|Pane|Custom|Tab$|Text$|ScrollBar' })
  if ($ohne.Count) { $script:maengel += "${wo}: $($ohne.Count) Elemente ohne Namen" }
}
function Knopf($f, $muster) { Elemente $f | Where-Object { $_.Current.Name -match $muster -and $_.Current.ControlType.ProgrammaticName -match 'Button' } | Select-Object -First 1 }

$f = Fenster
Pruefe $f 'Hauptfenster'
$breite = (Knopf $f '^(Settings|Einstellungen)$').Current.BoundingRectangle.Width
(Knopf $f '^(Settings|Einstellungen)$').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 3
$e = $A::RootElement.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $f.Current.ProcessId))) | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Window' -and $_.Current.Name -match 'Settings|Einstellungen' } | Select-Object -First 1
if ($e) { Pruefe $e 'Einstellungen' } else { 'Einstellungsfenster nicht gefunden' }
Stop-Process -Id $f.Current.ProcessId -Force; Start-Sleep 2

New-Item 'HKCU:\Software\Microsoft\Accessibility' -Force | Out-Null
Set-ItemProperty 'HKCU:\Software\Microsoft\Accessibility' TextScaleFactor 150 -Type DWord
$hc = New-Object Z.W+HC; $hc.cb = [Runtime.InteropServices.Marshal]::SizeOf($hc); $hc.flags = 1; $hc.scheme = 'High Contrast Black'
"Kontrastdesign eingeschaltet: $([Z.W]::Set(0x43, $hc.cb, [ref]$hc, 3))"; Start-Sleep 4
$f = Fenster
"Knopf Einstellungen: $breite Pixel, mit 150 % Text $((Knopf $f '^(Settings|Einstellungen)$').Current.BoundingRectangle.Width) Pixel"
$r = $f.Current.BoundingRectangle
$bild = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
[System.Drawing.Graphics]::FromImage($bild).CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bild.Size)
$farben = @{}; for ($y = 40; $y -lt $bild.Height; $y += 4) { for ($x = 4; $x -lt $bild.Width; $x += 4) { $farben[$bild.GetPixel($x, $y).Name]++ } }
"Farben im Fenster: $(($farben.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 5 | ForEach-Object { "$($_.Name) $($_.Value)" }) -join ', ')"
"Windows meldet (BGR): Fenster {0:x6}, Text {1:x6}, Hervorhebung {2:x6}, Knopftext {3:x6}" -f [Z.W]::GetSysColor(5), [Z.W]::GetSysColor(8), [Z.W]::GetSysColor(13), [Z.W]::GetSysColor(18)
Stop-Process -Id $f.Current.ProcessId -Force
$hc.flags = 0; [void][Z.W]::Set(0x43, $hc.cb, [ref]$hc, 3)
Remove-ItemProperty 'HKCU:\Software\Microsoft\Accessibility' TextScaleFactor
Start-Sleep 2
if ($maengel.Count) { throw ($maengel -join "; ") }
