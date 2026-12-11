; PeekFPS installer (Inno Setup 6). Build with build.ps1, which publishes the app first
; and passes the version from FPSMonitor.csproj:  ISCC /DAppVer=1.0.0 installer\FPSMonitor.iss

#ifndef AppVer
  #define AppVer "0.0.0"
#endif

[Setup]
; Never change AppId: it is how Windows recognises upgrades and uninstalls of this app. It is the one of the
; versions named FPSMonitor, so this setup installs over them (into their folder) and keeps one uninstall entry.
AppId={{A6B019A4-7301-4BBF-B033-7373274DB7B2}
AppName=PeekFPS
AppVersion={#AppVer}
AppVerName=PeekFPS {#AppVer}
AppPublisher=PeekFPS
DefaultDirName={autopf}\PeekFPS
DefaultGroupName=PeekFPS
DisableProgramGroupPage=yes
; The app needs admin anyway (PresentMon/ETW and the PawnIO sensor driver).
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\dist
OutputBaseFilename=PeekFPS-Setup-{#AppVer}
SetupIconFile=..\src\FPSMonitor\Assets\icon.ico
UninstallDisplayIcon={app}\PeekFPS.exe
UninstallDisplayName=PeekFPS
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Pick the Windows display language automatically; ask only when it is not one of ours.
ShowLanguageDialog=auto
; No "close the app" question: setup and uninstaller close a running PeekFPS themselves (CloseApp in [Code]).
CloseApplications=no

[Languages]
; English first: it is the fallback for Windows languages not listed here (e.g. Chinese).
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "portuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
english.PawnIoStatus=Installing the PawnIO driver...
turkish.PawnIoStatus=PawnIO sürücüsü kuruluyor...
german.PawnIoStatus=PawnIO-Treiber wird installiert...
spanish.PawnIoStatus=Instalando el controlador PawnIO...
french.PawnIoStatus=Installation du pilote PawnIO...
italian.PawnIoStatus=Installazione del driver PawnIO...
portuguese.PawnIoStatus=Instalando o driver PawnIO...
russian.PawnIoStatus=Установка драйвера PawnIO...
japanese.PawnIoStatus=PawnIO ドライバーをインストールしています...
english.PawnIoTask=Install PawnIO driver (for CPU temperature; requires internet)
turkish.PawnIoTask=PawnIO sürücüsünü kur (CPU sıcaklığı için; internet gerekir)
german.PawnIoTask=PawnIO-Treiber installieren (für CPU-Temperatur; Internet nötig)
spanish.PawnIoTask=Instalar controlador PawnIO (temperatura de CPU; requiere internet)
french.PawnIoTask=Installer le pilote PawnIO (température CPU ; Internet requis)
italian.PawnIoTask=Installa il driver PawnIO (temperatura CPU; richiede Internet)
portuguese.PawnIoTask=Instalar driver PawnIO (temperatura da CPU; requer internet)
russian.PawnIoTask=Установить драйвер PawnIO (температура CPU; нужен интернет)
japanese.PawnIoTask=PawnIO ドライバーをインストール（CPU 温度用・要ネット接続）
english.AutostartTask=Start in the background with Windows
turkish.AutostartTask=Windows açılınca arka planda başlat
german.AutostartTask=Mit Windows im Hintergrund starten
spanish.AutostartTask=Iniciar en segundo plano con Windows
french.AutostartTask=Démarrer en arrière-plan avec Windows
italian.AutostartTask=Avvia in background con Windows
portuguese.AutostartTask=Iniciar em segundo plano com o Windows
russian.AutostartTask=Запускать в фоне вместе с Windows
japanese.AutostartTask=Windows 起動時にバックグラウンドで開始
english.ActionCaption=PeekFPS is already installed
turkish.ActionCaption=PeekFPS zaten kurulu
german.ActionCaption=PeekFPS ist bereits installiert
spanish.ActionCaption=PeekFPS ya está instalado
french.ActionCaption=PeekFPS est déjà installé
italian.ActionCaption=PeekFPS è già installato
portuguese.ActionCaption=O PeekFPS já está instalado
russian.ActionCaption=PeekFPS уже установлен
japanese.ActionCaption=PeekFPS は既にインストールされています
english.ActionDesc=Installed: %1. This setup: %2. What do you want to do?
turkish.ActionDesc=Kurulu sürüm: %1. Bu kurulum: %2. Ne yapmak istiyorsunuz?
german.ActionDesc=Installiert: %1. Dieses Setup: %2. Was möchten Sie tun?
spanish.ActionDesc=Instalado: %1. Este instalador: %2. ¿Qué desea hacer?
french.ActionDesc=Installé : %1. Ce programme d'installation : %2. Que voulez-vous faire ?
italian.ActionDesc=Installato: %1. Questa installazione: %2. Cosa vuoi fare?
portuguese.ActionDesc=Instalado: %1. Este instalador: %2. O que deseja fazer?
russian.ActionDesc=Установлено: %1. Этот установщик: %2. Что вы хотите сделать?
japanese.ActionDesc=インストール済み: %1。このセットアップ: %2。どうしますか？
english.ActionRepair=Repair: install %1 again (settings are kept)
turkish.ActionRepair=Onar: %1 sürümünü yeniden kur (ayarlar korunur)
german.ActionRepair=Reparieren: %1 erneut installieren (Einstellungen bleiben erhalten)
spanish.ActionRepair=Reparar: volver a instalar %1 (se conserva la configuración)
french.ActionRepair=Réparer : réinstaller %1 (les paramètres sont conservés)
italian.ActionRepair=Ripara: reinstalla %1 (le impostazioni vengono mantenute)
portuguese.ActionRepair=Reparar: reinstalar %1 (as configurações são mantidas)
russian.ActionRepair=Восстановить: заново установить %1 (настройки сохранятся)
japanese.ActionRepair=修復: %1 を再インストール（設定は保持されます）
english.ActionRemove=Uninstall
turkish.ActionRemove=Kaldır
german.ActionRemove=Deinstallieren
spanish.ActionRemove=Desinstalar
french.ActionRemove=Désinstaller
italian.ActionRemove=Disinstalla
portuguese.ActionRemove=Desinstalar
russian.ActionRemove=Удалить
japanese.ActionRemove=アンインストール
english.ActionUpdate=Update: %1 → %2
turkish.ActionUpdate=Güncelle: %1 → %2
german.ActionUpdate=Aktualisieren: %1 → %2
spanish.ActionUpdate=Actualizar: %1 → %2
french.ActionUpdate=Mettre à jour : %1 → %2
italian.ActionUpdate=Aggiorna: %1 → %2
portuguese.ActionUpdate=Atualizar: %1 → %2
russian.ActionUpdate=Обновить: %1 → %2
japanese.ActionUpdate=更新: %1 → %2
english.ActionInstall=Install this version: %1 → %2
turkish.ActionInstall=Bu sürümü kur: %1 → %2
german.ActionInstall=Diese Version installieren: %1 → %2
spanish.ActionInstall=Instalar esta versión: %1 → %2
french.ActionInstall=Installer cette version : %1 → %2
italian.ActionInstall=Installa questa versione: %1 → %2
portuguese.ActionInstall=Instalar esta versão: %1 → %2
russian.ActionInstall=Установить эту версию: %1 → %2
japanese.ActionInstall=このバージョンをインストール: %1 → %2
english.ActionNoUpdate=Update (no newer version in this setup)
turkish.ActionNoUpdate=Güncelle (bu kurulumda daha yeni sürüm yok)
german.ActionNoUpdate=Aktualisieren (keine neuere Version in diesem Setup)
spanish.ActionNoUpdate=Actualizar (no hay una versión más reciente en este instalador)
french.ActionNoUpdate=Mettre à jour (pas de version plus récente dans ce programme)
italian.ActionNoUpdate=Aggiorna (nessuna versione più recente in questa installazione)
portuguese.ActionNoUpdate=Atualizar (não há versão mais recente neste instalador)
russian.ActionNoUpdate=Обновить (в этом установщике нет более новой версии)
japanese.ActionNoUpdate=更新（このセットアップに新しいバージョンはありません）

[Tasks]
; First, so they are not shown under the "additional shortcuts" heading. Checked by default; a silent setup installs them.
; autostart: on an installed PeekFPS (repair, update) the box shows how it is now instead (CurPageChanged in [Code]).
Name: "autostart"; Description: "{cm:AutostartTask}"
Name: "pawnio"; Description: "{cm:PawnIoTask}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\PeekFPS.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\PeekFPSStart.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\Assets\PresentMon.exe"; DestDir: "{app}\Assets"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Left by the versions named FPSMonitor.
Type: files; Name: "{app}\FPSMonitor.exe"
Type: files; Name: "{autoprograms}\FPSMonitor.lnk"
Type: files; Name: "{autodesktop}\FPSMonitor.lnk"

[Icons]
Name: "{autoprograms}\PeekFPS"; Filename: "{app}\PeekFPS.exe"
Name: "{autodesktop}\PeekFPS"; Filename: "{app}\PeekFPS.exe"; Tasks: desktopicon

[Run]
; .NET and the C++ runtime are inside the self-contained exe; the only external prerequisite is PawnIO
; (CPU temperature on Intel and AMD needs it), installed when the "pawnio" task is checked (the default).
; PawnIO is GPL-2.0-or-later (see THIRD-PARTY-NOTICES.md) and not bundled: winget fetches its official signed build.
; Skipped silently when winget is missing or the task is unchecked; the app then offers its own "PawnIO'yu kur" button.
; Through the 64-bit cmd.exe: Setup itself could not start the winget alias (CreateProcess error 1920, a message box in
; the middle of the install), and a winget failure then only sets an exit code instead of stopping the wizard.
Filename: "{sys}\cmd.exe"; \
  Parameters: "/c """"{localappdata}\Microsoft\WindowsApps\winget.exe"" install namazso.PawnIO -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity"""; \
  StatusMsg: "{cm:PawnIoStatus}"; Flags: runhidden waituntilterminated; Tasks: pawnio; Check: WingetFound
; Moves settings, startup task and ETW sessions from the old name FPSMonitor now (also in a silent update), so
; start with Windows does not point at the deleted FPSMonitor.exe until the app is opened. Runs as Setup (elevated).
Filename: "{app}\PeekFPS.exe"; Parameters: "--migrate"; Flags: runhidden waituntilterminated
; Start with Windows as chosen: on = HKCU Run -> PeekFPSStart.exe -> on-demand task (no UAC, listed in Task Manager's
; Startup apps), off = neither. Also turns the logon-trigger task of 1.7.1 and older into the new one.
Filename: "{app}\PeekFPS.exe"; Parameters: "--autostart {code:AutostartArg}"; Flags: runhidden waituntilterminated
; shellexec: the exe's manifest asks for admin, which a plain CreateProcess cannot satisfy.
Filename: "{app}\PeekFPS.exe"; Description: "{cm:LaunchProgram,PeekFPS}"; Flags: nowait postinstall skipifsilent shellexec

[UninstallRun]
; Remove the "start with Windows" scheduled task the app may have created (FPSMonitor: an old one never moved).
; The uninstall log keeps the entries of earlier versions, so the FPSMonitor one keeps its RunOnceId and the new one has its own.
Filename: "{sys}\schtasks.exe"; Parameters: "/delete /f /tn PeekFPS"; Flags: runhidden; RunOnceId: "DeletePeekFpsTask"
Filename: "{sys}\schtasks.exe"; Parameters: "/delete /f /tn FPSMonitor"; Flags: runhidden; RunOnceId: "DeleteAutostartTask"

[Code]
const
  AppMutexName = 'FPSMonitor.SingleInstance'; { the running app's mutex kept the old name }
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{A6B019A4-7301-4BBF-B033-7373274DB7B2}_is1';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';

var
  ActionPage: TInputOptionWizardPage;
  InstalledVersion: String; { '' when PeekFPS (or FPSMonitor) is not installed }
  AutostartWas: Boolean;    { start with Windows before this setup changed anything }
  AutostartBoxSet: Boolean;
  Leaving: Boolean;         { "Uninstall" was picked: close without the "exit setup?" question }

function WingetFound: Boolean;
begin
  Result := FileExists(ExpandConstant('{localappdata}\Microsoft\WindowsApps\winget.exe'));
end;

function TaskExists(Name: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\schtasks.exe'), '/query /tn ' + Name, '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

{ On = the startup task exists (PeekFPS, or FPSMonitor of 1.5.0) and Task Manager has not disabled it (odd first byte). }
function AutostartOn: Boolean;
var
  Approved: AnsiString;
begin
  Result := TaskExists('PeekFPS') or TaskExists('FPSMonitor');
  if Result and RegQueryBinaryValue(HKCU, ApprovedKey, 'PeekFPS', Approved) and (Length(Approved) > 0) then
    Result := (Ord(Approved[1]) and 1) = 0;
end;

{ -1, 0, 1 for A < B, A = B, A > B, with dotted versions such as 1.7.1. }
function CompareVersions(A, B: String): Integer;
var
  X, Y, I: Integer;
begin
  Result := 0;
  while (Result = 0) and ((A <> '') or (B <> '')) do
  begin
    I := Pos('.', A); if I = 0 then I := Length(A) + 1;
    X := StrToIntDef(Copy(A, 1, I - 1), 0); Delete(A, 1, I);
    I := Pos('.', B); if I = 0 then I := Length(B) + 1;
    Y := StrToIntDef(Copy(B, 1, I - 1), 0); Delete(B, 1, I);
    if X < Y then Result := -1 else if X > Y then Result := 1;
  end;
end;

{ Running processes matching a WQL condition; 0 when WMI cannot be asked. }
function CountProcesses(Where: String): Integer;
var
  Wmi: Variant;
begin
  Result := 0;
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Wmi := Wmi.ConnectServer('.', 'root\CIMV2');
    Result := Wmi.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE ' + Where).Count;
  except
  end;
end;

procedure KillProcesses(Where: String);
var
  Wmi, Found: Variant;
  I: Integer;
begin
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Wmi := Wmi.ConnectServer('.', 'root\CIMV2');
    Found := Wmi.ExecQuery('SELECT * FROM Win32_Process WHERE ' + Where);
    for I := 0 to Found.Count - 1 do
      Found.ItemIndex(I).Terminate();
  except
  end;
end;

{ Waits up to Tenths x 0.1 s for no process to match. }
function WaitGone(Where: String; Tenths: Integer): Boolean;
var
  I: Integer;
begin
  for I := 1 to Tenths do
  begin
    if CountProcesses(Where) = 0 then Break;
    Sleep(100);
  end;
  Result := CountProcesses(Where) = 0;
end;

{ Closes a running PeekFPS without asking: first the way the tray's Exit does (--quit), by force after 5 s.
  Its PresentMon (the copy under Dir\Assets; another tool's PresentMon is left alone) is closed too. }
procedure CloseApp(Dir: String);
var
  Code: Integer;
  Apps, PresentMons: String;
begin
  if CheckForMutexes(AppMutexName) and FileExists(Dir + '\PeekFPS.exe') then
    Exec(Dir + '\PeekFPS.exe', '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Apps := '(Name = ''PeekFPS.exe'' OR Name = ''FPSMonitor.exe'')';
  StringChangeEx(Dir, '\', '\\', True); { WQL strings escape backslashes }
  PresentMons := 'Name = ''PresentMon.exe'' AND ExecutablePath LIKE ''' + Dir + '\\%''';
  if not WaitGone(Apps, 50) then
  begin
    KillProcesses(Apps);
    WaitGone(Apps, 30);
  end;
  if not WaitGone(PresentMons, 20) then
  begin
    KillProcesses(PresentMons);
    WaitGone(PresentMons, 30);
  end;
end;

function InitializeSetup: Boolean;
begin
  if not RegQueryStringValue(HKLM64, UninstallKey, 'DisplayVersion', InstalledVersion) then InstalledVersion := '';
  AutostartWas := AutostartOn;
  Result := True;
end;

{ Installed: the first page offers Repair (same version), Uninstall, and Update (newer setup) or this older version. }
procedure InitializeWizard;
var
  Order: Integer;
begin
  if InstalledVersion = '' then Exit;
  Order := CompareVersions('{#AppVer}', InstalledVersion);
  ActionPage := CreateInputOptionPage(wpWelcome, CustomMessage('ActionCaption'),
    FmtMessage(CustomMessage('ActionDesc'), [InstalledVersion, '{#AppVer}']), '', True, False);
  ActionPage.Add(FmtMessage(CustomMessage('ActionRepair'), [InstalledVersion]));
  ActionPage.Add(CustomMessage('ActionRemove'));
  if Order > 0 then ActionPage.Add(FmtMessage(CustomMessage('ActionUpdate'), [InstalledVersion, '{#AppVer}']))
  else if Order < 0 then ActionPage.Add(FmtMessage(CustomMessage('ActionInstall'), [InstalledVersion, '{#AppVer}']))
  else ActionPage.Add(CustomMessage('ActionNoUpdate'));
  ActionPage.CheckListBox.ItemEnabled[0] := Order = 0;
  ActionPage.CheckListBox.ItemEnabled[2] := Order <> 0;
  if Order = 0 then ActionPage.SelectedValueIndex := 0 else ActionPage.SelectedValueIndex := 2;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  { Repair and update: the start-with-Windows box shows how it is now (once, so Back does not undo a change). }
  if (CurPageID = wpSelectTasks) and (InstalledVersion <> '') and not AutostartBoxSet then
  begin
    if AutostartWas then WizardSelectTasks('autostart') else WizardSelectTasks('!autostart');
    AutostartBoxSet := True;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Uninstaller: String;
  Code: Integer;
begin
  Result := True;
  if (ActionPage <> nil) and (CurPageID = ActionPage.ID) and (ActionPage.SelectedValueIndex = 1) then
  begin
    Result := False;
    if RegQueryStringValue(HKLM64, UninstallKey, 'UninstallString', Uninstaller) then
    begin
      Uninstaller := RemoveQuotes(Uninstaller);
      CloseApp(ExtractFileDir(Uninstaller)); { an older uninstaller would ask to close the app }
      Exec(Uninstaller, '', '', SW_SHOW, ewNoWait, Code);
    end;
    Leaving := True;
    WizardForm.Close;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if Leaving then Confirm := False;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseApp(ExpandConstant('{app}'));
  Result := '';
end;

{ A silent repair or update keeps start with Windows as it was; otherwise the box decides. }
function AutostartArg(Param: String): String;
var
  On: Boolean;
begin
  if WizardSilent and (InstalledVersion <> '') then On := AutostartWas else On := WizardIsTaskSelected('autostart');
  if On then Result := 'on' else Result := 'off';
end;

function InitializeUninstall: Boolean;
begin
  CloseApp(ExpandConstant('{app}'));
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKCU, RunKey, 'PeekFPS');
    RegDeleteValue(HKCU, ApprovedKey, 'PeekFPS');
  end;
end;
