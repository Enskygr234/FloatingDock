param($yol = "publish\FloatingDock.exe")
$ErrorActionPreference = "Continue"
$exe = (Resolve-Path $yol).Path; $o = New-Item -ItemType Directory -Force cikti; $t = "$o\test.txt"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public static class W { [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern void keybd_event(byte v, byte s, uint f, UIntPtr e); [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d); }'
[void][W]::SystemParametersInfo(0x1043, 0, [IntPtr]1, 3)
Add-Type 'using System; using System.Runtime.InteropServices; public static class W2 { [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e); public static void Bas() { mouse_event(2, 0, 0, 0, UIntPtr.Zero); } public static void Birak() { mouse_event(4, 0, 0, 0, UIntPtr.Zero); } public static void Tikla() { Bas(); System.Threading.Thread.Sleep(60); Birak(); } }'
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


# Magaza resimleri: 1920x1080, ornek verilerle, Turkce ve Ingilizce
function Duvar($d) { Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\w.txt`"", "apply", $d -Wait }
function Temizle { foreach ($t in "System Properties", "Performance Options") { foreach ($q in 1, 2) { $d = [W]::FindWindow("#32770", $t); if ($d -ne [IntPtr]::Zero) { [void][W]::PostMessage($d, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep -Milliseconds 600 } } } }
function DockAc { Fare 20 700; $script:p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 13; Temizle }
Set-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced HideIcons 1; Get-Process explorer -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 6
$env:FD_LANG = "tr"; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Kapat
foreach ($dil in "tr", "en") {
  Get-ChildItem $env:TEMP -Directory -Filter "*ornek*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
  $env:FD_LANG = $dil; $bas = if ($dil -eq "tr") { "Başlat" } else { "Start" }
  Ayar @{ DesignVersion = 2030; Theme = "dark"; DockLook = "plain"; TopStyle = "glow"; Palette = "graphite"; Accent = "auto"; IslandX = 0.5; TopClock = $true; LiveWall = "kar"; DesktopWidgets = $true; WeatherLat = $(if ($dil -eq "tr") { 39.92 } else { 51.51 }); WeatherLon = $(if ($dil -eq "tr") { 32.85 } else { -0.13 }); WeatherPlace = $(if ($dil -eq "tr") { "Ankara" } else { "London" }); WeatherCity = $(if ($dil -eq "tr") { "Ankara" } else { "London" }) }
  Duvar "dag-evi"; DockAc; Shot "$dil-1-masaustu"; [void](Bas $bas); Start-Sleep -Seconds 3; Shot "$dil-2-baslat"; Tus 0x1B; Kapat
  Ayar @{ Theme = "light"; DockLook = "sakura"; TopStyle = "sakura"; Palette = "blossom"; Accent = "rose"; LiveWall = "sakura" }
  Duvar "sakura-dali"; DockAc; foreach ($dx in 0, 6, 12) { Fare ($sc.Width / 2 + $dx) ($sc.Height - 45); Start-Sleep -Milliseconds 500 }; Shot "$dil-3-sakura"
  $k = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", "renk", "--demo" -PassThru; Start-Sleep -Seconds 9; Fare 20 700; Shot "$dil-4-temalar"; $k.Kill(); Kapat
  Ayar @{ Theme = "dark"; DockLook = "night"; TopStyle = "night"; Palette = "lavender"; Accent = "violet"; LiveWall = "yildiz" }
  Duvar "samanyolu"; DockAc; Fare ($sc.Width / 2 - 20) 24; Start-Sleep -Milliseconds 900; [W2]::Tikla(); Start-Sleep -Seconds 2; Fare 20 700; Start-Sleep -Milliseconds 400; Shot "$dil-5-denetim"; Tus 0x1B; Kapat
}
$env:FD_LANG = ""; exit 0
