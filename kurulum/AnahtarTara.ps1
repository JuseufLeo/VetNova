# Bir klasördeki TÜM dosyalarda (exe ve dll dahil) gizli anahtar arar. Değerleri ekrana yazmaz.
#  - Geliştiricinin gerçek Gemini anahtarı (varsa appsettings.Local.json'dan okunur)
#  - Geliştiricinin DevExpress lisans anahtarı (varsa)
#  - Google anahtarına benzeyen her metin
#  - Ayar dosyasındaki GeminiAnahtari alanı boş mu
# Çıkış kodu: 0 temiz, 1 sorun var.
param([Parameter(Mandatory)][string]$Klasor)
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot -Parent
$latin = [Text.Encoding]::GetEncoding(28591) # Her baytı bir karaktere çevirir; ikili dosyada da metin aranabilir
$aranan = @{}

$yerel = Join-Path $kok 'VetNova.UI\appsettings.Local.json'
if (Test-Path $yerel) {
    $anahtar = [string]([IO.File]::ReadAllText($yerel) | ConvertFrom-Json).YapayZeka.GeminiAnahtari
    if ($anahtar.Length -ge 16) { $aranan['Gemini anahtarı'] = @($anahtar) }
}
$lisans = Join-Path $env:APPDATA 'DevExpress\DevExpress_License.txt'
if (Test-Path $lisans) {
    $parcalar = [regex]::Matches([IO.File]::ReadAllText($lisans), '\S{24}') | ForEach-Object Value
    if ($parcalar) { $aranan['DevExpress lisansı'] = @($parcalar) }
}

$sorun = 0
$dosyalar = @(Get-ChildItem $Klasor -Recurse -File -Force)
foreach ($dosya in $dosyalar) {
    $metin = $latin.GetString([IO.File]::ReadAllBytes($dosya.FullName))
    foreach ($ad in $aranan.Keys) {
        foreach ($deger in $aranan[$ad]) {
            $utf16 = $latin.GetString([Text.Encoding]::Unicode.GetBytes($deger))
            if ($metin.IndexOf($deger, [StringComparison]::Ordinal) -ge 0 -or $metin.IndexOf($utf16, [StringComparison]::Ordinal) -ge 0) {
                Write-Host "BULUNDU: $ad -> $($dosya.FullName)"; $sorun++; break
            }
        }
    }
    if ($metin -cmatch 'AIza[0-9A-Za-z_\-]{35}|AQ\.[0-9A-Za-z_\-]{40,}') {
        Write-Host "BULUNDU: Google anahtarına benzeyen metin -> $($dosya.FullName)"; $sorun++
    }
}

$ayar = Join-Path $Klasor 'appsettings.Local.json'
if (-not (Test-Path $ayar)) { Write-Host 'SORUN: appsettings.Local.json yok.'; $sorun++ }
elseif (([IO.File]::ReadAllText($ayar) | ConvertFrom-Json).YapayZeka.GeminiAnahtari -ne '') { Write-Host 'SORUN: GeminiAnahtari boş değil.'; $sorun++ }

Write-Host "Anahtar taraması: $($dosyalar.Count) dosya, aranan: $(@($aranan.Keys | Sort-Object) -join ', '), sorun: $sorun"
if ($sorun) { exit 1 } else { exit 0 }
