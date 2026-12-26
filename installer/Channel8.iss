; Installer für Channel 8 (Inno Setup 7.1.1, gebaut in .github/workflows/build.yml).
; Aufruf: ISCC.exe /DAppVersion=0.7.0 /DSourceDir=<Ordner mit Channel8.exe> installer\Channel8.iss
;
; Der Update-Knopf (Updater.cs) startet diesen Installer mit /SILENT /UPDATE: gleicher Ordner, gleiche Rechte,
; Verknüpfungen bleiben, wie sie sind, danach startet Channel 8 neu.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

#define AppName "Channel 8"
#define AppExe "Channel8.exe"
#define RepoUrl "https://github.com/BobKabo/channel-8"
; InstanceName aus App.xaml.cs
#define RunningMutex "Local\Channel8Eyt"

[Setup]
; Nie ändern: Daran erkennt Windows die bestehende Installation
AppId={{B5A3C0E2-6D3F-4E0C-9C58-8A1D27F4E608}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=eyt
AppPublisherURL={#RepoUrl}
AppUpdatesURL={#RepoUrl}/releases
VersionInfoVersion={#AppVersion}

DefaultDirName={autopf}\{#AppName}
DisableDirPage=no
DisableWelcomePage=no
DisableProgramGroupPage=yes
ShowLanguageDialog=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

WizardStyle=modern dark
WizardImageFile=seite-100.png,seite-150.png,seite-200.png
WizardSmallImageFile=logo-100.png,logo-150.png,logo-200.png
SetupIconFile=..\src\Channel8.App\channel8.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}

OutputDir=..\setup-out
OutputBaseFilename=Channel8-Setup
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Messages]
; Das Programm duzt, also auch der Installer
PrivilegesRequiredOverrideInstruction=Für wen soll %1 installiert werden?
PrivilegesRequiredOverrideText2=%1 kann nur für dich oder für alle Benutzer dieses PCs (braucht Adminrechte) installiert werden.
PrivilegesRequiredOverrideCurrentUserRecommended=Nur für &mich (empfohlen)
WelcomeLabel1=Willkommen bei Channel 8
WelcomeLabel2=Der Assistent installiert [name/ver] auf deinem PC.%n%nChannel 8 zeigt Bild und Ton deiner Capture Card. Öffnen, fertig.
ClickNext=Klick auf "Weiter", um loszulegen.
SelectDirDesc=Wohin soll Channel 8 installiert werden?
SelectDirLabel3=Channel 8 wird in diesen Ordner installiert.
SelectDirBrowseLabel=Zum Ändern auf "Durchsuchen" klicken.
WizardSelectTasks=Symbole
SelectTasksDesc=Wo soll Channel 8 zu finden sein?
SelectTasksLabel2=Wähl aus, was der Assistent anlegen soll, und klick dann auf "Weiter".
ReadyLabel1=Channel 8 kann jetzt installiert werden.
ReadyLabel2a=Klick auf "Installieren". Mit "Zurück" kannst du noch etwas ändern.
ReadyLabel2b=Klick auf "Installieren", um loszulegen.
InstallingLabel=Einen Moment, Channel 8 wird installiert.
FinishedHeadingLabel=Channel 8 ist installiert
FinishedLabel=Neue Versionen meldet Channel 8 selbst, dann erscheint unten in der Leiste der Knopf "Update".
FinishedLabelNoIcons=Neue Versionen meldet Channel 8 selbst, dann erscheint unten in der Leiste der Knopf "Update".
ClickFinish=Klick auf "Fertigstellen", um das Setup zu schließen.
ExitSetupMessage=Channel 8 ist noch nicht fertig installiert.%n%nDu kannst das Setup später einfach nochmal starten.%n%nSetup jetzt beenden?
ConfirmUninstall=Willst du %1 wirklich entfernen?

[Tasks]
Name: "desktopicon"; Description: "Symbol auf dem &Desktop"
Name: "startmenuicon"; Description: "Eintrag im &Startmenü"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; Wer ein Symbol gelöscht hat, bekommt es beim Update nicht wieder
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: startmenuicon; Check: not IsUpdate
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon; Check: not IsUpdate

[Run]
Filename: "{app}\{#AppExe}"; Description: "Channel 8 jetzt starten"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: IsUpdate

[Code]
var
  DeleteSettings: Boolean;

function IsUpdate: Boolean;
begin
  Result := Pos('/UPDATE', UpperCase(GetCmdTail)) > 0;
end;

// Beim Update geht das Programm gerade erst zu. Nicht über AppMutex, denn das bricht ohne Fenster sofort ab, statt zu warten
function ProgramClosed(Silent: Boolean): Boolean;
var
  Tries: Integer;
begin
  Tries := 0;
  while CheckForMutexes('{#RunningMutex}') and (Tries < 60) do
  begin
    if not Silent then
      if MsgBox('Channel 8 läuft noch. Mach es bitte zu und klick dann auf "OK".', mbInformation, MB_OKCANCEL) <> IDOK then
        break;
    Sleep(500);
    Tries := Tries + 1;
  end;
  Result := not CheckForMutexes('{#RunningMutex}');
end;

function InitializeSetup: Boolean;
begin
  Result := ProgramClosed(WizardSilent);
end;

function InitializeUninstall: Boolean;
begin
  Result := ProgramClosed(UninstallSilent);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    DeleteSettings := (not UninstallSilent) and (MsgBox('Sollen auch deine Einstellungen gelöscht werden?',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES);
  if (CurUninstallStep = usPostUninstall) and DeleteSettings then
    DelTree(ExpandConstant('{localappdata}\Channel8'), True, True, True);
end;
