; Rätoromanisch bringt NSIS nicht mit. Enthalten sind die Texte der Seiten, die PhonoCrate.nsi zeigt.
!insertmacro LANGFILE "Romansh" "Romansh" "Rumantsch" "Rumantsch"

!ifdef MUI_WELCOMEPAGE
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TITLE "Bainvegni a l'installaziun da $(^NameDA)"
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TEXT "Quest assistent ta maina tras l'installaziun da $(^NameDA).$\r$\n$\r$\n$_CLICK"
!endif

!ifdef MUI_LICENSEPAGE
  ${LangFileString} MUI_TEXT_LICENSE_TITLE "Cunvegna da licenza"
  ${LangFileString} MUI_TEXT_LICENSE_SUBTITLE "Legia las cundiziuns avant che installar $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM "Sche ti es d'accord, clicca sin Acceptar. Ti stos acceptar la cunvegna per installar $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_CHECKBOX "Sche ti es d'accord, marca la chaschetta qua sut. Ti stos acceptar la cunvegna per installar $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_RADIOBUTTONS "Sche ti es d'accord, tscherna l'emprima opziun qua sut. Ti stos acceptar la cunvegna per installar $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_TOP "Smatga Page Down per leger il rest dal text."
!endif

!ifdef MUI_DIRECTORYPAGE
  ${LangFileString} MUI_TEXT_DIRECTORY_TITLE "Tscherner l'ordinatur da destinaziun"
  ${LangFileString} MUI_TEXT_DIRECTORY_SUBTITLE "Tscherna l'ordinatur, en il qual $(^NameDA) duai vegnir installà."
!endif

!ifdef MUI_INSTFILESPAGE
  ${LangFileString} MUI_TEXT_INSTALLING_TITLE "Vegn installà"
  ${LangFileString} MUI_TEXT_INSTALLING_SUBTITLE "Spetga per plaschair fin che $(^NameDA) è installà."
  ${LangFileString} MUI_TEXT_FINISH_TITLE "Installaziun finida"
  ${LangFileString} MUI_TEXT_FINISH_SUBTITLE "L'installaziun è reussida."
  ${LangFileString} MUI_TEXT_ABORT_TITLE "Installaziun interrutta"
  ${LangFileString} MUI_TEXT_ABORT_SUBTITLE "L'installaziun n'è betg vegnida terminada."
!endif

!ifdef MUI_UNINSTFILESPAGE
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_TITLE "Vegn disinstallà"
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_SUBTITLE "Spetga per plaschair fin che $(^NameDA) è allontanà."
  ${LangFileString} MUI_UNTEXT_FINISH_TITLE "Disinstallaziun finida"
  ${LangFileString} MUI_UNTEXT_FINISH_SUBTITLE "La disinstallaziun è reussida."
  ${LangFileString} MUI_UNTEXT_ABORT_TITLE "Disinstallaziun interrutta"
  ${LangFileString} MUI_UNTEXT_ABORT_SUBTITLE "La disinstallaziun n'è betg vegnida terminada."
!endif

!ifdef MUI_FINISHPAGE
  ${LangFileString} MUI_TEXT_FINISH_INFO_TITLE "$(^NameDA) è installà"
  ${LangFileString} MUI_TEXT_FINISH_INFO_TEXT "$(^NameDA) è vegnì installà sin tes computer.$\r$\n$\r$\nClicca sin Finir per serrar il setup."
  ${LangFileString} MUI_TEXT_FINISH_INFO_REBOOT "Per terminar l'installaziun da $(^NameDA) sto il computer partir da nov. Far quai ussa?"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTNOW "Starter ussa da nov"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTLATER "Starter pli tard sez da nov"
  ${LangFileString} MUI_TEXT_FINISH_RUN "&Starter $(^NameDA)"
  ${LangFileString} MUI_TEXT_FINISH_SHOWREADME "&Mussar l'instrucziun"
  ${LangFileString} MUI_BUTTONTEXT_FINISH "&Finir"
!endif

!ifdef MUI_UNCONFIRMPAGE
  ${LangFileString} MUI_UNTEXT_CONFIRM_TITLE "Disinstallar $(^NameDA)"
  ${LangFileString} MUI_UNTEXT_CONFIRM_SUBTITLE "Allontanar $(^NameDA) da tes computer."
!endif

!ifdef MUI_ABORTWARNING
  ${LangFileString} MUI_TEXT_ABORTWARNING "Vuls ti propi interrumper l'installaziun da $(^Name)?"
!endif
