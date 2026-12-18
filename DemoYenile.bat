@echo off
rem ============================================================
rem  VetNova - Demo verisini bugunun tarihine gore yeniden olusturur.
rem  Cift tiklayin. Acilan pencerede "Evet" derseniz veritabanindaki
rem  TUM kayitlar silinir ve demo verisi bugune gore yeniden yuklenir.
rem  "Hayir" derseniz hicbir sey degismez, uygulama normal acilir.
rem ============================================================
cd /d "%~dp0"
echo VetNova derleniyor, lutfen bekleyin...
dotnet build VetNova.sln -c Release -nologo -v q
if errorlevel 1 (
  echo.
  echo Derleme basarisiz oldu. VetNova acik ise kapatip tekrar deneyin.
  pause
  exit /b 1
)
start "" "VetNova.UI\bin\Release\net10.0-windows\VetNova.UI.exe" --demo-yenile