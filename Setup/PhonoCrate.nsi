; Setup-Programm. Aufruf: makensis -DVERSION=0.15.0 -DPAKET=<Ordner mit PhonoCrate.exe> -DDATENSCHUTZORDNER=<Ordner mit Textfassungen> -DAUSGABE=<Datei> Setup/PhonoCrate.nsi
; Installiert je Windows-Konto, damit das eingebaute Update die Programmdatei ohne Administratorrechte austauschen kann.
Unicode true
SetCompressor /SOLID lzma
RequestExecutionLevel user
ManifestDPIAware true

!include MUI2.nsh
!include LogicLib.nsh
!include x64.nsh
!include WinVer.nsh
!include WordFunc.nsh
!include FileFunc.nsh
!include nsDialogs.nsh

!define DEINSTALLATION "Software\Microsoft\Windows\CurrentVersion\Uninstall\PhonoCrate"
!define AUTOSTART "Software\Microsoft\Windows\CurrentVersion\Run"

Name "PhonoCrate"
OutFile "${AUSGABE}"
InstallDir "$LOCALAPPDATA\Programs\PhonoCrate"
InstallDirRegKey HKCU "${DEINSTALLATION}" "InstallLocation"
BrandingText "PhonoCrate ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "PhonoCrate"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "PhonoCrate Setup"
VIAddVersionKey "LegalCopyright" "© 2026 SPoA.app, EUPL 1.2"

!define MUI_ICON "..\src\PhonoCrate.App\Assets\cd.ico"
!define MUI_UNICON "..\src\PhonoCrate.App\Assets\cd.ico"
!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_LANGDLL_WINDOWTITLE "PhonoCrate ${VERSION}"
!define MUI_LANGDLL_INFO "Language · Sprache · Langue"
!define MUI_WELCOMEPAGE_TEXT "$(WILLKOMMEN)"
!insertmacro MUI_PAGE_WELCOME
; Zeigt nur an, was wohin übertragen wird. Eine Zustimmung ist das nicht, deshalb heißt der Knopf „Weiter“.
!define MUI_PAGE_HEADER_TEXT "$(DATENSCHUTZ)"
!define MUI_PAGE_HEADER_SUBTEXT "$(DATENSCHUTZ_KURZ)"
!define MUI_LICENSEPAGE_TEXT_TOP " "
!define MUI_LICENSEPAGE_TEXT_BOTTOM "$(DATENSCHUTZ_ORT)"
!define MUI_LICENSEPAGE_BUTTON "$(^NextBtn)"
!insertmacro MUI_PAGE_LICENSE "$(DATENSCHUTZ_TEXT)"
!define MUI_PAGE_CUSTOMFUNCTION_PRE NurNeu
!insertmacro MUI_PAGE_DIRECTORY
Page custom DatenbankSeite DatenbankPruefen
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN ""
!define MUI_FINISHPAGE_RUN_FUNCTION Starten
!define MUI_FINISHPAGE_RUN_TEXT "$(STARTEN)"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_TEXT "$(DESKTOP)"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION Desktop
!define MUI_PAGE_CUSTOMFUNCTION_SHOW DesktopHaken
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "$(WEG)"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
; Welche Sprachen es gibt, steht nur hier: Kürzel wie im Programm und Name bei NSIS.
; Die erste gilt, wenn Windows eine andere benutzt.
!macro SPRACHEN MACRO
  !insertmacro ${MACRO} en English
  !insertmacro ${MACRO} bg Bulgarian
  !insertmacro ${MACRO} es Spanish
  !insertmacro ${MACRO} cs Czech
  !insertmacro ${MACRO} da Danish
  !insertmacro ${MACRO} de German
  !insertmacro ${MACRO} et Estonian
  !insertmacro ${MACRO} el Greek
  !insertmacro ${MACRO} fr French
  !insertmacro ${MACRO} ga Irish
  !insertmacro ${MACRO} hr Croatian
  !insertmacro ${MACRO} it Italian
  !insertmacro ${MACRO} lv Latvian
  !insertmacro ${MACRO} lt Lithuanian
  !insertmacro ${MACRO} hu Hungarian
  !insertmacro ${MACRO} mt Maltese
  !insertmacro ${MACRO} nl Dutch
  !insertmacro ${MACRO} pl Polish
  !insertmacro ${MACRO} pt Portuguese
  !insertmacro ${MACRO} ro Romanian
  !insertmacro ${MACRO} sk Slovak
  !insertmacro ${MACRO} sl Slovenian
  !insertmacro ${MACRO} fi Finnish
  !insertmacro ${MACRO} sv Swedish
  !insertmacro ${MACRO} nb Norwegian
  !insertmacro ${MACRO} uk Ukrainian
  !insertmacro ${MACRO} tr Turkish
  !insertmacro ${MACRO} ja Japanese
  !insertmacro ${MACRO} ar Arabic
  !insertmacro ${MACRO} he Hebrew
  !insertmacro ${MACRO} af Afrikaans
  !insertmacro ${MACRO} gsw SwissGerman
  !insertmacro ${MACRO} rm Romansh
  !insertmacro ${MACRO} is Icelandic
  !insertmacro ${MACRO} lb Luxembourgish
  !insertmacro ${MACRO} ca Catalan
  !insertmacro ${MACRO} cy Welsh
  !insertmacro ${MACRO} sq Albanian
  !insertmacro ${MACRO} sr Serbian
  !insertmacro ${MACRO} mk Macedonian
  !insertmacro ${MACRO} zh SimpChinese
  !insertmacro ${MACRO} ko Korean
  !insertmacro ${MACRO} hi Hindi
  !insertmacro ${MACRO} ru Russian
  !insertmacro ${MACRO} fa Farsi
  !insertmacro ${MACRO} vi Vietnamese
  !insertmacro ${MACRO} id Indonesian
  !insertmacro ${MACRO} fil Filipino
