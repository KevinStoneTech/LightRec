; =====================================================================
; LightRec - Script de Instalador Windows (Inno Setup 6)
; =====================================================================

#ifndef MyAppVersion
  #define MyAppVersion "2.0.0"
#endif

#ifndef RequireNet48
  #define RequireNet48 "1"
#endif

#define MyAppName "LightRec"
#define MyAppPublisher "Ferramenta Interna de TI"
#define MyAppExeName "LightRec.exe"

[Setup]
; Identificador unico para permitir atualizacoes sem duplicar no Painel de Controle
AppId={{7B4E2A91-4F8C-4D3E-9A12-8C5F1E2B9D40}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
AllowNoIcons=yes

; Permite escolher entre instalar para todos os usuarios (Admin) ou apenas usuario atual
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog

; Compatibilidade Windows 10/11 64 bits
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

; Saida e compressao maxima (reduz drasticamente o tamanho do ffmpeg.exe)
OutputDir=setup_out
OutputBaseFilename=LightRec_Setup_v{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes

; Aparencia e comportamento padrao Windows
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no

; Descomente a linha abaixo quando adicionar um icone app.ico na raiz do projeto:
; SetupIconFile=app.ico

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Area de Trabalho"; GroupDescription: "Atalhos adicionais:"
Name: "autostart"; Description: "Iniciar o {#MyAppName} automaticamente com o Windows"; GroupDescription: "Inicializacao:"; Flags: unchecked

[Files]
Source: "dist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName} agora"; Flags: nowait postinstall skipifsilent

[Code]
#if RequireNet48 == "1"
function IsDotNet48Installed(): Boolean;
var
  ReleaseVersion: Cardinal;
begin
  Result := False;
  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseVersion) then
  begin
    { 528040 corresponde ao .NET Framework 4.8 no Windows 10/11 }
    Result := (ReleaseVersion >= 528040);
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if not IsDotNet48Installed() then
  begin
    MsgBox(
      'O Microsoft .NET Framework 4.8 e necessario para executar o {#MyAppName}.' + #13#10 +
      'Atualize o Windows ou instale o .NET Framework 4.8 Runtime antes de continuar.',
      mbCriticalError,
      MB_OK
    );
    Result := False;
  end;
end;
#endif