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
; Die erste Sprache gilt, wenn Windows eine andere benutzt.
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "German"
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "SpanishInternational"

LicenseLangString DATENSCHUTZ_TEXT ${LANG_ENGLISH} "${DATENSCHUTZORDNER}/en.txt"
LicenseLangString DATENSCHUTZ_TEXT ${LANG_GERMAN} "${DATENSCHUTZORDNER}/de.txt"
LicenseLangString DATENSCHUTZ_TEXT ${LANG_FRENCH} "${DATENSCHUTZORDNER}/fr.txt"
LicenseLangString DATENSCHUTZ_TEXT ${LANG_SPANISHINTERNATIONAL} "${DATENSCHUTZORDNER}/es.txt"
LangString DATENSCHUTZ ${LANG_ENGLISH} "Privacy"
LangString DATENSCHUTZ ${LANG_GERMAN} "Datenschutz"
LangString DATENSCHUTZ ${LANG_FRENCH} "Protection des données"
LangString DATENSCHUTZ ${LANG_SPANISHINTERNATIONAL} "Protección de datos"
LangString DATENSCHUTZ_KURZ ${LANG_ENGLISH} "Which data PhonoCrate sends, and to whom."
LangString DATENSCHUTZ_KURZ ${LANG_GERMAN} "Welche Daten PhonoCrate wohin überträgt."
LangString DATENSCHUTZ_KURZ ${LANG_FRENCH} "Quelles données PhonoCrate transmet et à qui."
LangString DATENSCHUTZ_KURZ ${LANG_SPANISHINTERNATIONAL} "Qué datos envía PhonoCrate y a quién."
LangString DATENSCHUTZ_ORT ${LANG_ENGLISH} "You can read this text again later in the “Datenschutz” folder of the program."
LangString DATENSCHUTZ_ORT ${LANG_GERMAN} "Du findest diesen Text später im Ordner „Datenschutz“ des Programms."
LangString DATENSCHUTZ_ORT ${LANG_FRENCH} "Tu retrouveras ce texte dans le dossier « Datenschutz » du programme."
LangString DATENSCHUTZ_ORT ${LANG_SPANISHINTERNATIONAL} "Encontrarás este texto más tarde en la carpeta «Datenschutz» del programa."
LangString KEIN64 ${LANG_ENGLISH} "PhonoCrate needs 64-bit Windows 10 or 11."
LangString KEIN64 ${LANG_GERMAN} "PhonoCrate braucht Windows 10 oder 11 mit 64 Bit."
LangString KEIN64 ${LANG_FRENCH} "PhonoCrate nécessite Windows 10 ou 11 (64 bits)."
LangString KEIN64 ${LANG_SPANISHINTERNATIONAL} "PhonoCrate necesita Windows 10 u 11 de 64 bits."
LangString LAEUFT ${LANG_ENGLISH} "PhonoCrate is still running. Close it, then click “Retry”.$\r$\n$\r$\n$R1"
LangString LAEUFT ${LANG_GERMAN} "PhonoCrate läuft noch. Beende es und klick dann auf „Wiederholen“.$\r$\n$\r$\n$R1"
LangString LAEUFT ${LANG_FRENCH} "PhonoCrate est encore ouvert. Ferme-le, puis clique sur « Réessayer ».$\r$\n$\r$\n$R1"
LangString LAEUFT ${LANG_SPANISHINTERNATIONAL} "PhonoCrate sigue abierto. Ciérralo y haz clic en «Reintentar».$\r$\n$\r$\n$R1"
LangString NEUER ${LANG_ENGLISH} "A newer version ($R2) is already installed. Replace it with ${VERSION} anyway?"
LangString NEUER ${LANG_GERMAN} "Es ist schon eine neuere Version installiert ($R2). Trotzdem durch ${VERSION} ersetzen?"
LangString NEUER ${LANG_FRENCH} "Une version plus récente ($R2) est déjà installée. La remplacer quand même par la ${VERSION} ?"
LangString NEUER ${LANG_SPANISHINTERNATIONAL} "Ya hay instalada una versión más reciente ($R2). ¿Sustituirla de todos modos por la ${VERSION}?"
LangString WILLKOMMEN ${LANG_ENGLISH} "This installs PhonoCrate ${VERSION} for your Windows account. Administrator rights are not needed.$\r$\n$\r$\nSettings, collection and music are not touched. This also updates an existing installation."
LangString WILLKOMMEN ${LANG_GERMAN} "Das Setup installiert PhonoCrate ${VERSION} für dein Windows-Konto. Administratorrechte sind nicht nötig.$\r$\n$\r$\nEinstellungen, Sammlung und Musik bleiben unberührt. Eine vorhandene Installation wird aktualisiert."
LangString WILLKOMMEN ${LANG_FRENCH} "Le programme d'installation installe PhonoCrate ${VERSION} pour ton compte Windows. Les droits d'administrateur ne sont pas nécessaires.$\r$\n$\r$\nLes réglages, la collection et la musique restent intacts. Une installation existante est mise à jour."
LangString WILLKOMMEN ${LANG_SPANISHINTERNATIONAL} "El instalador instala PhonoCrate ${VERSION} para tu cuenta de Windows. No hacen falta derechos de administrador.$\r$\n$\r$\nLos ajustes, la colección y la música no se tocan. Una instalación existente se actualiza."
LangString ABLOESEN ${LANG_ENGLISH} "PhonoCrate is also unpacked here without installation:$\r$\n$R3$\r$\n$\r$\nReplace it with the installed version? Shortcuts and autostart are moved over and the old program files are removed. Settings and music stay."
LangString ABLOESEN ${LANG_GERMAN} "Hier liegt PhonoCrate noch ohne Installation:$\r$\n$R3$\r$\n$\r$\nDurch die installierte Fassung ablösen? Verknüpfungen und Autostart ziehen um, die alten Programmdateien werden entfernt. Einstellungen und Musik bleiben."
LangString ABLOESEN ${LANG_FRENCH} "PhonoCrate se trouve aussi ici, sans installation :$\r$\n$R3$\r$\n$\r$\nLe remplacer par la version installée ? Les raccourcis et le démarrage automatique sont repris, les anciens fichiers du programme sont supprimés. Les réglages et la musique restent."
LangString ABLOESEN ${LANG_SPANISHINTERNATIONAL} "PhonoCrate también está aquí sin instalar:$\r$\n$R3$\r$\n$\r$\n¿Sustituirlo por la versión instalada? Los accesos directos y el inicio automático se trasladan y los archivos antiguos del programa se eliminan. Los ajustes y la música se conservan."
LangString DESKTOP ${LANG_ENGLISH} "Create a desktop shortcut"
LangString DESKTOP ${LANG_GERMAN} "Verknüpfung auf dem Desktop anlegen"
LangString DESKTOP ${LANG_FRENCH} "Créer un raccourci sur le bureau"
LangString DESKTOP ${LANG_SPANISHINTERNATIONAL} "Crear un acceso directo en el escritorio"
LangString STARTEN ${LANG_ENGLISH} "Start PhonoCrate"
LangString STARTEN ${LANG_GERMAN} "PhonoCrate starten"
LangString STARTEN ${LANG_FRENCH} "Démarrer PhonoCrate"
LangString STARTEN ${LANG_SPANISHINTERNATIONAL} "Iniciar PhonoCrate"
LangString WEG ${LANG_ENGLISH} "This removes PhonoCrate. Your settings, collection and music stay."
LangString WEG ${LANG_GERMAN} "PhonoCrate wird entfernt. Deine Einstellungen, die Sammlung und die Musik bleiben."
LangString WEG ${LANG_FRENCH} "PhonoCrate va être supprimé. Tes réglages, ta collection et ta musique restent."
LangString WEG ${LANG_SPANISHINTERNATIONAL} "Se eliminará PhonoCrate. Tus ajustes, tu colección y tu música se conservan."

