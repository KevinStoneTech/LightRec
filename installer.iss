[Setup]
AppName=LightRec
AppVersion=2.0.0
AppPublisher=Ferramenta Interna de TI
DefaultDirName={autopf}\LightRec
DefaultGroupName=LightRec
OutputDir=setup_out
OutputBaseFilename=LightRec_Setup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "dist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\LightRec"; Filename: "{app}\LightRec.exe"
Name: "{autodesktop}\LightRec"; Filename: "{app}\LightRec.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LightRec.exe"; Description: "Iniciar LightRec agora"; Flags: nowait postinstall skipifsilent