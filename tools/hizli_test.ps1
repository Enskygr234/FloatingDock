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

# ilk acilis (Hos geldin penceresi), sonra ayar dosyasi olusur
$p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Kapat
# takimlar: acik ve koyu
if ($env:TEMALAR) { foreach ($tm in "light", "dark") {
  foreach ($x in @("sakura", "sakura", "blossom", "rose"), @("cloud", "cloud", "sky", "ice"), @("candy", "candy", "blossom", "violet"), @("berry", "berry", "blossom", "rose"), @("meadow", "meadow", "meadow", "green"), @("night", "night", "lavender", "violet"), @("ocean", "ocean", "sky", "teal"), @("autumn", "autumn", "sand", "coral"), @("plain", "classic", "graphite", "auto")) {
    Ayar @{ DesignVersion = 2030; Theme = $tm; DockLook = $x[0]; TopStyle = $x[1]; Palette = $x[2]; Accent = $x[3]; TopClock = $true; IslandX = 0.5 }
    Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11
    Shot "alt-$tm-$($x[0])" $alt; Shot "ust-$tm-$($x[0])" $ust
    if ($tm -eq "light") { foreach ($dx in 0, 4, 8) { Fare ($sc.Width / 2 + $dx) ($sc.Height - 45); Start-Sleep -Milliseconds 500 }; Shot "alt-hareket-$($x[0])" $alt }
    Sonuc "tema $tm $($x[0])" (!$p.HasExited); Kapat
  }
} }
# denetim ekrani
Ayar @{ DesignVersion = 2030; TopStyle = "glow"; DockLook = "plain"; Theme = "dark"; IslandX = 0.5 }
foreach ($d in "gol-evi", "samanyolu", "sakura-dali") {
  Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", $d -Wait
  Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11
  Fare ($sc.Width / 2 - 20) 24; Start-Sleep -Milliseconds 900; [W2]::Tikla(); foreach ($q in 1..4) { Shot "acilis-$d-$q" (New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 260), 0, 520, 380) }; Start-Sleep -Seconds 2; Shot "denetim-$d"; Sonuc "denetim acildi $d" ([bool](Bul "Wi-Fi, a") -and !$p.HasExited)
  if ($d -eq "samanyolu") {
    [void](Bas "Rahatsız etme"); Start-Sleep -Milliseconds 700; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "denetim rahatsiz etme" ($j.DoNotDisturb -eq $true); [void](Bas "Rahatsız etme")
    [void](Bas "Güç"); Start-Sleep -Milliseconds 700; [void](Bas "Kapat"); Start-Sleep -Milliseconds 700; Fare ($sc.Width / 2 + 100) 147; [W2]::Bas(); Start-Sleep -Milliseconds 80; [W2]::Birak(); Start-Sleep -Milliseconds 300; Shot "denetim-guc"; [void](Bas "Müzik düğmeleri"); Start-Sleep -Milliseconds 700; Shot "denetim-muzik"; Sonuc "guc iki dokunus" ([bool](Bul "Kapat, emin misin"))
    Tus 0x1B; Start-Sleep -Seconds 1; Sonuc "denetim esc ile kapandi" (!(Bul "Wi-Fi, a"))
    Fare ($sc.Width / 2 - 20) 24; Start-Sleep -Milliseconds 300; [W2]::Bas(); foreach ($y in 28, 36, 46, 60) { Fare ($sc.Width / 2 - 20) $y; Start-Sleep -Milliseconds 60 }; [W2]::Birak(); Start-Sleep -Seconds 2; Sonuc "asagi cekince acildi" ([bool](Bul "Wi-Fi, a"))
    [void](Bas "Bluetooth cihazları"); Start-Sleep -Seconds 2; Shot "denetim-bt"; Sonuc "bluetooth listesi acildi" (!$p.HasExited) }
  Kapat
}
# baslat ve dock'un simdiki hali
foreach ($tm in "light", "dark") { Ayar @{ Theme = $tm; TopStyle = "classic"; DockLook = "plain"; Palette = "graphite" }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "dock-$tm"
  if (Bas "Başlat") { Start-Sleep -Seconds 3; Shot "baslat-$tm"; Tus 0x1B; Start-Sleep -Seconds 1; Shot "baslat-$tm-kapandi" }; Sonuc "baslat $tm" (!$p.HasExited); Kapat }
