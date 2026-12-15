#ifndef AppVersion
  #define AppVersion "2.1.1"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\pc"
#endif

#define AppName "Vision CAM"
#define AppPublisher "MITHUN6438"
#define AppUrl "https://github.com/mithunt6438/Vision-CAM"
#define AppExe "Vision.exe"
#define FramesPort "5000"
#define DiscoveryPort "5001"

[Setup]
AppId={{1558DABA-E54F-4EA2-8396-BDFACDA4CD25}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\Vision.Desktop\Assets\appicon.ico
LicenseFile=..\LICENSE
OutputDir=..\artifacts
OutputBaseFilename=Vision-CAM-Setup-{#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
CloseApplications=yes
CloseApplicationsFilter=*.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
RegisterCamera=Registering the virtual camera...
ConfigureFirewall=Configuring the firewall...
polish.RegisterCamera=Rejestruję kamerę wirtualną...
polish.ConfigureFirewall=Konfiguruję zaporę...
french.RegisterCamera=Enregistrement de la caméra virtuelle...
french.ConfigureFirewall=Configuration du pare-feu...
german.RegisterCamera=Virtuelle Kamera wird registriert...
german.ConfigureFirewall=Firewall wird konfiguriert...
spanish.RegisterCamera=Registrando la cámara virtual...
spanish.ConfigureFirewall=Configurando el firewall...
brazilianportuguese.RegisterCamera=Registrando a câmera virtual...
brazilianportuguese.ConfigureFirewall=Configurando o firewall...
italian.RegisterCamera=Registrazione della fotocamera virtuale...
italian.ConfigureFirewall=Configurazione del firewall...
czech.RegisterCamera=Registrace virtuální kamery...
czech.ConfigureFirewall=Nastavování brány firewall...
turkish.RegisterCamera=Sanal kamera kaydediliyor...
turkish.ConfigureFirewall=Güvenlik duvarı yapılandırılıyor...
japanese.RegisterCamera=仮想カメラを登録しています...
japanese.ConfigureFirewall=ファイアウォールを構成しています...

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "softcam.dll,*.pdb,*.lib,DirectML.Debug.dll,Microsoft.DiaSymReader.Native.amd64.dll,createdump.exe,mscordaccore*.dll,mscordbi.dll"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "{#PublishDir}\softcam.dll"; DestDir: "{app}"; Flags: ignoreversion restartreplace uninsrestartdelete
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\third_party\softcam\LICENSE"; DestDir: "{app}\licenses"; DestName: "softcam-LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{sys}\regsvr32.exe"; Parameters: "/s ""{app}\softcam.dll"""; \
  StatusMsg: "{cm:RegisterCamera}"; Flags: runhidden waituntilterminated

Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision CAM (Video)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision CAM (Discovery)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision CAM (Video)"" dir=in action=allow protocol=TCP localport={#FramesPort} profile=private program=""{app}\{#AppExe}"""; \
  StatusMsg: "{cm:ConfigureFirewall}"; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision CAM (Discovery)"" dir=in action=allow protocol=UDP localport={#DiscoveryPort} profile=private program=""{app}\{#AppExe}"""; \
  Flags: runhidden waituntilterminated

Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: ShouldRelaunch

[UninstallRun]
Filename: "{sys}\regsvr32.exe"; Parameters: "/u /s ""{app}\softcam.dll"""; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterSoftcam"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision CAM (Video)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallFrames"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision CAM (Discovery)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallDiscovery"

[Code]
function ShouldRelaunch: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;
