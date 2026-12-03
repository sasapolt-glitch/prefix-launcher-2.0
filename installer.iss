#ifndef AppVer
  #define AppVer "1.0.0"
#endif

[Setup]
AppName=Prefix Launcher
AppVersion={#AppVer}
SetupIconFile=Assets\PrefixIcon.ico
DefaultDirName={autopf}\Prefix Launcher
DefaultGroupName=Prefix Launcher
OutputDir=installer
OutputBaseFilename=PrefixLauncher-Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\PrefixLauncher.exe

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные значки:"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Prefix Launcher"; Filename: "{app}\PrefixLauncher.exe"
Name: "{autodesktop}\Prefix Launcher"; Filename: "{app}\PrefixLauncher.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PrefixLauncher.exe"; Description: "Запустить Prefix Launcher"; Flags: nowait postinstall
