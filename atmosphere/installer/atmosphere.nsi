; Instalador do Atmosphere (NSIS 3). Instala só para o usuário atual, sem pedir administrador.
; Compilar:  makensis -DVERSION=0.3.0 -DSRCDIR=<pasta do publish> -DOUTFILE=Atmosphere-Setup-0.3.0.exe atmosphere.nsi
; Modo silencioso (usado pela atualização automática):  Atmosphere-Setup.exe /S /UPDATE

Unicode true
!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"

!ifndef VERSION
  !error "Defina -DVERSION=x.y.z"
!endif
!ifndef SRCDIR
  !error "Defina -DSRCDIR=pasta do dotnet publish"
!endif
!ifndef OUTFILE
  !define OUTFILE "Atmosphere-Setup-${VERSION}.exe"
!endif

!define APP "Atmosphere"
!define EXE "Atmosphere.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Atmosphere"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APP}"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\Atmosphere"
InstallDirRegKey HKCU "Software\Atmosphere" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "Atmosphere ${VERSION}"
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=0 "ProductName" "Atmosphere"
VIAddVersionKey /LANG=0 "FileDescription" "Instalador do Atmosphere"
VIAddVersionKey /LANG=0 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=0 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=0 "LegalCopyright" "Atmosphere"

!define MUI_ICON "atmosphere.ico"
!define MUI_UNICON "atmosphere.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Instalar o Atmosphere ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Ambientes completos para o Windows: papel de parede, cores, sons, Pomodoro e integração com Office, VS Code e navegadores.$\r$\n$\r$\nA instalação é só para o seu usuário e não precisa de administrador. Seus temas, configurações e o backup do Windows são mantidos ao atualizar.$\r$\n$\r$\nSe uma versão antiga (do arquivo .zip) estiver aberta, ela será fechada."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Atmosphere agora"
!define MUI_COMPONENTSPAGE_NODESC

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!define MUI_UNCONFIRMPAGE_TEXT_TOP "O Atmosphere será fechado e o seu Windows voltará ao padrão original (papel de parede, cores, modo escuro/claro e aplicativos), usando o backup feito antes da primeira mudança."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "PortugueseBR"

; Fecha o Atmosphere aberto (com calma; à força só se não fechar).
!macro CloseApp UN
Function ${UN}CloseApp
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ExecWait '"$INSTDIR\${EXE}" --quit'
    Sleep 1500
  ${EndIf}
  StrCpy $1 0
  loop:
    ClearErrors
    IfFileExists "$INSTDIR\${EXE}" 0 done
    FileOpen $0 "$INSTDIR\${EXE}" a
    IfErrors 0 unlocked
    IntOp $1 $1 + 1
    ${If} $1 > 10
      nsExec::Exec 'taskkill /F /IM ${EXE}'
      Sleep 1500
      Goto done
    ${EndIf}
    Sleep 500
    Goto loop
  unlocked:
    FileClose $0
  done:
  ; Uma versão "portátil" antiga (do .zip) aberta de outra pasta também precisa fechar.
  nsExec::Exec 'taskkill /F /IM ${EXE}'
FunctionEnd
!macroend
!insertmacro CloseApp ""
!insertmacro CloseApp "un."

Section "Atmosphere" SecMain
  SectionIn RO
  Call CloseApp
  SetOutPath "$INSTDIR"
  File "${SRCDIR}\${EXE}"
  RMDir /r "$INSTDIR\Themes"
  File /r "${SRCDIR}\Themes"
  File "atmosphere.ico"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"

  CreateShortcut "$SMPROGRAMS\Atmosphere.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0

  WriteRegStr HKCU "Software\Atmosphere" "InstallDir" "$INSTDIR"

  ; Entrada em Configurações > Aplicativos instalados
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "Atmosphere"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "Atmosphere"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${EXE},0"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\Desinstalar.exe" /S'
  WriteRegStr HKCU "${UNINST_KEY}" "URLInfoAbout" "https://github.com/Trajola12345/MeusProjetos"
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize" "$0"

  ; Arquivos .atmosphere abrem no Atmosphere (importar tema)
  WriteRegStr HKCU "Software\Classes\.atmosphere" "" "Atmosphere.Theme"
  WriteRegStr HKCU "Software\Classes\Atmosphere.Theme" "" "Tema do Atmosphere"
  WriteRegStr HKCU "Software\Classes\Atmosphere.Theme\DefaultIcon" "" "$INSTDIR\${EXE},0"
  WriteRegStr HKCU "Software\Classes\Atmosphere.Theme\shell\open\command" "" '"$INSTDIR\${EXE}" "%1"'
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'

  ; Se "Iniciar com o Windows" estava ligado (ex.: na versão .zip), passa a apontar para a cópia instalada.
  ReadRegStr $0 HKCU "${RUN_KEY}" "Atmosphere"
  ${If} $0 != ""
    WriteRegStr HKCU "${RUN_KEY}" "Atmosphere" '"$INSTDIR\${EXE}" --minimized'
  ${EndIf}
SectionEnd

Section /o "Atalho na área de trabalho" SecDesktop
  CreateShortcut "$DESKTOP\Atmosphere.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0
SectionEnd

Function .onInstSuccess
  ; Atualização silenciosa: abre o app de novo ao terminar.
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    Exec '"$INSTDIR\${EXE}"'
  ${EndIf}
FunctionEnd

Section "Uninstall"
  Call un.CloseApp

  ; Devolve o Windows ao padrão original usando o backup do app.
  StrCpy $2 0
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    ExecWait '"$INSTDIR\${EXE}" --uninstall' $2
  ${EndIf}
  ${If} $2 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Algumas configurações não puderam ser restauradas automaticamente. O backup foi mantido em $LOCALAPPDATA\Atmosphere\Backup (veja também a pasta Logs)." /SD IDOK
  ${EndIf}

  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\atmosphere.ico"
  RMDir /r "$INSTDIR\Themes"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir "$INSTDIR"

  Delete "$SMPROGRAMS\Atmosphere.lnk"
  Delete "$DESKTOP\Atmosphere.lnk"

  DeleteRegKey HKCU "${UNINST_KEY}"
  DeleteRegKey HKCU "Software\Atmosphere"
  DeleteRegValue HKCU "${RUN_KEY}" "Atmosphere"
  ReadRegStr $0 HKCU "Software\Classes\.atmosphere" ""
  ${If} $0 == "Atmosphere.Theme"
    DeleteRegKey HKCU "Software\Classes\.atmosphere"
  ${EndIf}
  DeleteRegKey HKCU "Software\Classes\Atmosphere.Theme"
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'

  ; Dados do usuário: só apaga se pedir, e só se a restauração deu certo (senão o backup ainda é necessário).
  ${If} $2 == 0
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Apagar também seus temas criados, configurações, estatísticas e o backup (pasta $LOCALAPPDATA\Atmosphere)?$\r$\n$\r$\nSe escolher Não, tudo fica guardado caso você instale de novo." /SD IDNO IDNO keep
      RMDir /r "$LOCALAPPDATA\Atmosphere"
    keep:
  ${EndIf}
SectionEnd