!macroend

!macro SPRACHE_LADEN KUERZEL NAME
  ; Was NSIS nicht mitbringt, liegt neben den eigenen Texten.
  !if /FileExists "Sprachen/${NAME}.nlf"
    !insertmacro MUI_LANGUAGEEX "Sprachen" "${NAME}"
  !else
    !insertmacro MUI_LANGUAGE "${NAME}"
  !endif
  !include "Sprachen/${KUERZEL}.nsh"
  ; Wo der Datenschutzhinweis noch nicht übersetzt ist, steht er auf Englisch.
  !if /FileExists "${DATENSCHUTZORDNER}/${KUERZEL}.txt"
    LicenseLangString DATENSCHUTZ_TEXT ${LANG_${NAME}} "${DATENSCHUTZORDNER}/${KUERZEL}.txt"
  !else
    LicenseLangString DATENSCHUTZ_TEXT ${LANG_${NAME}} "${DATENSCHUTZORDNER}/en.txt"
  !endif
!macroend
!insertmacro SPRACHEN SPRACHE_LADEN

; Stellt $LANGUAGE nach dem Kürzel in $0 ein. Ein unbekanntes ändert nichts.
!macro SPRACHE_EINSTELLEN KUERZEL NAME
  ${If} $0 == "${KUERZEL}"
    StrCpy $LANGUAGE ${LANG_${NAME}}
  ${EndIf}
!macroend
; Schreibt das Kürzel zu $LANGUAGE nach $0.
!macro SPRACHE_KUERZEL KUERZEL NAME
  ${If} $LANGUAGE = ${LANG_${NAME}}
    StrCpy $0 "${KUERZEL}"
  ${EndIf}
!macroend

