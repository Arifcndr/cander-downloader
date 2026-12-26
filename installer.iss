#define MyAppName "Cander Downloader"
#define MyAppVersion "2.0.0"
#define MyAppExeName "CanderDownloader.exe"
#define PublishDir "publish\share\"

[Setup]
AppId={{5D0CE998-38FA-46D1-9878-E16244C3F08B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Cander Labs
PrivilegesRequired=lowest
DefaultDirName={autopf}\CanderDownloader
DefaultGroupName={#MyAppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableWelcomePage=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
DisableFinishedPage=no
ShowLanguageDialog=no
UsePreviousTasks=no
OutputDir=Installer
OutputBaseFilename=setup
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductName={#MyAppName}
VersionInfoDescription=Cander Downloader Kurulumu
SetupIconFile=app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
WizardImageFile=branding\Wizard.bmp
WizardSmallImageFile=branding\Small.bmp
WizardImageStretch=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Messages]
ButtonNext=İ&leri >
ButtonBack=< &Geri
ButtonInstall=&Kur
ButtonFinish=&Bitir
WelcomeLabel1=Cander Downloader%nKurulum Sihirbazı
WelcomeLabel2=Cander Downloader {#MyAppVersion} bu bilgisayardaki kullanıcı hesabına kurulacak.%n%nMedya bağlantılarını yapıştırarak video ve ses dosyalarını indirebilir, işlemlerini kuyruktan takip edebilirsin.
ClickNext=Başlamak için İleri’ye tıkla.
WizardSelectTasks=Kısayol seçimi
SelectTasksDesc=Uygulamayı nereden açmak istersin?
SelectTasksLabel2=Cander Downloader’ı Başlat menüsünden açabilirsin. Masaüstünde de bir kısayol istiyorsan aşağıdaki seçeneği işaretli bırak.
ReadyLabel1=Cander Downloader kurulmaya hazır.
ReadyLabel2a=Başlamak için Kur’a tıkla. Tercihini değiştirmek için Geri’ye tıklayabilirsin.
ReadyLabel2b=Başlamak için Kur’a tıkla.
FinishedHeadingLabel=Kurulum tamamlandı
FinishedLabel=Cander Downloader artık kullanıma hazır.%n%nUygulamayı şimdi başlatmak için aşağıdaki seçeneği işaretli bırak ve Bitir’e tıkla.
ClickFinish=Kurulum penceresini kapatmak için Bitir’e tıkla.

[Tasks]
Name: "desktopicon"; Description: "Masaüstünde kısayol oluştur"

[Files]
; Keep this explicit. Never package a project or publish directory recursively.
Source: "{#PublishDir}{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}yt-dlp.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Cander Downloader’ı başlat"; Flags: nowait postinstall skipifsilent