Var Vorhanden ; Version einer früheren Installation

Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "$(KEIN64)" /SD IDOK
    Abort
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
FunctionEnd

; Ein Update bleibt in seinem Ordner.
Function NurNeu
  ${If} $Vorhanden != ""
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

; Wartet, bis die Programmdatei in $R1 nicht mehr läuft.
!macro WARTEN un
Function ${un}Warten
  ${If} $R1 == ""
  ${OrIfNot} ${FileExists} "$R1"
    Return
  ${EndIf}
  StrCpy $1 0
  nochmal:
  ClearErrors
  FileOpen $0 "$R1" a
  ${IfNot} ${Errors}
    FileClose $0
    Return
  ${EndIf}
  ; Ein gerade geschlossenes Programm braucht noch einen Moment.
  IntOp $1 $1 + 1
  Sleep 500
  IntCmp $1 6 0 nochmal 0
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(LAEUFT)" /SD IDCANCEL IDRETRY nochmal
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
    abloesen:
    ExecWait '"$INSTDIR\PhonoCrate.exe" --uebernehmen "$R3"' $0
    ${If} $0 = 3
      StrCpy $R1 $R3
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(LAEUFT)" /SD IDCANCEL IDRETRY abloesen
    ${EndIf}
  ${EndIf}
  WriteRegStr HKCU "Software\PhonoCrate" "Programm" "$INSTDIR\PhonoCrate.exe"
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
  DeleteRegKey HKCU "${DEINSTALLATION}"
  DeleteRegKey HKCU "Software\PhonoCrate"
SectionEnd
