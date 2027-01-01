$ErrorActionPreference = "Continue"
$exe = (Resolve-Path publish\FloatingDock.exe).Path; $o = New-Item -ItemType Directory -Force cikti; $t = "$o\test.txt"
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


$tr = [regex]"[çğıöşüÇĞİÖŞÜ]"; $gordu = @{ "Türkçe" = 1 }
function Adlar { $s = @(); foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll("Children", (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $script:p.Id))) { $s += $w.Current.Name; foreach ($e in $w.FindAll("Descendants", [System.Windows.Automation.Condition]::TrueCondition)) { $s += $e.Current.Name; $s += $e.Current.HelpText } }; $s | Where-Object { $_ } | Select-Object -Unique }
function Tara($yer) { $a = @(Adlar); foreach ($x in $a) { if ($tr.IsMatch($x) -and !$gordu[$x]) { $gordu[$x] = 1; Yaz "TURKCE KALDI [$yer] $x" } }; "## $yer`n$($a -join "`n")" | Add-Content "$o\metinler.txt" -Encoding utf8; Sonuc "ekran $yer" ($a.Count -ge 3 -and !$script:p.HasExited) "$($a.Count) metin"; Shot "en-$yer" }
function Saniye($s) { Start-Sleep -Milliseconds ([int]($s * 1000)) }
# 1 ayar dosyasi yok, dil otomatik: Ingilizce Windows -> Ingilizce karsilama
Remove-Item Env:FD_LANG -ErrorAction SilentlyContinue; Remove-Item $set -ErrorAction SilentlyContinue
$p = Start-Process $exe -PassThru; Saniye 14; Tara "karsilama"; Sonuc "otomatik dil Ingilizce" ([bool](Bul "Start") -or [bool](Bul "Skip"))
# karsilamadan Turkceye gec: yeniden baslar, karsilama Turkce gelir
$e = Bul "Türkçe"; if ($e) { try { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch { $k = $e.Current.BoundingRectangle; Fare ($k.X + $k.Width / 2) ($k.Y + $k.Height / 2); Saniye 0.3; [W2]::Tikla() } } else { Yaz "HATA dil secimi yok" }
Saniye 14; $kim = Get-CimInstance Win32_Process -Filter "Name='FloatingDock.exe'" | Where-Object { $_.CommandLine -notlike "*--guard*" } | Select-Object -Last 1; $p = Get-Process -Id $kim.ProcessId; Shot "tr-karsilama"; $j = Get-Content $set -Raw | ConvertFrom-Json
Sonuc "karsilamada Turkceye gecti" ($j.Language -eq "tr" -and [bool](Bul "Başlayalım")); Sonuc "karsilama bayragi temizlendi" ($j.WelcomeAgain -eq $false)
Get-Process FloatingDock | Stop-Process -Force; Saniye 2
$env:FD_LANG = "en"; Ayar @{ DesignVersion = 2030; Theme = "dark"; WeatherCity = "London"; WeatherEnabled = $true; DockNotes = $true; DockFocus = $true; DockClips = $true; DockRecord = $true; LockButton = $true; TopCpu = $true; TopRam = $true; TopClock = $true }
# 2 ayar sayfalari
foreach ($s in "dock", "ust", "baslat", "calistir", "duvar", "renk", "magaza", "tema", "performans", "animasyon", "telefon", "alan", "oyun", "kilit", "guncelle", "bilesen") { $p = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", $s, "--demo" -PassThru; Saniye 8; Tara "ayar-$s"; Kapat }
# 3 paneller
foreach ($s in "takvim", "ayarlar", "tepsi", "hava", "muzik", "telefon", "pano", "not", "denetim", "bluetooth") { $p = Start-Process $exe -ArgumentList "--panel", $s, "60", "--demo" -PassThru; Saniye 8; if ($s -eq "hava") { Sonuc "ruzgar yonu Ingilizce" (((Adlar) -join "|") -cmatch "From (N|NE|E|SE|S|SW|W|NW)(\||$)") }; Tara "panel-$s"; Kapat }
# 4 dock, kapsul, Baslat, denetim ekrani, Calistir, yaziyla saat
Ayar @{ DeskClock = "yazi"; DeskClockPlace = "ust"; DesktopWidgets = $true }
Fare 20 500; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Saniye 13; Tara "masaustu"
[void](Bas "Start"); Saniye 3; Tara "baslat"; [void](Bas "All apps"); Saniye 2; Tara "baslat-tumu"; Tus 0x1B; Saniye 1
[void](Bas "Start"); Saniye 2; Harfler "WIFI"; Saniye 1.5; Tara "baslat-arama"; Tus 0x1B; Tus 0x1B; Saniye 1
Fare ($sc.Width / 2 - 20) 24; Saniye 0.9; [W2]::Tikla(); Saniye 2; Tara "denetim"; Tus 0x1B; Saniye 1
Add-Type 'using System; using System.Runtime.InteropServices; public static class W3 { [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e); public static void Sag() { mouse_event(8, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(16, 0, 0, 0, UIntPtr.Zero); } }'
Fare ($sc.Width / 2 - 20) 24; Saniye 0.9; [W3]::Sag(); Saniye 1.5; Tara "kapsul-menu"; Tus 0x1B; Saniye 1
$e = Bul "Start"; $k = $e.Current.BoundingRectangle; Fare ($k.X - 6) ($k.Y + $k.Height / 2); Saniye 0.5; [W3]::Sag(); Saniye 1.5; Tara "dock-menu"; Tus 0x1B; Saniye 1
[W]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero); Tus 0x52; [W]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero); Saniye 2; Tara "calistir"; Tus 0x1B; Saniye 1
Sonuc "dock Ingilizce ayakta" (!$p.HasExited); Kapat
# 4b bir haftalik kullanicidan bir kez puan isteme
$env:FD_RATE_TEST = "1"; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; $pg = $false; foreach ($q in 1..40) { Saniye 0.3; if (((Adlar) -join "|") -match "How do you like Winterdeck") { $pg = $true; Saniye 0.6; Shot "en-puan"; break } }; Sonuc "puan hatirlatmasi" $pg; Kapat; Remove-Item Env:FD_RATE_TEST; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "puan bir kez sorulur" ($j.RateAsked -eq $true -and $j.FirstSeen.Length -eq 10) $j.FirstSeen
# 5 ayarda arama iki dilde
$p = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", "dock", "--demo" -PassThru; Saniye 8; $e = Bul "Search settings"; if ($e) { $e.SetFocus(); Saniye 0.5; Harfler "WALLPAPER"; Saniye 1.5; Tara "ayar-arama"; Sonuc "ayar aramasi Ingilizce" ([bool](Bul "Wallpaper")) } else { Yaz "HATA arama kutusu yok" }; Kapat
# 6 Turkce bozulmadi mi
$env:FD_LANG = "tr"; foreach ($s in "ust", "renk") { $p = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", $s, "--demo" -PassThru; Saniye 8; $a = @(Adlar); Sonuc "Turkce $s" (($a -join " ") -match "Görünüm" -and !(($a -join " ") -match "\bLook\b|Opacity")); Shot "tr-$s"; Kapat }
$l = "$dir\error.log"; if (Test-Path $l) { Copy-Item $l "$o\gunluk.txt"; Yaz "gunluk var" } else { "" | Set-Content "$o\gunluk.txt"; Yaz "gunluk bos" }
exit 0