# temalar butun panellere isliyor mu
foreach ($x in @("light", "sakura", "sakura"), @("dark", "night", "night"), @("light", "cloud", "gold"), @("dark", "ocean", "ocean"), @("dark", "sakura", "rainbow")) {
  Ayar @{ Theme = $x[0]; DockLook = $x[1]; TopStyle = $x[2]; Palette = "graphite"; Accent = "auto" }; Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; $ad = "giyim-$($x[1])-$($x[0])"
  Fare ($sc.Width / 2 + 182) ($sc.Height - 47); Start-Sleep -Milliseconds 500; [W2]::Tikla(); Start-Sleep -Seconds 2; Shot "$ad-wifi"; Tus 0x1B; Start-Sleep -Milliseconds 800
  Fare ($sc.Width / 2 - 20) 24; Start-Sleep -Milliseconds 900; [W2]::Tikla(); Start-Sleep -Seconds 2; Fare 20 600; Start-Sleep -Milliseconds 500; Shot "$ad-denetim"; Tus 0x1B; Start-Sleep -Milliseconds 800
  if (Bas "Başlat") { Start-Sleep -Seconds 3; Shot "$ad-baslat"; Tus 0x1B; Start-Sleep -Milliseconds 800 }
  Sonuc "temali paneller $ad" (!$p.HasExited); Kapat }
