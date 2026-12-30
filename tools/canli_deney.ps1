$ErrorActionPreference = "Continue"
$exe = (Resolve-Path publish\FloatingDock.exe).Path; $o = New-Item -ItemType Directory -Force cikti; $t = "$o\test.txt"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public static class W { [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern void keybd_event(byte v, byte s, uint f, UIntPtr e); [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d); }'
[void][W]::SystemParametersInfo(0x1043, 0, [IntPtr]1, 3)
$sc = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
function Shot($n, $r) { if (!$r) { $r = $sc }; $m = New-Object System.Drawing.Bitmap $r.Width, $r.Height; $g = [System.Drawing.Graphics]::FromImage($m); $g.CopyFromScreen($r.Location, [System.Drawing.Point]::Empty, $r.Size); $m.Save("$o\$n.png"); $g.Dispose(); $m.Dispose() }
function Fare($x, $y) { [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point ([int]$x), ([int]$y) }
function Yaz($s) { "TEST $s" | Tee-Object $t -Append }
function Sonuc($ad, $ok, $ek) { Yaz "$ad : $(if ($ok) { 'TAMAM' } else { 'HATA' }) $ek" }
function Tus($v) { [W]::keybd_event($v, 0, 0, [UIntPtr]::Zero); [W]::keybd_event($v, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 90 }
function Harfler($s) { foreach ($c in $s.ToUpper().ToCharArray()) { Tus ([byte][char]$c) } }
function Bul($ad, $basla) {
  $kok = [System.Windows.Automation.AutomationElement]::RootElement
  foreach ($w in $kok.FindAll([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $script:p.Id))) {
    foreach ($e in $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) { if ($e.Current.Name -like "$ad*") { return $e } }
  }
}
function Bas($ad) { $e = Bul $ad; if (!$e) { Yaz "HATA dugme yok: $ad"; return $false }; $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); return $true }
$dir = "$env:LOCALAPPDATA\FloatingDock"; $set = "$dir\settings.json"; New-Item -ItemType Directory -Force $dir | Out-Null
function Ayar($h) { $j = if (Test-Path $set) { Get-Content $set -Raw | ConvertFrom-Json } else { [pscustomobject]@{} }; foreach ($k in $h.Keys) { $j | Add-Member -Force $k $h[$k] }; $j | ConvertTo-Json -Depth 8 | Set-Content $set -Encoding utf8 }
function Kapat { if (!$script:p.HasExited) { $script:p.Kill(); $script:p.WaitForExit() } }
(New-Object -ComObject Shell.Application).MinimizeAll()
$alt = New-Object System.Drawing.Rectangle 0, ($sc.Height - 130), $sc.Width, 130
$ust = New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 300), 0, 600, 70

Add-Type 'using System; using System.Runtime.InteropServices; using System.Collections.Generic; public static class LW { public delegate bool E(IntPtr h, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, E f, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); public static int Say() { int k = 0; E f = (h, l) => { var s = new System.Text.StringBuilder(99); GetWindowText(h, s, 99); if (s.ToString() == "FloatingDock Hareketli" && IsWindowVisible(h)) k++; return true; }; EnumChildWindows(FindWindow("Progman", null), f, IntPtr.Zero); return k; } }'
function Fark($a, $b) { $x = New-Object System.Drawing.Bitmap "$o\$a.png"; $y = New-Object System.Drawing.Bitmap "$o\$b.png"; $k = 0; for ($i = 10; $i -lt $sc.Width - 330; $i += 5) { for ($j = 90; $j -lt $sc.Height - 170; $j += 5) { if ($i -lt 90 -and $j -lt 520) { continue }; if ($x.GetPixel($i, $j).ToArgb() -ne $y.GetPixel($i, $j).ToArgb()) { $k++ } } }; $x.Dispose(); $y.Dispose(); $k }

Add-Type 'using System; using System.Text; using System.Runtime.InteropServices; public static class TR { public struct R { public int L, T, Ri, B; } [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); static void W(IntPtr p, int d, StringBuilder o) { for (var c = GetWindow(p, 5); c != IntPtr.Zero; c = GetWindow(c, 2)) { var s = new StringBuilder(200); GetClassName(c, s, 200); R r; GetWindowRect(c, out r); o.AppendLine(new string((char)32, d * 2) + s + " stil " + GetWindowLong(c, -16).ToString("X") + " ex " + GetWindowLong(c, -20).ToString("X") + " " + r.L + "," + r.T + " " + (r.Ri - r.L) + "x" + (r.B - r.T) + " gorunur " + IsWindowVisible(c)); if (d < 3) W(c, d + 1, o); } } public static string Dok() { var p = FindWindow("Progman", null); var o = new StringBuilder("Progman ex " + GetWindowLong(p, -20).ToString("X") + "\n"); W(p, 1, o); return o.ToString(); } }'
$p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 10; Kapat
Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", "deniz-alti" -Wait
Ayar @{ DesignVersion = 2030; LiveWall = "baloncuk"; Theme = "dark" }
foreach ($m in "A", "B", "C", "D", "F", "G") {
  $env:FD_LIVE_MODE = $m; (New-Object -ComObject Shell.Application).MinimizeAll(); Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "canli-$m"; Start-Sleep -Milliseconds 900; Shot "canli2"
  $f = Fark "canli-$m" "canli2"; Sonuc "yol $m" ($f -gt 8 -and !$p.HasExited) "degisen $f"; [TR]::Dok() | Tee-Object $t -Append; Kapat; Start-Sleep -Seconds 1
}
Get-ChildItem "$dir\*.log" -ErrorAction SilentlyContinue | Get-Content | Select-Object -Last 60 | Set-Content "$o\gunluk.txt"; if (!(Test-Path "$o\gunluk.txt")) { "bos" | Set-Content "$o\gunluk.txt" }
