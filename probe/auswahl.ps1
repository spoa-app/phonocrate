param([string]$Exe, [bool]$Neu, [bool]$Frueh)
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
Add-Type @'
using System; using System.Text; using System.Diagnostics; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class F {
  delegate bool E(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(E e, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
  [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint a, bool i, uint t);
  [DllImport("kernel32.dll")] static extern uint SuspendThread(IntPtr h);
  public static IntPtr Faden, Dialog;
  public static List<string> Liste(uint pid) { var r = new List<string>(); EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) { var c = new StringBuilder(200); GetClassNameW(h, c, 200); var t = new StringBuilder(200); GetWindowTextW(h, t, 200); if (IsWindowVisible(h)) r.Add(h.ToInt64() + "|" + c + "|" + t); } return true; }, IntPtr.Zero); return r; }
  public static bool Halte(uint pid, bool sichtbar, int ms) { var w = Stopwatch.StartNew(); while (Dialog == IntPtr.Zero && w.ElapsedMilliseconds < ms) EnumWindows((h, l) => { uint p; var t = GetWindowThreadProcessId(h, out p); if (p != pid) return true; var c = new StringBuilder(200); GetClassNameW(h, c, 200); if (c.ToString() != "#32770" || sichtbar && !IsWindowVisible(h)) return true; Dialog = h; Faden = OpenThread(2, false, t); SuspendThread(Faden); return false; }, IntPtr.Zero); return Dialog != IntPtr.Zero; }
}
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
$r = $s.Current.BoundingRectangle; $hr = $haupt.Current.BoundingRectangle; $hh = [IntPtr]$haupt.Current.NativeWindowHandle
$knopf = (Knopf $s '^Choose folder$'); $k = $knopf.Current.BoundingRectangle
# Mit der Maus wie ein Mensch.
[void][Z.W]::SetForegroundWindow($sh); [void][Z.W]::SetCursorPos([int]($k.X + 20), [int]($k.Y + 10)); [Z.W]::mouse_event(2, 0, 0, 0, 0); [Z.W]::mouse_event(4, 0, 0, 0, 0)
"Angehalten: $([F]::Halte($p.Id, -not $Frueh, 15000)), Besitzer $([Z.W]::GetWindow([F]::Dialog, 4))"
$hinweis = $null
for ($i = 0; $i -lt 12; $i++) {
  foreach ($q in @(@($r.X, $r.Y), @($hr.X, $hr.Y))) { [void][Z.W]::SetCursorPos([int]$q[0] + 150 + $i, [int]$q[1] + 12); [Z.W]::mouse_event(2, 0, 0, 0, 0); [Z.W]::mouse_event(4, 0, 0, 0, 0) }
  if (-not $hinweis) { $hinweis = [F]::Liste($p.Id) | Where-Object { $_ -match 'Opening the picker' }; if ($hinweis) { "Hinweis nach etwa $i Sekunden" } }
  Start-Sleep 1
}
"Fenster: $([F]::Liste($p.Id) -join '  ')"
"Sicherungsfenster antwortet: $(Antwortet $sh), Hauptfenster: $(Antwortet $hh), haengt laut Windows: $([Z.W]::IsHungAppWindow($sh)) $([Z.W]::IsHungAppWindow($hh))"
$haenger = (Test-Path "$ein\fehler.log") -and ((Get-Content "$ein\fehler.log" -Raw) -match 'antwortet seit')
"Eigene Ueberwachung meldet Haenger: $haenger"
if ($Neu -and $hinweis) {
  $h = $A::FromHandle([IntPtr][long]($hinweis.Split('|')[0])); Druecke $h '^Stop waiting$'
  $texte = $s.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text))) | ForEach-Object { $_.Current.Name }
  "Meldung: $(@($texte -match 'could not open') -join ' ')"
}
[void][Z.W]::ResumeThread([F]::Faden); Start-Sleep 4
"Nach dem Loslassen: $([F]::Liste($p.Id) -join '  ')"
if ($Neu) {
  Druecke $s '^Choose folder$'; Start-Sleep 2
  $dh = [F]::Liste($p.Id) | Where-Object { $_ -match '#32770' } | Select-Object -First 1
  $d = $A::FromHandle([IntPtr][long]($dh.Split('|')[0]))
  $feld = $d.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit))) | Where-Object { $_.Current.AutomationId -eq '1152' -or $_.Current.Name -match 'older' } | Select-Object -Last 1
  if (-not $feld) { $d.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { "  $($_.Current.ControlType.ProgrammaticName) [$($_.Current.Name)] $($_.Current.AutomationId) $($_.Current.ClassName)" } | Select-Object -Last 40 }
  "Zweites Auswahlfenster: vorn $([Z.W]::GetForegroundWindow().ToInt64()) = $dh"
  if ($Frueh) { [void][Z.W]::SetForegroundWindow([IntPtr][long]($dh.Split('|')[0])); [System.Windows.Forms.SendKeys]::SendWait('C:\Ziel{ENTER}') }
  else { $feld.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('C:\Ziel'); $kn = $d.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, '1'))); $kn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
  Start-Sleep 5
  $feld = $s.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
  $wert = $feld.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
  "Gewaehlt: $wert, Vergleichen anklickbar: $((Knopf $s '^Compare$').Current.IsEnabled)"
}
if (Test-Path "$ein\fehler.log") { '--- fehler.log'; Get-Content "$ein\fehler.log" | Select-Object -First 25 }
Stop-Process -Id $p.Id -Force
if ($Neu -and ($haenger -or -not $hinweis -or $wert -ne 'C:\Ziel')) { throw 'Die Auswahl ist nicht in Ordnung.' }
