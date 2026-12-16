; Compilar com o Inno Setup 6 depois de correr compilar.ps1
#define Nome "Separador de Ícones"
#define Exe "SeparadorIcons.exe"

[Setup]
AppId={{6B0C1C5E-5B0B-4C0E-9C55-2E7D0B6A41F3}
AppName={#Nome}
AppVersion=1.2.0
AppPublisher=Afonso Ribeiro
DefaultDirName={localappdata}\Programs\Separador de Icones
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=icone.ico
UninstallDisplayIcon={app}\{#Exe}
OutputDir=instalador
OutputBaseFilename=Instalar Separador de Icones
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\Portuguese.isl"

[Files]
Source: "{#Exe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#Nome}"; Filename: "{app}\{#Exe}"

[Run]
Filename: "{app}\{#Exe}"; Description: "Abrir o {#Nome}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{userstartup}\Separador de Icones.lnk"
Type: files; Name: "{app}\caixas.json*"
Type: dirifempty; Name: "{app}"

[Code]
{ A app tem de fechar antes de o ficheiro ser trocado ou apagado; ao fechar, repõe os ícones do Windows. }
procedure FecharApp;
var
  R: Integer;
begin
  if FileExists(ExpandConstant('{app}\{#Exe}')) then
  begin
    Exec(ExpandConstant('{app}\{#Exe}'), '--sair', '', SW_HIDE, ewWaitUntilTerminated, R);
    Sleep(2000);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  FecharApp;
  Result := '';
end;

procedure CurUninstallStepChanged(Passo: TUninstallStep);
begin
  if Passo = usUninstall then FecharApp;
end;
