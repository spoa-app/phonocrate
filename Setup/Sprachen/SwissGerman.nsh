; Schweizerdeutsch bringt NSIS nicht mit. Die Kennung ist die der Mundart (gsw), damit ein Windows für die Schweiz weiter Hochdeutsch vorschlägt. Enthalten sind die Texte der Seiten, die PhonoCrate.nsi zeigt.
!insertmacro LANGFILE "SwissGerman" "SwissGerman" "Schwiizerdütsch" "Schwiizerdütsch"

!ifdef MUI_WELCOMEPAGE
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TITLE "Willkomme bi de Inschtallation vo $(^NameDA)"
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TEXT "De Assischtent füert dich dur d Inschtallation vo $(^NameDA).$\r$\n$\r$\n$_CLICK"
!endif

!ifdef MUI_LICENSEPAGE
  ${LangFileString} MUI_TEXT_LICENSE_TITLE "Lizänzabkomme"
  ${LangFileString} MUI_TEXT_LICENSE_SUBTITLE "Bitte lis d Bedingige, bevor du $(^NameDA) inschtalliersch."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM "Bisch iiverstande, klick uf Iiverstande. Du muesch zuestimme zum $(^NameDA) inschtalliere."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_CHECKBOX "Bisch iiverstande, setz s Hääggli da unde. Du muesch zuestimme zum $(^NameDA) inschtalliere. $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_RADIOBUTTONS "Bisch iiverstande, wähl di erscht Option da unde. Du muesch zuestimme zum $(^NameDA) inschtalliere. $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_TOP "Druck Bild-ab zum de Räscht vom Text läse."
!endif

!ifdef MUI_DIRECTORYPAGE
  ${LangFileString} MUI_TEXT_DIRECTORY_TITLE "Ziilordner wähle"
  ${LangFileString} MUI_TEXT_DIRECTORY_SUBTITLE "Wähl de Ordner, wo $(^NameDA) söll inschtalliert wärde."
!endif

!ifdef MUI_INSTFILESPAGE
  ${LangFileString} MUI_TEXT_INSTALLING_TITLE "Wird inschtalliert"
  ${LangFileString} MUI_TEXT_INSTALLING_SUBTITLE "Bitte wart, bis $(^NameDA) inschtalliert isch."
  ${LangFileString} MUI_TEXT_FINISH_TITLE "Inschtallation fertig"
  ${LangFileString} MUI_TEXT_FINISH_SUBTITLE "D Inschtallation hät klappt."
  ${LangFileString} MUI_TEXT_ABORT_TITLE "Inschtallation abbroche"
  ${LangFileString} MUI_TEXT_ABORT_SUBTITLE "D Inschtallation isch nöd fertig worde."
!endif

!ifdef MUI_UNINSTFILESPAGE
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_TITLE "Wird deinschtalliert"
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_SUBTITLE "Bitte wart, bis $(^NameDA) entfernt isch."
  ${LangFileString} MUI_UNTEXT_FINISH_TITLE "Deinschtallation fertig"
  ${LangFileString} MUI_UNTEXT_FINISH_SUBTITLE "D Deinschtallation hät klappt."
  ${LangFileString} MUI_UNTEXT_ABORT_TITLE "Deinschtallation abbroche"
  ${LangFileString} MUI_UNTEXT_ABORT_SUBTITLE "D Deinschtallation isch nöd fertig worde."
!endif

!ifdef MUI_FINISHPAGE
  ${LangFileString} MUI_TEXT_FINISH_INFO_TITLE "$(^NameDA) isch inschtalliert"
  ${LangFileString} MUI_TEXT_FINISH_INFO_TEXT "$(^NameDA) isch uf dim Computer inschtalliert.$\r$\n$\r$\nKlick uf Fertig zum s Setup zuetue."
  ${LangFileString} MUI_TEXT_FINISH_INFO_REBOOT "Zum d Inschtallation vo $(^NameDA) abschlüsse mues de Computer neu starte. Jetzt neu starte?"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTNOW "Jetzt neu starte"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTLATER "Spöter sälber neu starte"
  ${LangFileString} MUI_TEXT_FINISH_RUN "$(^NameDA) &starte"
  ${LangFileString} MUI_TEXT_FINISH_SHOWREADME "&Aaleitig zeige"
  ${LangFileString} MUI_BUTTONTEXT_FINISH "&Fertig"
!endif

!ifdef MUI_UNCONFIRMPAGE
  ${LangFileString} MUI_UNTEXT_CONFIRM_TITLE "$(^NameDA) deinschtalliere"
  ${LangFileString} MUI_UNTEXT_CONFIRM_SUBTITLE "$(^NameDA) wird vo dim Computer entfernt."
!endif

!ifdef MUI_ABORTWARNING
  ${LangFileString} MUI_TEXT_ABORTWARNING "Wotsch d Inschtallation vo $(^Name) würkli abbräche?"
!endif
