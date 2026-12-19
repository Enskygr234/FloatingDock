# FloatingDock Android: kalici imza anahtarini SENIN bilgisayarinda olusturur (bir kez).
# Calistir: PowerShell'e   irm https://raw.githubusercontent.com/Enskygr234/FloatingDock/telefon-baglantisi/tools/imza-olustur.ps1 | iex
# Anahtar yalniz Belgeler\FloatingDock Imza klasorune yazilir. Betik onu hicbir yere gondermez; GitHub'a sen yapistirirsin.
$ErrorActionPreference = "Stop"
$test = $env:FD_IMZA_TEST
$dir = if ($test) { $test } else { Join-Path ([Environment]::GetFolderPath("MyDocuments")) "FloatingDock Imza" }
$pfx = Join-Path $dir "floatingdock.pfx"; $pwFile = Join-Path $dir "sifre.txt"
New-Item -ItemType Directory -Force $dir | Out-Null

if ((Test-Path $pfx) -and (Test-Path $pwFile)) {
    Write-Host "Anahtar zaten var, ayni anahtar kullaniliyor." -ForegroundColor Yellow
    $pw = (Get-Content $pwFile -Raw).Trim()
} else {
    if ((Test-Path $pfx) -or (Test-Path $pwFile)) { throw "Klasorde yarim bir anahtar var: $dir. Ustune yazmamak icin durdum." }
    $b = New-Object byte[] 24; $rng = [Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($b); $rng.Dispose()
    $pw = [Convert]::ToBase64String($b) -replace "[^A-Za-z0-9]", "x"
    $c = New-SelfSignedCertificate -Type Custom -Subject "CN=FloatingDock, O=Winterdeveloper" -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyUsage DigitalSignature -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(30) -CertStoreLocation "Cert:\CurrentUser\My"
    try { Export-PfxCertificate -Cert $c -FilePath $pfx -Password (ConvertTo-SecureString $pw -AsPlainText -Force) | Out-Null }
    finally { Remove-Item "Cert:\CurrentUser\My\$($c.Thumbprint)" -DeleteKey -ErrorAction SilentlyContinue }
    [IO.File]::WriteAllText($pwFile, $pw)
}
if ($test) { Write-Host "TEST imza hazir"; return }

# panoya "gizli" isaretiyle koy: pano gecmisine ve telefona gitmesin
Add-Type -AssemblyName System.Windows.Forms
function Kopyala([string]$t) {
    $d = New-Object Windows.Forms.DataObject
    $d.SetText($t)
    $d.SetData("ExcludeClipboardContentFromMonitorProcessing", $false, (New-Object IO.MemoryStream (, [byte[]](0, 0, 0, 0))))
    [Windows.Forms.Clipboard]::SetDataObject($d, $true)
}
$url = "https://github.com/Enskygr234/FloatingDock/settings/secrets/actions/new"
Kopyala ([Convert]::ToBase64String([IO.File]::ReadAllBytes($pfx)))
Start-Process $url
Write-Host ""
Write-Host "1) Acilan sayfada Name kutusuna:  FD_KEYSTORE_B64" -ForegroundColor Cyan
Write-Host "   Secret kutusuna Ctrl+V yap, Add secret'a bas."
Read-Host "   Bitince buraya donup Enter'a bas"
Kopyala $pw
Start-Process $url
Write-Host "2) Yeni sayfada Name kutusuna:  FD_KEYSTORE_PASSWORD" -ForegroundColor Cyan
Write-Host "   Secret kutusuna Ctrl+V yap, Add secret'a bas."
Read-Host "   Bitince buraya donup Enter'a bas"
[Windows.Forms.Clipboard]::Clear()
Write-Host ""
Write-Host "Tamam! '$dir' klasorunu USB'ye de yedekle, kimseyle paylasma." -ForegroundColor Green
Write-Host "Kaybolursa telefon uygulamasina guncelleme cikarilamaz."
