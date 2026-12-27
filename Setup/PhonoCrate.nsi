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
LangString DB_TITEL ${LANG_ENGLISH} "Collection database"
LangString DB_TITEL ${LANG_GERMAN} "Datenbank der Sammlung"
LangString DB_TITEL ${LANG_FRENCH} "Base de données de la collection"
LangString DB_TITEL ${LANG_SPANISHINTERNATIONAL} "Base de datos de la colección"
LangString DB_KURZ ${LANG_ENGLISH} "Where should PhonoCrate keep it?"
LangString DB_KURZ ${LANG_GERMAN} "Wo soll PhonoCrate sie ablegen?"
LangString DB_KURZ ${LANG_FRENCH} "Où PhonoCrate doit-il la conserver ?"
LangString DB_KURZ ${LANG_SPANISHINTERNATIONAL} "¿Dónde debe guardarla PhonoCrate?"
LangString DB_TEXT ${LANG_ENGLISH} "The database is the index of your collection. It contains no music. If in doubt, leave the folder as it is."
LangString DB_TEXT ${LANG_GERMAN} "Die Datenbank ist das Verzeichnis deiner Sammlung, Musik enthält sie nicht. Im Zweifel lass den Ordner einfach so stehen."
LangString DB_TEXT ${LANG_FRENCH} "La base de données est l'index de ta collection, elle ne contient pas de musique. Dans le doute, laisse le dossier tel quel."
LangString DB_TEXT ${LANG_SPANISHINTERNATIONAL} "La base de datos es el índice de tu colección y no contiene música. En caso de duda, deja la carpeta como está."
LangString DB_HINWEIS ${LANG_ENGLISH} "An existing database moves at the next start of PhonoCrate. It is best kept on a disk in this PC, not on a network drive. You can change this later under Settings, Output."
LangString DB_HINWEIS ${LANG_GERMAN} "Eine vorhandene Datenbank zieht beim nächsten Start von PhonoCrate um. Am besten liegt sie auf einer Festplatte in diesem PC, nicht auf einem Netzlaufwerk. Ändern kannst du das später unter Einstellungen, Ausgabe."
LangString DB_HINWEIS ${LANG_FRENCH} "Une base existante est déplacée au prochain démarrage de PhonoCrate. Le mieux est de la garder sur un disque de ce PC, pas sur un lecteur réseau. Tu peux changer cela plus tard dans les réglages."
LangString DB_HINWEIS ${LANG_SPANISHINTERNATIONAL} "Una base de datos existente se traslada en el próximo inicio de PhonoCrate. Lo mejor es tenerla en un disco de este PC, no en una unidad de red. Puedes cambiarlo más tarde en los ajustes."
LangString DB_UNGUELTIG ${LANG_ENGLISH} "Enter a complete folder, for example D:\PhonoCrate."
LangString DB_UNGUELTIG ${LANG_GERMAN} "Gib einen vollständigen Ordner an, zum Beispiel D:\PhonoCrate."
LangString DB_UNGUELTIG ${LANG_FRENCH} "Indique un dossier complet, par exemple D:\PhonoCrate."
LangString DB_UNGUELTIG ${LANG_SPANISHINTERNATIONAL} "Indica una carpeta completa, por ejemplo D:\PhonoCrate."
LangString DB_NETZ ${LANG_ENGLISH} "This is a network drive. If the connection drops, the database can be damaged or PhonoCrate can stall.$\r$\n$\r$\nUse this folder anyway?"
LangString DB_NETZ ${LANG_GERMAN} "Das ist ein Netzlaufwerk. Bricht die Verbindung ab, kann die Datenbank Schaden nehmen oder PhonoCrate stocken.$\r$\n$\r$\nTrotzdem diesen Ordner nehmen?"
LangString DB_NETZ ${LANG_FRENCH} "C'est un lecteur réseau. Si la connexion est interrompue, la base peut être endommagée ou PhonoCrate se bloquer.$\r$\n$\r$\nUtiliser quand même ce dossier ?"
LangString DB_NETZ ${LANG_SPANISHINTERNATIONAL} "Es una unidad de red. Si se corta la conexión, la base de datos puede dañarse o PhonoCrate puede atascarse.$\r$\n$\r$\n¿Usar esta carpeta de todos modos?"
LangString KEIN64 ${LANG_ENGLISH} "PhonoCrate needs 64-bit Windows 10 or 11."
LangString KEIN64 ${LANG_GERMAN} "PhonoCrate braucht Windows 10 oder 11 mit 64 Bit."
LangString KEIN64 ${LANG_FRENCH} "PhonoCrate nécessite Windows 10 ou 11 (64 bits)."
LangString KEIN64 ${LANG_SPANISHINTERNATIONAL} "PhonoCrate necesita Windows 10 u 11 de 64 bits."
LangString BEENDEN ${LANG_ENGLISH} "PhonoCrate is still running. Should Setup close it?$\r$\n$\r$\nIf it is reading a CD or backing up right now, that will be cancelled. In that case click “Cancel” and start Setup again later."
LangString BEENDEN ${LANG_GERMAN} "PhonoCrate läuft noch. Soll das Setup es beenden?$\r$\n$\r$\nLiest es gerade eine CD oder sichert es, wird das abgebrochen. Klick dann auf „Abbrechen“ und starte das Setup später noch einmal."
LangString BEENDEN ${LANG_FRENCH} "PhonoCrate est encore ouvert. Le programme d'installation doit-il le fermer ?$\r$\n$\r$\nS'il lit un CD ou fait une sauvegarde, l'opération sera annulée. Dans ce cas, clique sur « Annuler » et relance l'installation plus tard."
LangString BEENDEN ${LANG_SPANISHINTERNATIONAL} "PhonoCrate sigue abierto. ¿Debe cerrarlo el instalador?$\r$\n$\r$\nSi está leyendo un CD o haciendo una copia, se cancelará. En ese caso, haz clic en «Cancelar» e inicia el instalador más tarde."
LangString ZWINGEN ${LANG_ENGLISH} "PhonoCrate has not closed. Either it is waiting for an answer in its window, or it is hanging.$\r$\n$\r$\nForce it to close? Unfinished files will then be left incomplete.$\r$\n$\r$\n“No” waits a little longer."
LangString ZWINGEN ${LANG_GERMAN} "PhonoCrate hat sich nicht beendet. Entweder wartet es in seinem Fenster auf eine Antwort, oder es hängt.$\r$\n$\r$\nJetzt zwangsweise beenden? Angefangene Dateien bleiben dann unfertig liegen.$\r$\n$\r$\n„Nein“ wartet noch etwas."
LangString ZWINGEN ${LANG_FRENCH} "PhonoCrate ne s'est pas fermé. Soit il attend une réponse dans sa fenêtre, soit il est bloqué.$\r$\n$\r$\nForcer la fermeture ? Les fichiers commencés resteront incomplets.$\r$\n$\r$\n« Non » attend encore un peu."
LangString ZWINGEN ${LANG_SPANISHINTERNATIONAL} "PhonoCrate no se ha cerrado. O bien espera una respuesta en su ventana, o bien está bloqueado.$\r$\n$\r$\n¿Forzar el cierre? Los archivos empezados quedarán incompletos.$\r$\n$\r$\n«No» espera un poco más."
LangString BLEIBT ${LANG_ENGLISH} "PhonoCrate cannot be closed. Restart Windows and then start Setup again.$\r$\n$\r$\n$R1"
LangString BLEIBT ${LANG_GERMAN} "PhonoCrate lässt sich nicht beenden. Starte Windows neu und danach das Setup noch einmal.$\r$\n$\r$\n$R1"
LangString BLEIBT ${LANG_FRENCH} "Impossible de fermer PhonoCrate. Redémarre Windows, puis relance l'installation.$\r$\n$\r$\n$R1"
LangString BLEIBT ${LANG_SPANISHINTERNATIONAL} "No se puede cerrar PhonoCrate. Reinicia Windows y vuelve a iniciar el instalador.$\r$\n$\r$\n$R1"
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