Var SpracheBisher ; die Sprache, in der das Programm ohne eine neue Wahl startet
Var Vorhanden ; Version einer früheren Installation
Var DbBisher ; Ordner, in dem die Datenbank der Sammlung bisher liegt
Var DbOrdner ; der gewählte Ordner
Var DbFeld

Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "$(KEIN64)" /SD IDOK
    Abort
  ${EndIf}
  ; Das Programm trägt beim Start ein, wo die Datenbank liegt.
  ReadRegStr $DbBisher HKCU "Software\PhonoCrate" "Datenbankordner"
  ${If} $DbBisher == ""
    StrCpy $DbBisher "$APPDATA\PhonoCrate"
  ${EndIf}
  ReadRegStr $DbOrdner HKCU "Software\PhonoCrate" "DatenbankordnerNeu"
  ${If} $DbOrdner == ""
    StrCpy $DbOrdner $DbBisher
  ${EndIf}
  ReadRegStr $Vorhanden HKCU "${DEINSTALLATION}" "DisplayVersion"
  ${If} $Vorhanden != ""
    ${VersionCompare} $Vorhanden "${VERSION}" $0
    ${If} $0 = 1
      StrCpy $R2 $Vorhanden
      MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "$(NEUER)" /SD IDNO IDYES +2
      Abort
    ${EndIf}
  ${EndIf}
  ; Vorgeschlagen wird die Sprache des Programms, beim ersten Mal die von Windows. Ohne Fenster wird nicht gefragt.
  ReadRegStr $0 HKCU "Software\PhonoCrate" "Sprache"
  !insertmacro SPRACHEN SPRACHE_EINSTELLEN
  StrCpy $SpracheBisher $LANGUAGE
  ReadRegStr $0 HKCU "Software\PhonoCrate" "SpracheNeu"
  !insertmacro SPRACHEN SPRACHE_EINSTELLEN
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
  ReadRegStr $0 HKCU "Software\PhonoCrate" "Sprache"
  !insertmacro SPRACHEN SPRACHE_EINSTELLEN
FunctionEnd

; Ein Update bleibt in seinem Ordner.
Function NurNeu
  ${If} $Vorhanden != ""
    Abort
  ${EndIf}
FunctionEnd

; Eine eigene Seite, weil die übliche Ordnerseite den freien Platz abfragt und an einem abgebrochenen Netzlaufwerk hängen bliebe.
Function DatenbankSeite
  !insertmacro MUI_HEADER_TEXT "$(DB_TITEL)" "$(DB_KURZ)"
  nsDialogs::Create 1018
  Pop $0
  nsDialogs::SetRTL $(^RTL)
  ${NSD_CreateLabel} 0 0 100% 24u "$(DB_TEXT)"
  Pop $0
  ${NSD_CreateDirRequest} 0 34u 78% 13u "$DbOrdner"
  Pop $DbFeld
  ${NSD_CreateBrowseButton} 80% 33u 20% 15u "$(^BrowseBtn)"
  Pop $0
  ${NSD_OnClick} $0 DatenbankWaehlen
  ${NSD_CreateLabel} 0 60u 100% 40u "$(DB_HINWEIS)"
  Pop $0
  GetDlgItem $0 $HWNDPARENT 1
  SendMessage $0 ${WM_SETTEXT} 0 "STR:$(^InstallBtn)"
  nsDialogs::Show
FunctionEnd

Function DatenbankWaehlen
  Pop $0
  ${NSD_GetText} $DbFeld $0
  nsDialogs::SelectFolderDialog "$(DB_KURZ)" "$0"
  Pop $0
  ${If} $0 != "error"
    ${NSD_SetText} $DbFeld "$0"
  ${EndIf}
FunctionEnd

