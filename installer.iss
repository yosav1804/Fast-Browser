[Setup]
AppName=FastBrowser
AppVersion=1.2.0
AppPublisher=Yosav
DefaultDirName={autopf}\FastBrowser
DefaultGroupName=FastBrowser
OutputDir=installer_out
OutputBaseFilename=FastBrowserSetup
Compression=lzma2
SolidCompression=yes
SetupIconFile=icon.ico
PrivilegesRequired=lowest

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные значки:"

[Files]
Source: "publish\FastBrowser.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\FastBrowser"; Filename: "{app}\FastBrowser.exe"
Name: "{autodesktop}\FastBrowser"; Filename: "{app}\FastBrowser.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FastBrowser.exe"; Description: "Запустить FastBrowser"; Flags: nowait postinstall skipifsilent
