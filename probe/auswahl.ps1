param([string]$Exe, [bool]$Neu)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type -Namespace Z -Name W -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
[DllImport("user32.dll")] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
[DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("kernel32.dll")] public static extern IntPtr OpenThread(uint a, bool i, uint t);
[DllImport("kernel32.dll")] public static extern uint SuspendThread(IntPtr h);
[DllImport("kernel32.dll")] public static extern uint ResumeThread(IntPtr h);
'@
$A = [System.Windows.Automation.AutomationElement]
New-Item C:\Musik, C:\Ziel -ItemType Directory -Force | Out-Null
$ein = "$env:TEMP\probe$([int]$Neu)"; New-Item $ein -ItemType Directory -Force | Out-Null
'{"Language":"en","TargetFolder":"C:\\Musik"}' | Set-Content "$ein\e.json" -Encoding ASCII
$p = Start-Process $Exe -ArgumentList '--demo', '--einstellungen', "$ein\e.json" -PassThru
Start-Sleep 14
function Fenster($name) {
  for ($i = 0; $i -lt 30; $i++) {
    $alle = $A::RootElement.FindAll('Descendants', (New-Object System.Windows.Automation.AndCondition((New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id)), (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))))
    $f = $alle | Where-Object { $_.Current.Name -match $name } | Select-Object -First 1
    if ($f) { return $f }; Start-Sleep -Milliseconds 500
  }
  "Fenster $name fehlt, vorhanden: $(($alle | ForEach-Object { $_.Current.Name }) -join ' | ')" | Out-Host
}
function Knopf($f, $name) { $f.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))) | Where-Object { $_.Current.Name -match $name } | Select-Object -First 1 }
function Druecke($f, $name) { (Knopf $f $name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 2 }
function Klick($h, $f) { $r = $f.Current.BoundingRectangle; [void][Z.W]::SetCursorPos([int]($r.X + 120), [int]($r.Y + 12)); [Z.W]::mouse_event(2, 0, 0, 0, 0); [Z.W]::mouse_event(4, 0, 0, 0, 0) }
function Antwortet($h) { $r = [IntPtr]::Zero; $w = [Diagnostics.Stopwatch]::StartNew(); $ok = [Z.W]::SendMessageTimeoutW($h, 0, 0, 0, 0, 4000, [ref]$r) -ne 0; "$ok nach $($w.ElapsedMilliseconds) ms" }
$haupt = Fenster '^PhonoCrate'
Druecke $haupt '^Collection$'
Druecke (Fenster '^Collection$') '^Back up collection$'
$s = Fenster '^Back up collection$'; $sh = [IntPtr]$s.Current.NativeWindowHandle
Druecke $s '^Choose folder$'
$d = Fenster 'backup'
if ($d.Current.NativeWindowHandle -eq $s.Current.NativeWindowHandle -or -not $d) { $d = Fenster 'Choose|Select|folder' }
$dh = [IntPtr]$d.Current.NativeWindowHandle; $x = 0
$t = [Z.W]::GetWindowThreadProcessId($dh, [ref]$x)
"Auswahlfenster: [$($d.Current.Name)] Klasse $($d.Current.ClassName), Faden $t, Besitzer $([Z.W]::GetWindow($dh, 4)), vorn: $([Z.W]::GetForegroundWindow() -eq $dh), Lage $($d.Current.BoundingRectangle)"
"Hinweis zu frueh: $([bool](Fenster 'Opening the picker' 6>$null))"
$faden = [Z.W]::OpenThread(2, $false, $t); [void][Z.W]::SuspendThread($faden)
Klick $sh $s; Start-Sleep 9; Klick $sh $s; Start-Sleep 1
"Auswahl blockiert. Sicherungsfenster antwortet: $(Antwortet $sh), Hauptfenster: $(Antwortet ([IntPtr]$haupt.Current.NativeWindowHandle)), haengt laut Windows: $([Z.W]::IsHungAppWindow($sh))"
$offen = $false
if ($Neu) {
  $h = Fenster 'Opening the picker'
  "Hinweis da: $([bool]$h)"
  Druecke $h '^Stop waiting$'
  $texte = $s.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text))) | ForEach-Object { $_.Current.Name }
  "Meldung: $(@($texte -match 'could not open') -join ' ')"
  $offen = [bool]($texte -match 'could not open')
}
[void][Z.W]::ResumeThread($faden); Start-Sleep 3
"Danach haengt laut Windows: $([Z.W]::IsHungAppWindow($sh))"
if ($Neu) {
  $rest = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::NativeWindowHandleProperty, [int]$dh)))
  "Altes Auswahlfenster noch da: $([bool]$rest)"
  # Und jetzt ganz normal auswählen.
  Druecke $s '^Choose folder$'; Start-Sleep 2
  $d = $A::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id))) | Where-Object { $_.Current.ClassName -eq '#32770' } | Select-Object -First 1
  [void][Z.W]::SetForegroundWindow([IntPtr]$d.Current.NativeWindowHandle)
  $feld = $d.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit))) | Where-Object { $_.Current.Name -match 'older' } | Select-Object -Last 1
  $feld.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('C:\Ziel')
  (Knopf $d '^Select Folder$').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 5
  $feld = $s.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
  $wert = $feld.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
  "Gewaehlt: $wert, Vergleichen anklickbar: $((Knopf $s '^Compare$').Current.IsEnabled)"
}
if (Test-Path "$ein\fehler.log") { '--- fehler.log'; Get-Content "$ein\fehler.log" | Select-Object -First 25 }
Stop-Process -Id $p.Id -Force
if ($Neu -and (-not $offen -or $wert -ne 'C:\Ziel')) { throw 'Die Auswahl ist nicht in Ordnung.' }