Function DatenbankPruefen
  ${NSD_GetText} $DbFeld $DbOrdner
  ${If} $DbOrdner == ""
    StrCpy $DbOrdner "$APPDATA\PhonoCrate"
  ${EndIf}
  StrCpy $0 $DbOrdner 2
  StrCpy $1 $DbOrdner 2 1
  ${If} $0 != "\\"
  ${AndIf} $1 != ":\"
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(DB_UNGUELTIG)"
    Abort
  ${EndIf}
  ${If} $DbOrdner == $DbBisher
    Return
  ${EndIf}
  ; 4 ist ein Netzlaufwerk. Das weiß Windows, ohne das Laufwerk zu fragen.
  StrCpy $2 4
  ${If} $0 != "\\"
    StrCpy $3 $DbOrdner 3
    System::Call 'kernel32::GetDriveTypeW(w r3) i .r2'
  ${EndIf}
  ${If} $2 = 4
    MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "$(DB_NETZ)" IDYES +2
    Abort
  ${EndIf}
FunctionEnd

; Ein Virenscanner prüft das Programm beim ersten Start und hält das Setup so lange an.
; Deshalb verschwindet das Fenster vorher, sonst stünde dort „Keine Rückmeldung“.
Function Starten
  HideWindow
  SetOutPath "$INSTDIR"
  Exec '"$INSTDIR\PhonoCrate.exe"'
FunctionEnd

Function Desktop
  CreateShortcut "$DESKTOP\PhonoCrate.lnk" "$INSTDIR\PhonoCrate.exe"
FunctionEnd

; Wer beim Update keine Verknüpfung hat, wollte wohl keine.
Function DesktopHaken
  ${If} $Vorhanden != ""
  ${AndIfNot} ${FileExists} "$DESKTOP\PhonoCrate.lnk"
    SendMessage $mui.FinishPage.ShowReadme ${BM_SETCHECK} ${BST_UNCHECKED} 0
  ${EndIf}
FunctionEnd

; Fragt, ob das laufende Programm beendet werden soll, und beendet es. $R4 zählt die Versuche:
; erst schließt es sich selbst und räumt dabei auf, erst danach geht es auf Nachfrage mit Zwang.
; Danach steht in $R5, wie viele halbe Sekunden sich das Warten lohnt, 0 heißt: abgebrochen.
!macro WARTEN un
Function ${un}Beenden
  ${If} $R4 = 0
    StrCpy $R4 1
    MessageBox MB_OKCANCEL|MB_ICONQUESTION "$(BEENDEN)" /SD IDCANCEL IDOK +3
    StrCpy $R5 0
    Return
    nsExec::Exec '"$SYSDIR\taskkill.exe" /IM PhonoCrate.exe'
    Pop $R5
    ; Ohne Fenster kann es die Bitte nicht hören, dann lohnt kein langes Warten.
    ${If} $R5 = 0
      StrCpy $R5 40
    ${Else}
      StrCpy $R5 4
    ${EndIf}
  ${ElseIf} $R4 = 1
    StrCpy $R5 20
    MessageBox MB_YESNOCANCEL|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "$(ZWINGEN)" /SD IDCANCEL IDNO fertig IDYES zwingen
    StrCpy $R5 0
    Return
    zwingen:
    StrCpy $R4 2
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM PhonoCrate.exe'
    Pop $R5
    StrCpy $R5 20
    fertig:
  ${Else}
    MessageBox MB_OK|MB_ICONSTOP "$(BLEIBT)" /SD IDOK
    StrCpy $R5 0
  ${EndIf}
FunctionEnd

; Wartet, bis die Programmdatei in $R1 nicht mehr läuft.
Function ${un}Warten
  ${If} $R1 == ""
  ${OrIfNot} ${FileExists} "$R1"
    Return
  ${EndIf}
  StrCpy $R4 0
  ; Ein gerade geschlossenes Programm braucht noch einen Moment.
  StrCpy $R5 6
  nochmal:
  ClearErrors
  FileOpen $0 "$R1" a
  ${IfNot} ${Errors}
    FileClose $0
    Return
  ${EndIf}
  Sleep 500
  IntOp $R5 $R5 - 1
  IntCmp $R5 0 0 0 nochmal
  Call ${un}Beenden
  IntCmp $R5 0 0 0 nochmal
  SetErrorLevel 2
  Abort
