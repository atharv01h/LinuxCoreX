[Setup]
AppId={{F0425C39-7A81-4B82-A846-A8DF6B019290}
AppName=LinuxCore X
AppVersion=0.1.1
AppPublisher=Atharv Hatwar
DefaultDirName={localappdata}\Programs\LinuxCore X
DefaultGroupName=LinuxCore X
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
DisableProgramGroupPage=yes
WizardStyle=modern
OutputDir=..\dist
OutputBaseFilename=LinuxCoreX-Setup-x64
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\LinuxCoreX.exe
LicenseFile=..\LICENSE
CloseApplications=no

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\LinuxCore X"; Filename: "{app}\LinuxCoreX.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\LinuxCoreX.exe"; Description: "Open LinuxCore X"; Flags: nowait postinstall skipifsilent
#include "setup-wizard.iss"
