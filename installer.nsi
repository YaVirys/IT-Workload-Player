Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"

Name "Плеер IT Workload"
OutFile "dist\ITWorkload-Player-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\ITWorkloadMedia"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
SetOverwrite on
BrandingText "IT Workload · Плеер Windows"
VIProductVersion "2.0.1.0"
VIAddVersionKey /LANG=1049 "ProductName" "Плеер IT Workload"
VIAddVersionKey /LANG=1049 "FileDescription" "Установка плеера IT Workload"
VIAddVersionKey /LANG=1049 "FileVersion" "2.0.1"
VIAddVersionKey /LANG=1049 "LegalCopyright" "IT Workload"
!define MUI_ABORTWARNING
!define MUI_ICON "media.ico"
!define MUI_UNICON "media.ico"
!define MUI_WELCOMEPAGE_TITLE "Плеер Windows для IT Workload"
!define MUI_WELCOMEPAGE_TEXT "Музыка из Windows появится в шапке V2 вашего сайта.$\r$\n$\r$\nПриложение работает в фоне, без терминала. Администратор и отдельная установка .NET не требуются.$\r$\n$\r$\nПосле установки нажмите в приложении «Подключить сайт»."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\ITWorkload.MediaAgent.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Открыть плеер IT Workload"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "Russian"

Var NoStartup



Function StopPlayer
  IfFileExists "$INSTDIR\ITWorkload.MediaAgent.exe" 0 done
  ExecWait '"$INSTDIR\ITWorkload.MediaAgent.exe" --shutdown'
  ; The app exits through its local per-user pipe; allow Kestrel to stop.
  Sleep 4500
done:
FunctionEnd

Section "Плеер Windows (обязательно)" SEC_MAIN
  SectionIn RO
  Call StopPlayer
  SetOutPath "$INSTDIR"
  ClearErrors
  File /r /x "*.pdb" "publish\*.*"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "Не удалось обновить файлы. Закройте плеер и повторите установку."
    Abort
  ${EndIf}
  FileOpen $0 "$INSTDIR\installed-by-itw.txt" w
  FileWrite $0 "ITWorkloadMedia 2.0"
  FileClose $0
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "DisplayName" "Плеер IT Workload"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "DisplayVersion" "2.0.1"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "Publisher" "IT Workload"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "DisplayIcon" "$INSTDIR\ITWorkload.MediaAgent.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia" "NoRepair" 1
SectionEnd

Section "Запускать при входе в Windows" SEC_STARTUP
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ITWorkloadMedia" '"$INSTDIR\ITWorkload.MediaAgent.exe" --background'
SectionEnd

Section "Ярлык на рабочем столе" SEC_DESKTOP
  CreateShortcut "$DESKTOP\Плеер IT Workload.lnk" "$INSTDIR\ITWorkload.MediaAgent.exe"
SectionEnd

Section "-Ярлык в меню Пуск"
  CreateShortcut "$SMPROGRAMS\Плеер IT Workload.lnk" "$INSTDIR\ITWorkload.MediaAgent.exe"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_MAIN} "Приложение с настройками и значком в системном трее. Работает в вашей учётной записи Windows."
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_STARTUP} "Тихий запуск в фоне после входа в Windows. Консоль открывать не нужно."
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_DESKTOP} "Открывает настройки плеера двойным щелчком."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function un.onInit
  SetShellVarContext current
  StrCmp $INSTDIR "$LOCALAPPDATA\Programs\ITWorkloadMedia" +3 0
    MessageBox MB_OK|MB_ICONSTOP "Неверная папка установки. Удаление остановлено."
    Abort
  IfFileExists "$INSTDIR\installed-by-itw.txt" +3 0
    MessageBox MB_OK|MB_ICONSTOP "Не найдены файлы установки плеера. Удаление остановлено."
    Abort
FunctionEnd

Section "Uninstall"
  ExecWait '"$INSTDIR\ITWorkload.MediaAgent.exe" --shutdown'
  Sleep 4500
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ITWorkloadMedia"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ITWorkloadMedia"
  Delete "$DESKTOP\Плеер IT Workload.lnk"
  Delete "$SMPROGRAMS\Плеер IT Workload.lnk"
  ; This is the app-owned directory verified by the installation marker above.
  RMDir /r "$INSTDIR"
  ; DPAPI settings are intentionally retained so reinstalling keeps site pairing.
SectionEnd


Function .onInit
  SetShellVarContext current
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\ITWorkloadMedia"
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "Нужна 64-разрядная Windows."
    Abort
  ${EndIf}
  ${GetParameters} $R0
  ${GetOptions} $R0 "/NOSTARTUP" $NoStartup
  IfErrors +2 0
    SectionSetFlags ${SEC_STARTUP} 0
FunctionEnd
