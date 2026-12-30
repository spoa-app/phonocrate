; Philippinisch bringt NSIS nicht mit. Enthalten sind die Texte der Seiten, die PhonoCrate.nsi zeigt.
!insertmacro LANGFILE "Filipino" "Filipino" "Filipino" "Filipino"

!ifdef MUI_WELCOMEPAGE
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TITLE "Maligayang pagdating sa Setup ng $(^NameDA)"
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TEXT "Gagabayan ka ng setup sa pag-install ng $(^NameDA).$\r$\n$\r$\n$_CLICK"
!endif

!ifdef MUI_LICENSEPAGE
  ${LangFileString} MUI_TEXT_LICENSE_TITLE "Kasunduan sa Lisensya"
  ${LangFileString} MUI_TEXT_LICENSE_SUBTITLE "Basahin ang mga tuntunin ng lisensya bago i-install ang $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM "Kung tinatanggap mo ang mga tuntunin, i-click ang Sumasang-ayon ako para magpatuloy. Kailangan mong tanggapin ang kasunduan para ma-install ang $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_CHECKBOX "Kung tinatanggap mo ang mga tuntunin, i-check ang kahon sa ibaba. Kailangan mong tanggapin ang kasunduan para ma-install ang $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_RADIOBUTTONS "Kung tinatanggap mo ang mga tuntunin, piliin ang unang opsyon sa ibaba. Kailangan mong tanggapin ang kasunduan para ma-install ang $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_TOP "Pindutin ang Page Down para makita ang natitirang teksto."
!endif

!ifdef MUI_DIRECTORYPAGE
  ${LangFileString} MUI_TEXT_DIRECTORY_TITLE "Piliin ang lugar ng pag-install"
  ${LangFileString} MUI_TEXT_DIRECTORY_SUBTITLE "Piliin ang folder kung saan ii-install ang $(^NameDA)."
!endif

!ifdef MUI_INSTFILESPAGE
  ${LangFileString} MUI_TEXT_INSTALLING_TITLE "Ini-install"
  ${LangFileString} MUI_TEXT_INSTALLING_SUBTITLE "Maghintay habang ini-install ang $(^NameDA)."
  ${LangFileString} MUI_TEXT_FINISH_TITLE "Tapos na ang pag-install"
  ${LangFileString} MUI_TEXT_FINISH_SUBTITLE "Matagumpay na natapos ang setup."
  ${LangFileString} MUI_TEXT_ABORT_TITLE "Inihinto ang pag-install"
  ${LangFileString} MUI_TEXT_ABORT_SUBTITLE "Hindi matagumpay na natapos ang setup."
!endif

!ifdef MUI_UNINSTFILESPAGE
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_TITLE "Ina-uninstall"
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_SUBTITLE "Maghintay habang ina-uninstall ang $(^NameDA)."
  ${LangFileString} MUI_UNTEXT_FINISH_TITLE "Tapos na ang pag-uninstall"
  ${LangFileString} MUI_UNTEXT_FINISH_SUBTITLE "Matagumpay na natapos ang pag-uninstall."
  ${LangFileString} MUI_UNTEXT_ABORT_TITLE "Inihinto ang pag-uninstall"
  ${LangFileString} MUI_UNTEXT_ABORT_SUBTITLE "Hindi matagumpay na natapos ang pag-uninstall."
!endif

!ifdef MUI_FINISHPAGE
  ${LangFileString} MUI_TEXT_FINISH_INFO_TITLE "Tapos na ang Setup ng $(^NameDA)"
  ${LangFileString} MUI_TEXT_FINISH_INFO_TEXT "Na-install na ang $(^NameDA) sa computer mo.$\r$\n$\r$\nI-click ang Tapos para isara ang Setup."
  ${LangFileString} MUI_TEXT_FINISH_INFO_REBOOT "Kailangang i-restart ang computer mo para matapos ang pag-install ng $(^NameDA). Mag-restart ngayon?"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTNOW "Mag-restart ngayon"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTLATER "Ako mismo ang magre-restart mamaya"
  ${LangFileString} MUI_TEXT_FINISH_RUN "&Patakbuhin ang $(^NameDA)"
  ${LangFileString} MUI_TEXT_FINISH_SHOWREADME "&Ipakita ang Readme"
  ${LangFileString} MUI_BUTTONTEXT_FINISH "&Tapos"
!endif

!ifdef MUI_UNCONFIRMPAGE
  ${LangFileString} MUI_UNTEXT_CONFIRM_TITLE "I-uninstall ang $(^NameDA)"
  ${LangFileString} MUI_UNTEXT_CONFIRM_SUBTITLE "Alisin ang $(^NameDA) sa computer mo."
!endif

!ifdef MUI_ABORTWARNING
  ${LangFileString} MUI_TEXT_ABORTWARNING "Sigurado ka bang gusto mong umalis sa Setup ng $(^Name)?"
!endif