FunctionEnd
!macroend
!insertmacro WARTEN ""
!insertmacro WARTEN "un."

Section
  StrCpy $R1 "$INSTDIR\PhonoCrate.exe"
  Call Warten

  ; Das Programm trägt beim Start ein, wo es liegt. Fehlt das, hilft der Autostart.
  ReadRegStr $R3 HKCU "Software\PhonoCrate" "Programm"
  ${If} $R3 == ""
    ReadRegStr $R3 HKCU "${AUTOSTART}" "PhonoCrate"
    ${WordFind} "$R3" '"' "+1" $R3
  ${EndIf}
  ; Bis 0.14 stand der Ort nirgends. Die üblichen Ordner für Programme findet das Setup selbst.
  ${IfNot} ${FileExists} "$R3"
    StrCpy $R3 "$PROGRAMFILES64\PhonoCrate\PhonoCrate.exe"
  ${EndIf}
  ${IfNot} ${FileExists} "$R3"
    StrCpy $R3 "$PROGRAMFILES64\CD-Ripper\PhonoCrate.exe"
  ${EndIf}
  ${IfNot} ${FileExists} "$R3"
  ${OrIf} $R3 == "$INSTDIR\PhonoCrate.exe"
    StrCpy $R3 ""
  ${EndIf}
  ${If} $R3 != ""
    MessageBox MB_YESNO|MB_ICONQUESTION "$(ABLOESEN)" /SD IDNO IDYES +2
    StrCpy $R3 ""
  ${EndIf}

  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${PAKET}\PhonoCrate.exe"
  File "${PAKET}\*.md"
  File "${PAKET}\*.txt"
  SetOutPath "$INSTDIR\Lizenzen"
  File "${PAKET}\Lizenzen\*.*"
  SetOutPath "$INSTDIR\Datenschutz"
  File "${PAKET}\Datenschutz\*.*"
  SetOutPath "$INSTDIR\Sprachen"
  File "${PAKET}\Sprachen\*.json"
  SetOutPath "$INSTDIR"
  Delete "$INSTDIR\PhonoCrate.alt.exe"
  WriteUninstaller "$INSTDIR\Deinstallieren.exe"
  CreateShortcut "$SMPROGRAMS\PhonoCrate.lnk" "$INSTDIR\PhonoCrate.exe"

  WriteRegStr HKCU "${DEINSTALLATION}" "DisplayName" "PhonoCrate"
  WriteRegStr HKCU "${DEINSTALLATION}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${DEINSTALLATION}" "Publisher" "SPoA.app"
  WriteRegStr HKCU "${DEINSTALLATION}" "DisplayIcon" "$INSTDIR\PhonoCrate.exe"
  WriteRegStr HKCU "${DEINSTALLATION}" "URLInfoAbout" "https://github.com/spoa-app/phonocrate"
  WriteRegStr HKCU "${DEINSTALLATION}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${DEINSTALLATION}" "UninstallString" '"$INSTDIR\Deinstallieren.exe"'
  WriteRegStr HKCU "${DEINSTALLATION}" "QuietUninstallString" '"$INSTDIR\Deinstallieren.exe" /S'
  WriteRegDWORD HKCU "${DEINSTALLATION}" "NoModify" 1
  WriteRegDWORD HKCU "${DEINSTALLATION}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${DEINSTALLATION}" "EstimatedSize" $0

  ${If} $R3 != ""
    StrCpy $R4 0
    abloesen:
    ExecWait '"$INSTDIR\PhonoCrate.exe" --uebernehmen "$R3"' $0
    ${If} $0 = 3
      StrCpy $R1 $R3
      Call Beenden
      ${If} $R5 > 0
        ; Das Programm beendet sich spätestens nach zehn Sekunden.
        IntOp $R5 $R5 * 300
        Sleep $R5
        Goto abloesen
      ${EndIf}
    ${EndIf}
  ${EndIf}
  WriteRegStr HKCU "Software\PhonoCrate" "Programm" "$INSTDIR\PhonoCrate.exe"
  ; Den Umzug macht das Programm bei seinem nächsten Start.
  ${If} $DbOrdner != $DbBisher
    WriteRegStr HKCU "Software\PhonoCrate" "DatenbankordnerNeu" "$DbOrdner"
  ${Else}
    DeleteRegValue HKCU "Software\PhonoCrate" "DatenbankordnerNeu"
  ${EndIf}
  ; Auch die Sprache übernimmt das Programm bei seinem nächsten Start in seine Einstellungen.
  ${If} $LANGUAGE != $SpracheBisher
    !insertmacro SPRACHEN SPRACHE_KUERZEL
    WriteRegStr HKCU "Software\PhonoCrate" "SpracheNeu" "$0"
  ${Else}
    DeleteRegValue HKCU "Software\PhonoCrate" "SpracheNeu"
  ${EndIf}
