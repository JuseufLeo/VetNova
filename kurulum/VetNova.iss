; ============================================================
;  VetNova kurulum betiği (Inno Setup 6.7+)
;  Doğrudan derlemeyin: SetupOlustur.ps1 önce uygulamayı yayınlar,
;  anahtar taraması yapar ve sonra bu betiği derler.
; ============================================================

#define UygulamaAdi "VetNova"
#define Surum "1.0.0"
#define ExeAdi "VetNova.UI.exe"
#define YayinKlasoru "cikti\yayin"
#define LocalDbSayfasi "https://www.microsoft.com/download/details.aspx?id=108836"

[Setup]
AppId={{6E1B7C52-3D0F-4B8E-9A57-2C4F8D1A6B90}
AppName={#UygulamaAdi}
AppVersion={#Surum}
AppVerName={#UygulamaAdi} {#Surum}
AppPublisher=Yusuf Aslan
AppPublisherURL=https://github.com/JuseufLeo/VetNova
VersionInfoVersion={#Surum}
VersionInfoDescription={#UygulamaAdi} Kurulumu
DefaultDirName={autopf}\{#UygulamaAdi}
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=admin
MinVersion=10.0
; Uygulama 64 bit yayınlanır; Program Files (x86) yerine Program Files kullanılır.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile=..\VetNova.UI\vetnova.ico
WizardImageFile=sihirbaz-buyuk.png
WizardSmallImageFile=sihirbaz-kucuk.png
UninstallDisplayIcon={app}\{#ExeAdi}
UninstallDisplayName={#UygulamaAdi} {#Surum}
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=4
OutputDir=cikti
OutputBaseFilename=VetNova-Setup-{#Surum}
ShowLanguageDialog=no

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol koy"; GroupDescription: "Kısayollar:"

[Files]
; appsettings.Local.json burada geliştiricinin dosyası DEĞİL, kurulum\appsettings.Kurulum.json'un kopyasıdır.
Source: "{#YayinKlasoru}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#UygulamaAdi}"; Filename: "{app}\{#ExeAdi}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#UygulamaAdi}"; Filename: "{app}\{#ExeAdi}"; WorkingDir: "{app}"; Tasks: masaustu

[Run]
; LocalDB yoksa uygulama açılamaz; o durumda "şimdi başlat" seçeneği gösterilmez.
Filename: "{app}\{#ExeAdi}"; Description: "{cm:LaunchProgram,{#UygulamaAdi}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent; Check: LocalDbVar

; Veritabanı %LOCALAPPDATA%\VetNova\Veritabani klasöründedir. Kaldırma ona bilerek dokunmaz:
; kullanıcının kayıtları silinmez, uygulama yeniden kurulursa kaldığı yerden devam eder.

[Code]
const
  LocalDbAnahtari = 'SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions';
  EnAzLocalDbSurumu = 15; // SQL Server 2019. Daha eskisi EF Core 10 sorgularının bir kısmını çalıştıramaz.

{ Kayıt defterinin bir görünümünde (64 ya da 32 bit) uygun LocalDB izi var mı?
  Sürümler "15.0" (2019), "16.0" (2022), "17.0" (2025) gibi alt anahtarlardır.
  Okunamayan ya da anlaşılmayan bir kayıt da "var" sayılır: emin değilsek kullanıcı boşuna uyarılmaz. }
function KayittaLocalDbVar(Kok: Integer): Boolean;
var
  Surumler: TArrayOfString;
  Ana: String;
  I: Integer;
begin
  Result := False;
  if not RegKeyExists(Kok, LocalDbAnahtari) then
    Exit;
  if not RegGetSubkeyNames(Kok, LocalDbAnahtari, Surumler) then
  begin
    Result := True;
    Exit;
  end;
  for I := 0 to GetArrayLength(Surumler) - 1 do
  begin
    Ana := Surumler[I];
    if Pos('.', Ana) > 0 then
      Ana := Copy(Ana, 1, Pos('.', Ana) - 1);
    { Sayıya çevrilemeyen ad: sürüm bilinmiyor, uyarma. Üst sınır yok: 2025'ten sonraki sürümler de tanınır. }
    if StrToIntDef(Ana, EnAzLocalDbSurumu) >= EnAzLocalDbSurumu then
      Result := True;
  end;
end;

{ Kayıt defterinden bağımsız ikinci iz: SqlLocalDB.exe aracı (150 = 2019, 160 = 2022, 170 = 2025...). }
function AracVar: Boolean;
var
  Surum: Integer;
begin
  Result := False;
  for Surum := EnAzLocalDbSurumu to 30 do
    if FileExists(ExpandConstant('{commonpf64}\Microsoft SQL Server\') + IntToStr(Surum * 10) + '\Tools\Binn\SqlLocalDB.exe') then
      Result := True;
end;

{ Uyarı ancak üç yerin hiçbirinde iz yoksa çıkar. }
function LocalDbVar: Boolean;
begin
  Result := KayittaLocalDbVar(HKLM64) or KayittaLocalDbVar(HKLM32) or AracVar;
  Log('LocalDB 64 bit kayit: ' + IntToStr(Ord(KayittaLocalDbVar(HKLM64))) +
    ', 32 bit kayit: ' + IntToStr(Ord(KayittaLocalDbVar(HKLM32))) + ', arac: ' + IntToStr(Ord(AracVar)));
end;
function InitializeSetup: Boolean;
var
  Hata: Integer;
begin
  Result := True;
  if LocalDbVar then
    Exit;

  case SuppressibleTaskDialogMsgBox(
    'SQL Server LocalDB bulunamadı',
    'VetNova, kayıtlarını Microsoft''un ücretsiz veritabanı SQL Server Express LocalDB''de (2019 veya üstü) saklar. ' +
    'Bu bilgisayarda kurulu değil. LocalDB kurulmadan VetNova açılmaz.' + #13#10#13#10 +
    'İndirme sayfası:' + #13#10 + '{#LocalDbSayfasi}' + #13#10#13#10 +
    'İndirilen dosyayı açın, "Download Media" (Medyayı İndir) seçeneğinden "LocalDB"yi seçip kurun. ' +
    'LocalDB''yi VetNova''dan önce ya da sonra kurabilirsiniz.',
    mbError, MB_YESNOCANCEL, ['İndirme sayfasını aç ve kuruluma devam et', 'Sayfayı açmadan kuruluma devam et', 'Kurulumdan çık'],
    0, IDNO) of
    IDYES: ShellExecAsOriginalUser('open', '{#LocalDbSayfasi}', '', '', SW_SHOWNORMAL, ewNoWait, Hata);
    IDCANCEL: Result := False;
  end;
end;

{ Çalışan bir programın dosyası yazmaya açılamaz. Uygulama açıkken kaldırma yarım kalmasın diye önce bu denenir. }
function UygulamaAcik: Boolean;
var
  Dosya: TFileStream;
  Yol: String;
begin
  Result := False;
  Yol := ExpandConstant('{app}\{#ExeAdi}');
  if not FileExists(Yol) then
    Exit;
  try
    Dosya := TFileStream.Create(Yol, fmOpenReadWrite or fmShareDenyNone);
    Dosya.Free;
  except
    Result := True;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and UygulamaAcik do
    Result := SuppressibleMsgBox('VetNova şu anda açık. Kapatıp "Yeniden Dene"ye basın.',
      mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;

procedure CurUninstallStepChanged(Adim: TUninstallStep);
begin
  if (Adim = usPostUninstall) and not UninstallSilent then
    MsgBox('VetNova kaldırıldı. Hasta kayıtlarınız silinmedi; veritabanı şu klasörde duruyor:' + #13#10#13#10 +
      '%LOCALAPPDATA%\VetNova\Veritabani', mbInformation, MB_OK);
end;