# dock'tan uzayan Baslat: arama, tum uygulamalar, guc onayi, dock dugmeleri, uygulama acma; ayardan tam ekran
Ayar @{ Theme = "dark"; DockLook = "plain"; TopStyle = "classic" }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12
[void](Bas "Başlat"); foreach ($q in 1..3) { Shot "uzama-$q" }; Start-Sleep -Seconds 2; Harfler "NOTE"; Start-Sleep -Seconds 1; Shot "uzama-arama"; Sonuc "baslat arama" ([bool](Bul "Notepad") -and [bool](Bul '"note" i'))
foreach ($q in 1..4) { Tus 8 }; Start-Sleep -Milliseconds 600; [void](Bas "Tüm uygulamalar"); Start-Sleep -Seconds 2; Shot "uzama-tumu"; Sonuc "baslat tum uygulamalar" ([bool](Bul "Sabitlenenlere dön")); [void](Bas "Sabitlenenlere dön"); Start-Sleep -Milliseconds 700
[void](Bas "Bilgisayarı kapat"); Start-Sleep -Milliseconds 700; Shot "uzama-guc"; Sonuc "baslat guc onayi" ([bool](Bul "Bilgisayarı kapat, emin misin"))
Fare ($sc.Width / 2 + 182) ($sc.Height - 47); Start-Sleep -Milliseconds 700; Shot "uzama-dockustu"; [W2]::Tikla(); Start-Sleep -Seconds 2; Shot "uzama-wifi"; Sonuc "acikken dock dugmesi calisiyor" ([bool](Bul "Wi-Fi ağları")); Tus 0x1B; Start-Sleep -Seconds 1
[void](Bas "Başlat"); Start-Sleep -Seconds 2; Harfler "NOTEPAD"; Start-Sleep -Seconds 1; Tus 0x0D; Start-Sleep -Seconds 4; Shot "uzama-acildi"; Sonuc "aramadan uygulama acildi" ([bool](Get-Process notepad -ErrorAction SilentlyContinue)); Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
Sonuc "uzayan baslat ayakta" (!$p.HasExited); Kapat
Ayar @{ StartStyle = "full" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; [void](Bas "Başlat"); Start-Sleep -Seconds 3; Shot "tamekran-baslat"; Sonuc "tam ekran baslat" (!$p.HasExited); Kapat; Ayar @{ StartStyle = "dock" }
# hareketli duvar kagidi
Add-Type 'using System; using System.Runtime.InteropServices; using System.Collections.Generic; public static class LW { public delegate bool E(IntPtr h, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, E f, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); public static int Say() { int k = 0; E f = (h, l) => { var s = new System.Text.StringBuilder(99); GetWindowText(h, s, 99); if (s.ToString() == "FloatingDock Hareketli" && IsWindowVisible(h)) k++; return true; }; EnumChildWindows(FindWindow("Progman", null), f, IntPtr.Zero); return k; } }'
function Fark($a, $b) { $x = New-Object System.Drawing.Bitmap "$o\$a.png"; $y = New-Object System.Drawing.Bitmap "$o\$b.png"; $k = 0; for ($i = 10; $i -lt $sc.Width - 330; $i += 5) { for ($j = 90; $j -lt $sc.Height - 170; $j += 5) { if ($i -lt 90 -and $j -lt 520) { continue }; if ($x.GetPixel($i, $j).ToArgb() -ne $y.GetPixel($i, $j).ToArgb()) { $k++ } } }; $x.Dispose(); $y.Dispose(); $k }
Ayar @{ DesignVersion = 2030; DockLook = "plain"; TopStyle = "classic"; Palette = "graphite"; Accent = "auto"; Theme = "dark" }
# Pro: masaustu saatleri, muzige uyan dock, kendi videon
(New-Object -ComObject Shell.Application).MinimizeAll()
foreach ($w in "dag-evi", "gol-evi", "samanyolu", "bulut-denizi", "pembe-bulutlar", "sakura-dali") { Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", $w -Wait
  Ayar @{ Theme = "dark"; DockLook = "plain"; TopStyle = "classic"; DesktopWidgets = $false; DeskClock = "dag"; DeskClockSize = 100; DeskClockInk = "beyaz" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Fare 20 600; Shot "saat-$w"; Sonuc "manzarali saat $w" (!$p.HasExited); Kapat }
Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", "dag-evi" -Wait
foreach ($x in @("buyuk", "ust"), @("yigin", "sagust"), @("elyazi", "orta"), @("yazi", "solalt"), @("duvar", "solust")) { Ayar @{ DeskClock = $x[0]; DeskClockPlace = $x[1] }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Shot "saat-$($x[0])"; Sonuc "saat $($x[0])" (!$p.HasExited); Kapat }
foreach ($x in @("dag-evi", "dag", "cam", $false), @("gol-evi", "buyuk", "cam", $false), @("pembe-bulutlar", "yigin", "cam", $false), @("sakura-dali", "elyazi", "beyaz", $true), @("samanyolu", "buyuk", "altin", $false), @("dag-evi", "yigin", "cizgi", $false), @("derin-mavi", "yazi", "cam", $true), @("bulut-denizi", "dag", "cam", $false)) {
  Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", $x[0] -Wait; Ayar @{ DeskClock = $x[1]; DeskClockInk = $x[2]; DeskClockBox = $x[3]; DeskClockPlace = "ust" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Shot "doku-$($x[0])-$($x[1])-$($x[2])"; Sonuc "saat dokusu $($x[1]) $($x[2])" (!$p.HasExited); Kapat }
Ayar @{ DeskClock = ""; DeskClockInk = "beyaz"; DeskClockBox = $false; DockSong = $true }
foreach ($tm in "dark", "light") { Ayar @{ Theme = $tm }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "sarki-$tm"; [void](Bas "Başlat"); Start-Sleep -Seconds 3; Shot "sarki-$tm-baslat"; Tus 0x1B; Sonuc "sarki rengi $tm" (!$p.HasExited); Kapat }
Ayar @{ Theme = "dark"; DockSong = $false; LiveWall = "video"; LiveVideo = "$PSScriptRoot\deneme.mp4" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "video-1"; Start-Sleep -Milliseconds 1300; Shot "video-2"; Start-Sleep -Seconds 7; Shot "video-3"; Start-Sleep -Milliseconds 1300; Shot "video-4"
$f = Fark "video-1" "video-2"; $g = Fark "video-3" "video-4"; Sonuc "kendi videosu oynuyor" ($f -gt 2) "degisen $f"; Sonuc "video bitince basa donuyor" ($g -gt 2) "degisen $g"
$c0 = $p.TotalProcessorTime; Start-Sleep -Seconds 10; $p.Refresh(); Yaz "video islemci: 10 sn'de $([Math]::Round(($p.TotalProcessorTime - $c0).TotalMilliseconds)) ms, bellek $([Math]::Round($p.PrivateMemorySize64 / 1MB)) MB"; Kapat
foreach ($q in 1..6) { $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "tekrar-a"; Start-Sleep -Milliseconds 1300; Shot "tekrar-b"; $f = Fark "tekrar-a" "tekrar-b"; if ($f -le 2) { Shot "tekrar-dondu-$q"; Start-Sleep -Seconds 12; Shot "tekrar-c"; Start-Sleep -Milliseconds 1300; Shot "tekrar-d"; $f = Fark "tekrar-c" "tekrar-d"; Yaz "video $q ilk bakista donuktu" }; Sonuc "video deneme $q" ($f -gt 2) "degisen $f, pencere $([LW]::Say())"; Kapat }
Set-Content "$o\bozuk.mp4" "bu video degil"; Ayar @{ LiveVideo = "$o\bozuk.mp4" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "video-bozuk"; Sonuc "bozuk video cokertmiyor" (!$p.HasExited); Kapat
Ayar @{ LiveVideo = "C:\yok\yok.mp4" }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Sonuc "silinmis video cokertmiyor" (!$p.HasExited -and [LW]::Say() -eq 0); Kapat; Ayar @{ LiveWall = ""; LiveVideo = ""; DesktopWidgets = $true }
foreach ($x in @("bilesen", 0), @("duvar", 0)) { $p = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", $x[0], "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "ayar-$($x[0])"; if ($x[0] -eq "bilesen") { Sonuc "saat ayari secildi" (Bas "Masaüstü saati: Büyük"); Start-Sleep -Seconds 1; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "saat ayari kaydi" ($j.DeskClock -eq "buyuk") }; Kapat }; Ayar @{ DeskClock = "" }
# Windows tusu: arayuz takilirken bile bizim Baslat acilmali, Windows'unki acilmamali
Add-Type 'using System; using System.Text; using System.Runtime.InteropServices; public static class OnP { [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); public static uint Pid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; } }'
foreach ($tk in "0", "1") {
  $env:FD_TIKA = $tk; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds $(if ($tk -eq "1") { 30 } else { 11 }); $iyi = 0; $kotu = 0
  foreach ($q in 1..6) { Tus 0x5B; Start-Sleep -Seconds $(if ($tk -eq "1") { 7 } else { 3 }); $ad = (Get-Process -Id ([OnP]::Pid()) -ErrorAction SilentlyContinue).ProcessName; if ($ad -eq "FloatingDock") { $iyi++ } elseif ($ad -match "StartMenu|SearchHost|ShellExperience") { $kotu++ }; if ($q -eq 1) { Shot "wintus-$tk" }; Tus 0x1B; Start-Sleep -Seconds $(if ($tk -eq "1") { 6 } else { 1 }) }
  Sonuc "windows tusu takilma=$tk" ($iyi -ge 5 -and $kotu -eq 0) "bizim $iyi, windows $kotu"; Kapat }
$env:FD_TIKA = ""
# tam ekran Baslat dock'un temasini giyer ("Winter" tonu secili kalsa da)
foreach ($x in @("candy", "dark"), @("berry", "light"), @("plain", "dark")) {
  Ayar @{ StartStyle = "full"; StartTint = "winter"; DockLook = $x[0]; Theme = $x[1] }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; [void](Bas "Başlat"); Start-Sleep -Seconds 3; Shot "tambaslat-$($x[0])"
  $m = New-Object System.Drawing.Bitmap "$o\tambaslat-$($x[0]).png"; $c = $m.GetPixel($sc.Width - 30, 300); $m.Dispose(); $lac = ($c.B -gt $c.R + 25) -and ($c.R -lt 40); Sonuc "tam ekran baslat temasi $($x[0])" ($lac -eq ($x[0] -eq "plain")) "$($c.R),$($c.G),$($c.B)"; Kapat }
Ayar @{ StartStyle = "dock"; StartTint = "theme"; DockLook = "plain"; Theme = "dark" }
# canli takip: buyuyen indirme + sayac + kayit
$ind = (New-Object -ComObject Shell.Application).NameSpace("shell:Downloads").Self.Path; $yar = "$ind\Oyun Yamasi.zip.opdownload"
Ayar @{ DesignVersion = 2030; Theme = "dark"; TopStyle = "classic"; IslandX = 0.5; DockRecord = $true; LiveTrack = $true; RecCount = $false }; $env:FD_REC = "gdi"
$is = Start-Job -ArgumentList $yar { param($y) $f = [IO.File]::Open($y, "Create", "Write", "ReadWrite, Delete"); $b = New-Object byte[] 1500000; foreach ($i in 1..400) { $f.Write($b, 0, $b.Length); $f.Flush(); Start-Sleep -Milliseconds 300 }; $f.Close() }
Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 14; Shot "canli-indirme" $ust; Sonuc "indirme yuvarlagi" ([bool](Bul "Canlı: İndirme"))
[void](Bas "Ekran kaydı"); Start-Sleep -Seconds 4; Shot "canli-kayit" $ust; Sonuc "kayit varken indirme yaninda" ([bool](Bul "Canlı: İndirme"))
$e = Bul "Canlı: İndirme"; if ($e) { $k = $e.Current.BoundingRectangle; Fare ($k.X + $k.Width / 2) ($k.Y + $k.Height / 2); Start-Sleep -Milliseconds 300; [W2]::Tikla() }; Start-Sleep -Milliseconds 1500; Shot "canli-ayrinti" (New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 300), 0, 600, 90); Sonuc "yuvarlaga basinca ayrinti, kayit yuvarlak oldu" ([bool](Bul "Canlı: Ekran kaydı"))
Start-Sleep -Seconds 8; Sonuc "sonra kayda dondu" ([bool](Bul "Kaydı durdur")); [void](Bas "Kaydı durdur"); Start-Sleep -Seconds 3
Stop-Job $is; Remove-Job $is -Force; Start-Sleep -Seconds 1; Remove-Item $yar -Force -ErrorAction SilentlyContinue; Start-Sleep -Seconds 11; Sonuc "indirme bitince yuvarlak gitti" (!(Bul "Canlı: İndirme")); $p.Refresh(); $c0 = $p.TotalProcessorTime; Start-Sleep -Seconds 10; $p.Refresh(); Yaz "bosta islemci: 10 sn'de $([Math]::Round(($p.TotalProcessorTime - $c0).TotalMilliseconds)) ms"; Kapat
$env:FD_REC = ""; Ayar @{ RecCount = $true; DockRecord = $false }
# ekran kaydi: iki yol + yapay ses
$vid = Join-Path ([Environment]::GetFolderPath("MyVideos")) "Ekran kayıtları"
foreach ($x in @("ton", $false), @("gdi", $true), @("ton takil", $true)) {
  Ayar @{ DesignVersion = 2030; Theme = "dark"; TopStyle = "classic"; IslandX = 0.5; DockRecord = $x[1]; RecSound = $true; RecSafe = $false }; $env:FD_REC = $x[0]; Remove-Item "$vid\*.mp4" -ErrorAction SilentlyContinue
  Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11
  if ($x[1]) { Fare 300 500; Sonuc "kayit dock dugmesi" (Bas "Ekran kaydı") } else { Fare ($sc.Width / 2 - 20) 24; Start-Sleep -Milliseconds 900; [W2]::Tikla(); Start-Sleep -Seconds 2; Shot "kayit-panel"; Sonuc "kayit panel dugmesi" (Bas "Ekran kaydı") }
  Start-Sleep -Milliseconds 900; Shot "kayit-sayac-$($x[0])"; Start-Sleep -Milliseconds 3400; $p.Refresh(); $c0 = $p.TotalProcessorTime
  foreach ($q in 0..15) { Fare (150 + 45 * $q) (300 + 8 * $q); Start-Sleep -Milliseconds 300 }; $p.Refresh(); Yaz "kayit islemci $($x[0]): 5 sn'de $([Math]::Round(($p.TotalProcessorTime - $c0).TotalMilliseconds)) ms, bellek $([Math]::Round($p.PrivateMemorySize64 / 1MB)) MB"
  Shot "kayit-kapsul-$($x[0])" $ust; if ($x[1]) { Shot "kayit-dock" $alt }
  if ($x[0] -like "*takil*") { Start-Sleep -Seconds 9; Shot "kayit-kurtarma" $ust }
  # gercek fare: kapsuldeki kare dugme
  $e = Bul "Kaydı durdur"; if ($x[1] -and $x[0] -eq "gdi") { Sonuc "kayit durdur dugmesi gdi" (Bas "Kaydı durdur") } else { Fare ($sc.Width / 2 + 49) 25; Start-Sleep -Milliseconds 500; [W2]::Tikla(); Start-Sleep -Milliseconds 120; Shot "kayit-kaydediliyor-$($x[0])" $ust; Start-Sleep -Milliseconds 700; Sonuc "kayit durdur fareyle $($x[0])" ([bool]$e -and !(Bul "Wi-Fi, a")) }
  Start-Sleep -Milliseconds 2500; Sonuc "kayit gercekten durdu $($x[0])" (!(Get-ChildItem $vid -Filter *.mp4 -ErrorAction SilentlyContinue | Where-Object { try { $h = [IO.File]::Open($_.FullName, "Open", "ReadWrite", "None"); $h.Close(); $false } catch { $true } })); Shot "kayit-bitti-$($x[0])"
  $v = Get-ChildItem $vid -Filter *.mp4 -ErrorAction SilentlyContinue | Select-Object -Last 1; Sonuc "kayit dosyasi $($x[0])" ($v -and $v.Length -gt 20000 -and !$p.HasExited) "$($v.Length)"; if ($v) { Copy-Item $v.FullName "$o\kayit-$($x[0]).mp4" }
  Kapat
}
$j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "takilinca guvenli yola gecti" ($j.RecSafe -eq $true); $env:FD_REC = ""; Ayar @{ DockRecord = $false; RecSafe = $false }
if ($env:DUVAR) { foreach ($x in @("dag-evi", "kar"), @("samanyolu", "yildiz"), @("sakura-dali", "sakura"), @("bulut-denizi", "bulut"), @("derin-mavi", "baloncuk"), @("gol-evi", "ates"), @("yagmurlu-cam", "yagmur"), @("pembe-bulutlar", "kalp")) {
  Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "apply", $x[0] -Wait; Ayar @{ LiveWall = $x[1] }
  (New-Object -ComObject Shell.Application).MinimizeAll(); Fare 20 600; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "canli-$($x[1])"; Start-Sleep -Milliseconds 900; Shot "canli2"
  $f = Fark "canli-$($x[1])" "canli2"; Sonuc "hareketli $($x[1])" ([LW]::Say() -ge 1 -and $f -gt 2 -and !$p.HasExited) "pencere $([LW]::Say()), degisen nokta $f"
  if ($x[1] -eq "kar") {
    $c0 = $p.TotalProcessorTime; Start-Sleep -Seconds 10; $p.Refresh(); Yaz "hareketli islemci (ekran karti yok, yazilimla): 10 sn'de $([Math]::Round(($p.TotalProcessorTime - $c0).TotalMilliseconds)) ms, bellek $([Math]::Round($p.PrivateMemorySize64 / 1MB)) MB"
    $n = Start-Process notepad -WindowStyle Maximized -PassThru; Start-Sleep -Seconds 6; $p.Refresh(); $c0 = $p.TotalProcessorTime; Start-Sleep -Seconds 10; $p.Refresh(); Yaz "buyuk pencere acikken islemci: $([Math]::Round(($p.TotalProcessorTime - $c0).TotalMilliseconds)) ms"; Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
    Stop-Process -Name explorer -Force; Start-Sleep -Seconds 12; if (!(Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer; Start-Sleep -Seconds 8 }; Start-Sleep -Seconds 16; Shot "canli-gezgin"; Sonuc "Gezgin yeniden baslayinca geri geldi" ([LW]::Say() -ge 1 -and !$p.HasExited)
    Get-Process explorer | Where-Object MainWindowTitle | ForEach-Object { [void]$_.CloseMainWindow() } }
  Kapat; Start-Sleep -Seconds 1; if ($x[1] -eq "sakura") { Shot "canli-kapaninca"; Sonuc "dock kapaninca pencere gitti" ([LW]::Say() -eq 0) }
}
}
Ayar @{ LiveWall = "" }; Start-Process $exe -ArgumentList "--wallpaper-test", "`"$o\uygula.txt`"", "restore" -Wait
# kendi teman
$p = Start-Process $exe -ArgumentList "--panel", "kisisel", "60", "tema", "--demo" -PassThru; Start-Sleep -Seconds 9; Shot "tema-1"
[void](Bas "Süs: Kurdele"); Start-Sleep -Seconds 1; [void](Bas "Süzülen: Yıldız"); Start-Sleep -Seconds 1; [void](Bas "Kodu kopyala"); Start-Sleep -Seconds 1; $kod = Get-Clipboard -Raw; Sonuc "tema kodu" ($kod -like "WINTER-*") $kod
[void](Bas "Kaydet ve kullan"); Start-Sleep -Seconds 2; Shot "tema-2"; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "tema kaydi" (@($j.OwnThemes).Count -eq 1 -and $j.DockLook -eq "own:$(@($j.OwnThemes)[0].Id)" -and $j.TopStyle -eq $j.DockLook -and @($j.OwnThemes)[0].Orn -eq "bow") "$($j.DockLook) $($j.Palette)"
[void](Bas "Şansıma"); Start-Sleep -Seconds 1; Set-Clipboard $kod; [void](Bas "Kod yapıştır"); Start-Sleep -Seconds 1; Sonuc "tema kodunu geri okuma" ([bool](Bul "Süs: Kurdele, seçili") -and [bool](Bul "Süzülen: Yıldız, seçili"))
Set-Clipboard "WINTER-bozukkod"; [void](Bas "Kod yapıştır"); Start-Sleep -Seconds 1; Sonuc "bozuk kod reddedildi" ([bool](Bul "Panoda tema kodu yok") -and !$p.HasExited); Kapat
foreach ($tm in "light", "dark") { Ayar @{ Theme = $tm; TopClock = $true }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "tema-dock-$tm"; Sonuc "kendi temasi dock'ta $tm" (!$p.HasExited); Kapat }
$p = Start-Process $exe -ArgumentList "--panel", "kisisel", "30", "duvar", "--demo" -PassThru; Start-Sleep -Seconds 14; Shot "merkez-duvar"; Kapat
Ayar @{ DockLook = "own:silinmis"; TopStyle = "own:silinmis"; OwnThemes = @() }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Sonuc "silinmis tema cokertmiyor" (!$p.HasExited); Kapat
# ust kapsul: kucuk hali ve ustune gelince acilan serit
Ayar @{ DockLook = "plain"; Palette = "graphite"; Accent = "auto"; Theme = "dark" }
foreach ($st in "classic", "pulse") {
  Ayar @{ TopStyle = $st }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "kap-$st" $ust
  Fare ($sc.Width / 2 - 100) 24; Start-Sleep -Milliseconds 300; Fare ($sc.Width / 2 - 98) 25; Start-Sleep -Milliseconds 2200; Shot "kapx-$st" $ust
  if ($st -in "pulse", "glow", "orbit") { $kk = New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 260), 0, 520, 75; Fare 20 400; Start-Sleep -Seconds 2; $h = @(); foreach ($q in 1..4) { Shot "isik-$st-$q" $kk; $h += (Get-FileHash "$o\isik-$st-$q.png").Hash; Start-Sleep -Milliseconds 730 }; Sonuc "isik oynuyor $st" (@($h | Select-Object -Unique).Count -ge 3) }
  Fare 20 400; Start-Sleep -Milliseconds 1500; Sonuc "kapsul $st" (!$p.HasExited)
  if ($st -in "galaxy", "gold", "lava", "coffee", "rainbow", "pixel") { $n = Start-Process notepad -WindowStyle Maximized -PassThru; Start-Sleep -Seconds 4; Shot "yuz-$st" (New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 60), 0, 120, 36); Stop-Process -Id $n.Id -Force -ErrorAction SilentlyContinue; Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force }
  Kapat
}
Ayar @{ TopStyle = "pulse"; PulseEyes = $true }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "kap-pulsegoz" $ust; Sonuc "nabiz iki goz" (!$p.HasExited); Kapat; Ayar @{ PulseEyes = $false }
# magaza: al, kullan, geri don, kaldir
Ayar @{ DesignVersion = 2030; Theme = "light"; DockLook = "plain"; TopStyle = "classic"; Palette = "graphite"; Accent = "auto"; ShopOwned = @(); LiveWall = "" }
$p = Start-Process $exe -ArgumentList "--panel", "kisisel", "150", "magaza", "--demo" -PassThru; Start-Sleep -Seconds 12; Shot "magaza-1"; Sonuc "magaza acildi" ([bool](Bul "Mağaza: Kar Küresi, Ücretsiz"))
[void](Bas "Mağaza: Satürn"); Start-Sleep -Seconds 7; Shot "magaza-2"; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "tema alindi" (@($j.ShopOwned) -contains "saturn" -and $j.DockLook -eq "own:m-saturn" -and $j.TopStyle -eq "own:m-saturn" -and $j.LiveWall -eq "yildiz") "$($j.DockLook) $($j.Palette) $($j.LiveWall)"
Sonuc "tema kullaniliyor" ([bool](Bul "Mağaza: Satürn, Kullanılıyor")); [void](Bas "Önceki görünüme dön"); Start-Sleep -Seconds 5; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "onceki gorunume dondu" ($j.DockLook -eq "plain" -and $j.TopStyle -eq "classic" -and $j.Palette -eq "graphite" -and $j.LiveWall -eq "") "$($j.DockLook) $($j.TopStyle)"
foreach ($r in "Kış", "Tatlı", "Gece", "Oyuncu", "Doğa", "Müzik", "Takımlar", "Hareketli duvarlar", "Kapsüller") { [void](Bas "Raf: $r"); Start-Sleep -Seconds 2; Shot "magaza-raf-$($r.Substring(0, 3))"; Sonuc "raf $r" ([bool](Bul "Raf: $r") -and !$p.HasExited) }
[void](Bas "Raf: Aldıkların"); Start-Sleep -Seconds 2; Sonuc "aldiklarin rafi" ([bool](Bul "Mağaza: Satürn, Kullan")); [void](Bas "Kaldır: Satürn"); Start-Sleep -Seconds 2; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "aldigini kaldirdi" (@($j.ShopOwned).Count -eq 0); Kapat
foreach ($x in @("saturn", "dark"), @("neon-arena", "dark"), @("mantar-evi", "light"), @("kraliyet", "light"), @("lo-fi", "dark"), @("elmas-madeni", "light"), @("yildirim", "dark"), @("ates-ejderi", "dark"), @("cam-kokusu", "light"), @("yonca", "light")) {
  Ayar @{ Theme = $x[1]; ShopOwned = @($x[0]); DockLook = "own:m-$($x[0])"; TopStyle = "own:m-$($x[0])" }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 10; foreach ($dx in 0, 5) { Fare ($sc.Width / 2 + $dx) ($sc.Height - 45); Start-Sleep -Milliseconds 700 }; Shot "mt-$($x[0])" $alt; Shot "mk-$($x[0])" $ust; Sonuc "magaza temasi $($x[0])" (!$p.HasExited); Kapat }
Ayar @{ DockLook = "own:m-yok"; TopStyle = "own:m-yok"; ShopOwned = @("yok") }; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 9; Sonuc "olmayan magaza temasi cokertmiyor" (!$p.HasExited); Kapat; Ayar @{ ShopOwned = @(); DockLook = "plain"; TopStyle = "classic" }
# notlar
Remove-Item "$dir\notlar.json" -ErrorAction SilentlyContinue
Ayar @{ Theme = "light"; DockLook = "sakura"; TopStyle = "sakura"; Palette = "blossom"; Accent = "rose"; DockNotes = $true; DockFocus = $true }
$p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11
if (Bas "Hızlı notlar") { Start-Sleep -Seconds 2; Harfler "OKUL"; Tus 0x0D; Harfler "ODEV"; Tus 0x0D; Start-Sleep -Seconds 1; Shot "not-yazildi"
  $n = @(Get-Content "$dir\notlar.json" -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json); Sonuc "not eklendi" ($n.Count -eq 2 -and $n[0].Text -eq "odev") ($n.Text -join "|")
  [void](Bas "Yapıldı"); Start-Sleep -Milliseconds 700; $n = @(Get-Content "$dir\notlar.json" -Raw | ConvertFrom-Json); Sonuc "not isaretlendi" (@($n | Where-Object Done).Count -eq 1)
  [void](Bas "Sil"); Start-Sleep -Milliseconds 700; $n1 = @(Get-Content "$dir\notlar.json" -Raw | ConvertFrom-Json).Count; Shot "not-silindi"
  [void](Bas "Geri al"); Start-Sleep -Milliseconds 700; $n2 = @(Get-Content "$dir\notlar.json" -Raw | ConvertFrom-Json).Count; Sonuc "not silme ve geri alma" ($n1 -eq 1 -and $n2 -eq 2) "$n1 $n2"
  [void](Bas "Notu düzenle: odev"); Start-Sleep -Milliseconds 700; Harfler "LER"; Tus 0x0D; Start-Sleep -Milliseconds 700; $n = @(Get-Content "$dir\notlar.json" -Raw | ConvertFrom-Json); Sonuc "not duzenleme" ($n.Text -contains "odevler") ($n.Text -join "|") }
Tus 0x1B; Start-Sleep -Seconds 1
# odak
if (Bas "Odak modunu başlat") { Start-Sleep -Seconds 2; Shot "odak"; Sonuc "odak basladi" ([bool](Bul "Odak modunu bitir")); [void](Bas "Odak modunu bitir"); Start-Sleep -Seconds 1; Sonuc "odak bitti" ([bool](Bul "Odak modunu başlat")) }
Kapat
$p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; [void](Bas "Hızlı notlar"); Start-Sleep -Seconds 2; Sonuc "notlar yeniden acilista duruyor" ([bool](Bul "Notu düzenle: odevler")); Kapat
"bozuk{" | Set-Content "$dir\notlar.json"; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 10; [void](Bas "Hızlı notlar"); Start-Sleep -Seconds 1; Sonuc "bozuk not dosyasi cokertmiyor" (!$p.HasExited -and (Test-Path "$dir\notlar.json.bozuk")); Kapat; Remove-Item "$dir\notlar.json*"
# paneller ve ayar sayfalari
foreach ($tm in "light", "dark") {
  Ayar @{ Theme = $tm }
  $p = Start-Process $exe -ArgumentList "--panel", "not", "9", "--demo" -PassThru; Start-Sleep -Seconds 6; Shot "panel-not-$tm"; Kapat
  foreach ($c in "dock", "renk", "ust") { $p = Start-Process $exe -ArgumentList "--panel", "kisisel", "20", $c, "--demo" -PassThru; Start-Sleep -Seconds 8; Shot "merkez-$c-$tm"
    if ($tm -eq "light" -and $c -eq "renk") { [void](Bas "Takım: Çilek"); Start-Sleep -Seconds 2; $j = Get-Content $set -Raw | ConvertFrom-Json; Sonuc "takim secimi" ($j.DockLook -eq "berry" -and $j.TopStyle -eq "berry" -and $j.Palette -eq "blossom") "$($j.DockLook) $($j.TopStyle) $($j.Palette)"; Shot "merkez-takim" }
    Kapat }
}
Get-ChildItem "$dir\*.log" -ErrorAction SilentlyContinue | Get-Content | Select-Object -Last 60 | Set-Content "$o\gunluk.txt"
Get-Content $t
