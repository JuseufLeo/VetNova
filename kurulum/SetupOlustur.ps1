# ============================================================
#  VetNova setup.exe üretir.  Kullanım (depo kökünden):
#    powershell -ExecutionPolicy Bypass -File kurulum\SetupOlustur.ps1
#  Gerekenler: .NET 10+ SDK ve Inno Setup 6.7+ (winget install --id JRSoftware.InnoSetup -e)
#  Çıktı: kurulum\cikti\VetNova-Setup-1.0.0.exe (GitHub'a yüklenmez)
# ============================================================
$ErrorActionPreference = 'Stop'
$surum = '1.0.0'
$kok = Split-Path $PSScriptRoot -Parent
$cikti = Join-Path $PSScriptRoot 'cikti'
$yayin = Join-Path $cikti 'yayin'
$setup = Join-Path $cikti "VetNova-Setup-$surum.exe"

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup bulunamadı: winget install --id JRSoftware.InnoSetup -e' }

if (Test-Path $yayin) { Remove-Item $yayin -Recurse -Force }
if (Test-Path $setup) { Remove-Item $setup -Force }

# 1) Yayın: .NET'i içinde taşıyan 64 bit Release. --artifacts-path, derlemeyi ayrı klasörde tutar;
#    böylece geliştirme kısayollarının kullandığı bin klasörlerine dokunulmaz.
#    KurulumYayini=true, geliştiricinin appsettings.Local.json dosyasını (gerçek anahtar) yayının dışında bırakır.
dotnet publish "$kok\VetNova.UI\VetNova.UI.csproj" -c Release -r win-x64 --self-contained true `
    --artifacts-path "$cikti\derleme" -o $yayin -nologo -v q `
    -p:KurulumYayini=true -p:Version=$surum -p:DebugType=none -p:SatelliteResourceLanguages=tr
if ($LASTEXITCODE -ne 0) { throw 'Yayın başarısız.' }
if (Test-Path "$yayin\appsettings.Local.json") { throw 'DUR: Geliştirici ayar dosyası yayına girdi.' }

# 2) Anahtarsız ayar dosyası, uygulamanın aradığı adla
Copy-Item "$PSScriptRoot\appsettings.Kurulum.json" "$yayin\appsettings.Local.json"

# 3) Anahtar taraması: sorun varsa setup üretilmez
& "$PSScriptRoot\AnahtarTara.ps1" -Klasor $yayin
if ($LASTEXITCODE -ne 0) { throw 'DUR: Anahtar taraması başarısız, setup üretilmedi.' }

# 4) Setup
& $iscc /Qp "$PSScriptRoot\VetNova.iss"
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup derlemesi başarısız.' }
'{0}  ({1:N1} MB)' -f $setup, ((Get-Item $setup).Length / 1MB)
