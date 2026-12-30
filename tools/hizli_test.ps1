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

# ilk acilis (Hos geldin penceresi), sonra ayar dosyasi olusur
$p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 12; Kapat
# takimlar: acik ve koyu
foreach ($tm in "light", "dark") {
  foreach ($x in @("sakura", "sakura", "blossom", "rose"), @("cloud", "cloud", "sky", "ice"), @("candy", "candy", "blossom", "violet"), @("berry", "berry", "blossom", "rose"), @("meadow", "meadow", "meadow", "green"), @("night", "night", "lavender", "violet"), @("ocean", "ocean", "sky", "teal"), @("autumn", "autumn", "sand", "coral"), @("plain", "classic", "graphite", "auto")) {
    Ayar @{ DesignVersion = 2030; Theme = $tm; DockLook = $x[0]; TopStyle = $x[1]; Palette = $x[2]; Accent = $x[3]; TopClock = $true; IslandX = 0.5 }
    Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11
    Shot "alt-$tm-$($x[0])" $alt; Shot "ust-$tm-$($x[0])" $ust
    if ($tm -eq "light") { foreach ($dx in 0, 4, 8) { Fare ($sc.Width / 2 + $dx) ($sc.Height - 45); Start-Sleep -Milliseconds 500 }; Shot "alt-hareket-$($x[0])" $alt }
    Sonuc "tema $tm $($x[0])" (!$p.HasExited); Kapat
  }
}
# ust kapsul: kucuk hali ve ustune gelince acilan serit
Ayar @{ DockLook = "plain"; Palette = "graphite"; Accent = "auto"; Theme = "dark" }
foreach ($st in "classic", "galaxy", "gold", "lava", "coffee", "rainbow", "pixel", "sakura", "clock", "snow", "terminal") {
  Ayar @{ TopStyle = $st }; Fare 20 400; $p = Start-Process $exe -ArgumentList "--demo" -PassThru; Start-Sleep -Seconds 11; Shot "kap-$st" $ust
  Fare ($sc.Width / 2 - 100) 24; Start-Sleep -Milliseconds 300; Fare ($sc.Width / 2 - 98) 25; Start-Sleep -Milliseconds 2200; Shot "kapx-$st" $ust
  if ($st -eq "classic") { Shot "kapx-tam" }
  Fare 20 400; Start-Sleep -Milliseconds 1500; Sonuc "kapsul $st" (!$p.HasExited)
  if ($st -in "galaxy", "gold", "lava", "coffee", "rainbow", "pixel") { $n = Start-Process notepad -WindowStyle Maximized -PassThru; Start-Sleep -Seconds 4; Shot "yuz-$st" (New-Object System.Drawing.Rectangle ([int]($sc.Width / 2) - 60), 0, 120, 36); Stop-Process -Id $n.Id -Force -ErrorAction SilentlyContinue; Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force }
  Kapat
}
# notlar
Remove-Item "$dir\notlar.json" -ErrorAction SilentlyContinue
Ayar @{ Theme = "light"; DockLook = "sakura"; TopStyle = "sakura"; Palette = "blossom"; Accent = "rose" }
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
