; Установщик Full Lock (Inno Setup 6). Собирается из готовой игры:
;   ISCC.exe /DVersion=14 Tools\Installer\FullLock.iss   ->  Builds\FullLock_Setup_v14.exe
; Умеет поставить игру заново или обновить ту, что уже есть: из прошлой установки или из распакованного архива
; (в том числе старого, под названием Apex Racing). Сохранения лежат не в папке игры, обновление их не трогает.

#ifndef Version
  #define Version "15.5"
#endif
#ifndef Id
  #define Id "8C1E5F7A-4B1D-4E5B-9B63-7D0E2F1C6A54"
#endif
#ifndef AppName
  #define AppName "Full Lock"
#endif
#ifndef GameDir
  #define GameDir "..\..\Builds\Windows"
#endif

[Setup]
AppId={{{#Id}}
AppName={#AppName}
AppVersion={#Version}
AppVerName={#AppName} {#Version}
AppPublisher=Signa Inc
AppPublisherURL=https://t.me/Signa_Inc
DefaultDirName={localappdata}\Programs\{#AppName}
Uninstallable=KeepRegistration
CreateUninstallRegKey=KeepRegistration
; Без прав администратора: игра ставится только для своего пользователя.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
DirExistsWarning=no
UsePreviousAppDir=yes
CloseApplications=yes
OutputDir=..\..\Builds
OutputBaseFilename=FullLock_Setup_v{#Version}
SetupIconFile=FullLock.ico
WizardSmallImageFile=small.bmp
WizardStyle=modern
UninstallDisplayIcon={app}\FullLock.exe
; /DQuick — проверить сам сценарий за секунды, без сжатия.
#ifdef Quick
Compression=none
#else
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
LZMANumBlockThreads=4
#endif

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "startmenu"; Description: "Добавить в меню «Пуск»"
Name: "desktop"; Description: "Ярлык на рабочем столе"

[InstallDelete]
; При обновлении старые данные игры заменяются целиком, старый запускающий файл убирается.
Type: filesandordirs; Name: "{app}\ApexRacing_Data"
Type: files; Name: "{app}\ApexRacing.exe"
Type: filesandordirs; Name: "{app}\FullLock_Data"

[Files]
Source: "{#GameDir}\*"; DestDir: "{app}"; Excludes: "*DoNotShip*,benchmark.txt"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "..\..\CREDITS.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Audio\EngineLab\Responses\LICENSE"; DestDir: "{app}\Licenses"; DestName: "engine-sim.txt"; Flags: ignoreversion
Source: "..\Audio\Recordings\LICENSE"; DestDir: "{app}\Licenses"; DestName: "engine-audio.txt"; Flags: ignoreversion
Source: "..\Licenses\OFL.txt"; DestDir: "{app}\Licenses"; DestName: "fonts-OFL.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\FullLock.exe"; Tasks: startmenu; Check: not FromGame
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\FullLock.exe"; Tasks: desktop; Check: not FromGame

[Run]
Filename: "{app}\FullLock.exe"; Description: "Запустить игру"; Flags: nowait postinstall skipifsilent
Filename: "{app}\FullLock.exe"; WorkingDir: "{app}"; Parameters: "{code:RestartArgs}"; Flags: nowait; Check: FromGame

[Code]
const
  SearchLimit = 8000;   // мс: дольше не ищем, папку можно указать самому

var
  ModePage: TInputOptionWizardPage;
  FoundPage: TWizardPage;
  FoundList: TNewComboBox;
  FoundNote: TNewStaticText;
  Searched: Boolean;
  SearchStarted: Cardinal;

function GetTickCount: Cardinal; external 'GetTickCount@kernel32.dll stdcall';
function OpenProcess(Access: Cardinal; Inherit: Boolean; PID: Cardinal): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Timeout: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function FromGame: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:GAMEPID|}') <> '');
end;

// У распакованной копии нет записи в реестре. Установка в другой папке должна остаться нетронутой.
function KeepRegistration: Boolean;
var
  Previous: String;
begin
  Result := True;
  if not FromGame then Exit;
  Result := RegQueryStringValue(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#Id}' + '}_is1', 'InstallLocation', Previous)
    and (CompareText(RemoveBackslashUnlessRoot(Previous), RemoveBackslashUnlessRoot(WizardDirValue)) = 0);
end;

function RestartArgs(Param: String): String;
var
  Port: Integer;
begin
  Result := '';
  Port := StrToIntDef(ExpandConstant('{param:TESTPORT|}'), 0);
  if (Port > 0) and (Port <= 65535) then
    Result := '-updatefeed http://127.0.0.1:' + IntToStr(Port) + '/latest';
end;

function IsGame(Dir: String): Boolean;
begin
  Result := (FileExists(Dir + '\ApexRacing.exe') and DirExists(Dir + '\ApexRacing_Data'))
         or (FileExists(Dir + '\FullLock.exe') and DirExists(Dir + '\FullLock_Data'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  PID: Integer;
  Game: THandle;
begin
  Result := '';
  if not FromGame then Exit;
  if (CompareText(WizardDirValue, ExpandConstant('{param:DIR|}')) <> 0) or not IsGame(WizardDirValue) then
  begin
    Result := 'Не удалось подтвердить папку игры. Запустите обновление заново.';
    Exit;
  end;
  PID := StrToIntDef(ExpandConstant('{param:GAMEPID|}'), 0);
  Result := 'Не удалось дождаться выхода из игры. Закройте Full Lock и повторите обновление.';
  if PID <= 0 then Exit;
  Game := OpenProcess($00100000, False, PID);  // SYNCHRONIZE
  if Game = 0 then
  begin
    if DLLGetLastError = 87 then Result := '';  // процесс уже завершился
    Exit;
  end;
  try
    if WaitForSingleObject(Game, 60000) = 0 then Result := '';
  finally
    CloseHandle(Game);
  end;
end;

procedure Remember(Dir: String);
var
  I: Integer;
begin
  Dir := RemoveBackslashUnlessRoot(Dir);
  if not IsGame(Dir) then Exit;
  for I := 0 to FoundList.Items.Count - 1 do
    if CompareText(FoundList.Items[I], Dir) = 0 then Exit;
  FoundList.Items.Add(Dir);
end;

procedure Look(Dir: String; Depth: Integer);
var
  Found: TFindRec;
begin
  if GetTickCount - SearchStarted > SearchLimit then Exit;
  if IsGame(Dir) then
  begin
    Remember(Dir);
    Exit;
  end;
  if Depth = 0 then Exit;
  if not FindFirst(AddBackslash(Dir) + '*', Found) then Exit;
  try
    repeat
      // Только обычные папки: скрытые, системные и ссылки пропускаем, как и заведомо чужие.
      if (Found.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and (Found.Attributes and ($2 or $4 or $400) = 0)
        and (Found.Name <> '.') and (Found.Name <> '..') and (CompareText(Found.Name, 'Windows') <> 0)
        and (CompareText(Found.Name, 'AppData') <> 0) and (CompareText(Found.Name, 'node_modules') <> 0) then
        Look(AddBackslash(Dir) + Found.Name, Depth - 1);
    until not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

procedure Search;
var
  Previous: String;
  Letter: Integer;
  Progress: TOutputProgressWizardPage;
begin
  if Searched then Exit;
  Searched := True;
  Progress := CreateOutputProgressPage('Ищу игру', 'Смотрю, где она уже лежит. Это несколько секунд.');
  Progress.Show;
  try
    SearchStarted := GetTickCount;
    if RegQueryStringValue(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#Id}' + '}_is1', 'InstallLocation', Previous) then
      Remember(Previous);
    // Сначала там, куда обычно распаковывают, потом по дискам.
    Progress.SetProgress(1, 5);
    Look(ExpandConstant('{userdesktop}'), 3);
    Look(ExpandConstant('{%USERPROFILE}\Downloads'), 3);
    Progress.SetProgress(2, 5);
    Look(ExpandConstant('{userdocs}'), 3);
    Look(ExpandConstant('{localappdata}\Programs'), 2);
    Progress.SetProgress(3, 5);
    for Letter := Ord('C') to Ord('Z') do
      if DirExists(Chr(Letter) + ':\') then Look(Chr(Letter) + ':\', 3);
    Progress.SetProgress(5, 5);
  finally
    Progress.Hide;
  end;
  if FoundList.Items.Count > 0 then
  begin
    FoundList.ItemIndex := 0;
    FoundNote.Caption := 'Нашлась здесь. Если нужна другая папка, выберите её из списка или укажите сами.';
  end
  else
    FoundNote.Caption := 'Игра сама не нашлась. Укажите папку, где лежит ApexRacing.exe или FullLock.exe.';
end;

procedure Browse(Sender: TObject);
var
  Dir: String;
begin
  Dir := FoundList.Text;
  if not BrowseForFolder('Папка с игрой', Dir, False) then Exit;
  if not IsGame(Dir) then
  begin
    MsgBox('В этой папке нет игры: нужна та, где лежит ApexRacing.exe или FullLock.exe.', mbError, MB_OK);
    Exit;
  end;
  Remember(Dir);
  FoundList.ItemIndex := FoundList.Items.IndexOf(RemoveBackslashUnlessRoot(Dir));
end;

procedure InitializeWizard;
var
  Button: TNewButton;
begin
  ModePage := CreateInputOptionPage(wpWelcome, 'Что сделать', 'Поставить игру или обновить ту, что уже есть', '', True, False);
  ModePage.Add('Установить игру');
  ModePage.Add('Обновить уже установленную или распакованную из архива');
  ModePage.SelectedValueIndex := 0;
  if RegKeyExists(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#Id}' + '}_is1') then
    ModePage.SelectedValueIndex := 1;

  FoundPage := CreateCustomPage(ModePage.ID, 'Где лежит игра', 'Обновление заменит файлы в этой папке, сохранения останутся');
  FoundNote := TNewStaticText.Create(FoundPage);
  FoundNote.Parent := FoundPage.Surface;
  FoundNote.AutoSize := False;
  FoundNote.WordWrap := True;
  FoundNote.Width := FoundPage.SurfaceWidth;
  FoundNote.Height := ScaleY(36);
  FoundList := TNewComboBox.Create(FoundPage);
  FoundList.Parent := FoundPage.Surface;
  FoundList.Style := csDropDownList;
  FoundList.Top := ScaleY(44);
  FoundList.Width := FoundPage.SurfaceWidth;
  Button := TNewButton.Create(FoundPage);
  Button.Parent := FoundPage.Surface;
  Button.Caption := 'Указать папку…';
  Button.Top := ScaleY(80);
  Button.Width := ScaleX(140);
  Button.Height := ScaleY(26);
  Button.OnClick := @Browse;
end;

function Updating: Boolean;
begin
  Result := ModePage.SelectedValueIndex = 1;
end;

// Обновляем установленную игру: ярлыки уже сделаны (или их не захотели), второй раз про них не спрашиваем.
// Что выбрали тогда, установщик помнит сам. Распакованную из архива ещё не ставили, там вопрос нужен.
function AlreadyInstalled: Boolean;
begin
  Result := Updating and RegKeyExists(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#Id}' + '}_is1');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  // Тихая установка (/SILENT) берёт папку из прошлого раза или из /DIR, искать и спрашивать некого.
  if WizardSilent then Result := (PageID = ModePage.ID) or (PageID = FoundPage.ID)
  else Result := ((PageID = FoundPage.ID) and not Updating) or ((PageID = wpSelectDir) and Updating)
    or ((PageID = wpSelectTasks) and AlreadyInstalled);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if not WizardSilent and (CurPageID = FoundPage.ID) then Search;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if WizardSilent or (CurPageID <> FoundPage.ID) then Exit;
  if FoundList.ItemIndex < 0 then
  begin
    MsgBox('Укажите папку с игрой или вернитесь назад и выберите «Установить игру».', mbError, MB_OK);
    Result := False;
    Exit;
  end;
  WizardForm.DirEdit.Text := FoundList.Items[FoundList.ItemIndex];
end;