SectionEnd

Section Uninstall
  StrCpy $R1 "$INSTDIR\PhonoCrate.exe"
  Call un.Warten
  ; Nur was das Setup und das eingebaute Update hier ablegen. Einstellungen neben dem Programm bleiben.
  Delete "$INSTDIR\PhonoCrate.exe"
  Delete "$INSTDIR\PhonoCrate.alt.exe"
  Delete "$INSTDIR\PhonoCrate.neu.exe"
  Delete "$INSTDIR\phonocrate-update.tmp"
  Delete "$INSTDIR\Anleitung*.md"
  Delete "$INSTDIR\Changelog.md"
  Delete "$INSTDIR\LICENSE.txt"
  RMDir /r "$INSTDIR\Lizenzen"
  RMDir /r "$INSTDIR\Datenschutz"
  RMDir /r "$INSTDIR\Sprachen"
  Delete "$INSTDIR\Deinstallieren.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\PhonoCrate.lnk"
  Delete "$DESKTOP\PhonoCrate.lnk"
  ReadRegStr $0 HKCU "${AUTOSTART}" "PhonoCrate"
  ${If} $0 != ""
    ${WordFind} "$0" '"' "+1" $0
    ${If} $0 == "$INSTDIR\PhonoCrate.exe"
      DeleteRegValue HKCU "${AUTOSTART}" "PhonoCrate"
    ${EndIf}
  ${EndIf}
  ; Das Kontextmenü trägt das Programm selbst ein, siehe ExplorerMenu.cs.
  DeleteRegKey HKCU "Software\Classes\Directory\shell\PhonoCrate"
  !macro KONTEXTMENUE_WEG ENDUNG
    DeleteRegKey HKCU "Software\Classes\SystemFileAssociations\${ENDUNG}\shell\PhonoCrate"
  !macroend
  !insertmacro KONTEXTMENUE_WEG ".flac"
  !insertmacro KONTEXTMENUE_WEG ".mp3"
  !insertmacro KONTEXTMENUE_WEG ".m4a"
  !insertmacro KONTEXTMENUE_WEG ".m4b"
  !insertmacro KONTEXTMENUE_WEG ".ogg"
  !insertmacro KONTEXTMENUE_WEG ".opus"
  !insertmacro KONTEXTMENUE_WEG ".wma"
  !insertmacro KONTEXTMENUE_WEG ".wav"
  !insertmacro KONTEXTMENUE_WEG ".aif"
  !insertmacro KONTEXTMENUE_WEG ".aiff"
  !insertmacro KONTEXTMENUE_WEG ".ape"
  !insertmacro KONTEXTMENUE_WEG ".wv"
  DeleteRegKey HKCU "${DEINSTALLATION}"
  DeleteRegKey HKCU "Software\PhonoCrate"
SectionEnd
