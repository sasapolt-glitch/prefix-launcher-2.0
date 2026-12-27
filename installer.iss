#ifndef AppVer
  #define AppVer "1.0.0"
#endif

[Setup]
AppName=Prefix Launcher
AppVersion={#AppVer}
AppPublisher=Prefix
AppPublisherURL=https://github.com/sasapolt-glitch/prefix-launcher-2.0
AppSupportURL=https://github.com/sasapolt-glitch/prefix-launcher-2.0/issues
AppUpdatesURL=https://github.com/sasapolt-glitch/prefix-launcher-2.0/releases
SetupIconFile=Assets\PrefixIcon.ico
DefaultDirName={autopf}\Prefix Launcher
DefaultGroupName=Prefix Launcher
DisableProgramGroupPage=yes
OutputDir=installer
OutputBaseFilename=PrefixLauncher-Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\PrefixLauncher.exe

; Внешний вид установщика
DisableWelcomePage=no
WizardImageFile=wizard-202.bmp,wizard-336.bmp,wizard-430.bmp
WizardSmallImageFile=wizard-small-55.bmp,wizard-small-83.bmp,wizard-small-110.bmp
#if Ver >= EncodeVer(6,6,0)
; Тёмное оформление есть в Inno Setup 6.6 и новее. В старых версиях будет обычный светлый modern
WizardStyle=modern dark
#else
WizardStyle=modern
#endif

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
WelcomeLabel1=Добро пожаловать в Prefix Launcher
WelcomeLabel2=Мастер установит [name/ver] на твой компьютер.%n%nМоды, скины и красивый интерфейс для Minecraft в одном лаунчере.%n%nНажми «Далее», чтобы продолжить.
FinishedHeadingLabel=Prefix Launcher установлен
FinishedLabel=Всё готово. Нажми «Завершить» и запускай игру.
FinishedLabelNoIcons=Всё готово. Нажми «Завершить» и запускай игру.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные значки:"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Prefix Launcher"; Filename: "{app}\PrefixLauncher.exe"
Name: "{autodesktop}\Prefix Launcher"; Filename: "{app}\PrefixLauncher.exe"; Tasks: desktopicon

[Run]
; При обычной установке показывается галочка «Запустить», при обновлении из лаунчера (тихая установка) лаунчер запускается сам
Filename: "{app}\PrefixLauncher.exe"; Description: "Запустить Prefix Launcher"; Flags: nowait postinstall
