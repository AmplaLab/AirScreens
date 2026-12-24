; Instalador do AirScreens (telas virtuais em volta da cabeça no XREAL Air 2).
; Gerar: dotnet publish src\AirScreens.csproj -c Release -r win-x64 --self-contained true -o publish-instalador
;        ISCC.exe installer\AirScreens.iss

#define MyAppName "AirScreens"
; a versão é a do programa publicado (Version no AirScreens.csproj)
#define MyAppVersion GetStringFileInfo("..\publish-instalador\AirScreens.exe", "ProductVersion")
#define ParsecUrl "https://builds.parsec.app/vdd/parsec-vdd-0.45.0.0.exe"
#define ParsecSha256 "e23332448fdaf5aa017cb308db5ef6855fac526a7ded05d80c039404126d5362"

[Setup]
AppId={{8BCA5051-E4EA-4073-8966-EE2A69F85DA2}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=AirScreens
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=Output
OutputBaseFilename=AirScreens_Setup_{#MyAppVersion}
SetupIconFile=..\src\Assets\airscreens.ico
UninstallDisplayIcon={app}\AirScreens.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
en.Atalho=Create a desktop shortcut
pt.Atalho=Criar atalho na área de trabalho
en.Config=AirScreens settings
pt.Config=Configurações do AirScreens
en.Abrir=Open AirScreens now
pt.Abrir=Abrir o AirScreens agora
en.Pergunta=AirScreens needs the Parsec Virtual Display Driver (free, signed by Parsec, 0.5 MB).%n%nDownload it from the Parsec website and install it now?
pt.Pergunta=O AirScreens precisa do driver de telas virtuais da Parsec (gratuito, assinado pela Parsec, 0,5 MB).%n%nBaixar do site da Parsec e instalar agora?
en.Falhou=The Parsec driver did not install (code %1). Install it later from the Parsec website: %2
pt.Falhou=O driver da Parsec não instalou (código %1). Instale depois pelo site da Parsec: %2
en.NaoBaixou=Could not download the Parsec driver: %1%nInstall it later from the Parsec website: %2
pt.NaoBaixou=Não consegui baixar o driver da Parsec: %1%nInstale depois pelo site da Parsec: %2

[Tasks]
Name: "atalho"; Description: "{cm:Atalho}"; Flags: unchecked

[Files]
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish-instalador\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\AirScreens.exe"
Name: "{group}\{cm:Config}"; Filename: "{app}\AirScreens.exe"; Parameters: "--configuracoes"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\AirScreens.exe"; Tasks: atalho

[Run]
Filename: "{app}\AirScreens.exe"; Parameters: "--configuracoes"; Description: "{cm:Abrir}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM AirScreens.exe"; Flags: runhidden; RunOnceId: "FecharAirScreens"

[UninstallDelete]
Type: dirifempty; Name: "{app}"

[Code]
function DriverParsecInstalado(): Boolean;
var Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -Command "if (Get-PnpDevice -PresentOnly -FriendlyName ''Parsec Virtual Display Adapter'' -ErrorAction SilentlyContinue) { exit 0 } else { exit 1 }"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Code: Integer; Arq: String;
begin
  if CurStep <> ssPostInstall then Exit;
  if DriverParsecInstalado() then Exit;
  if WizardSilent() or (MsgBox(CustomMessage('Pergunta'), mbConfirmation, MB_YESNO) = IDYES) then
  begin
    try
      DownloadTemporaryFile('{#ParsecUrl}', 'parsec-vdd-0.45.0.0.exe', '{#ParsecSha256}', nil);
      Arq := ExpandConstant('{tmp}\parsec-vdd-0.45.0.0.exe');
      if not Exec(Arq, '/S', '', SW_SHOW, ewWaitUntilTerminated, Code) or (Code <> 0) then
        MsgBox(FmtMessage(CustomMessage('Falhou'), [IntToStr(Code), '{#ParsecUrl}']), mbError, MB_OK);
    except
      MsgBox(FmtMessage(CustomMessage('NaoBaixou'), [GetExceptionMessage, '{#ParsecUrl}']), mbError, MB_OK);
    end;
  end;
end;
