; Maltesisch bringt NSIS nicht mit. Enthalten sind die Texte der Seiten, die PhonoCrate.nsi zeigt.
!insertmacro LANGFILE "Maltese" "Maltese" "Malti" "Malti"

!ifdef MUI_WELCOMEPAGE
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TITLE "Merħba fl-installazzjoni ta' $(^NameDA)"
  ${LangFileString} MUI_TEXT_WELCOME_INFO_TEXT "L-installatur jiggwidak fl-installazzjoni ta' $(^NameDA).$\r$\n$\r$\n$_CLICK"
!endif

!ifdef MUI_LICENSEPAGE
  ${LangFileString} MUI_TEXT_LICENSE_TITLE "Ftehim tal-liċenzja"
  ${LangFileString} MUI_TEXT_LICENSE_SUBTITLE "Aqra t-termini tal-liċenzja qabel ma tinstalla $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM "Jekk taċċetta t-termini tal-ftehim, ikklikkja Naqbel biex tkompli. Trid taċċetta l-ftehim biex tinstalla $(^NameDA)."
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_CHECKBOX "Jekk taċċetta t-termini tal-ftehim, immarka l-kaxxa hawn taħt. Trid taċċetta l-ftehim biex tinstalla $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_BOTTOM_RADIOBUTTONS "Jekk taċċetta t-termini tal-ftehim, agħżel l-ewwel għażla hawn taħt. Trid taċċetta l-ftehim biex tinstalla $(^NameDA). $_CLICK"
  ${LangFileString} MUI_INNERTEXT_LICENSE_TOP "Agħfas Page Down biex tara l-bqija tat-test."
!endif

!ifdef MUI_DIRECTORYPAGE
  ${LangFileString} MUI_TEXT_DIRECTORY_TITLE "Agħżel il-post tal-installazzjoni"
  ${LangFileString} MUI_TEXT_DIRECTORY_SUBTITLE "Agħżel il-folder fejn trid tinstalla $(^NameDA)."
!endif

!ifdef MUI_INSTFILESPAGE
  ${LangFileString} MUI_TEXT_INSTALLING_TITLE "Qed jiġi installat"
  ${LangFileString} MUI_TEXT_INSTALLING_SUBTITLE "Stenna waqt li $(^NameDA) qed jiġi installat."
  ${LangFileString} MUI_TEXT_FINISH_TITLE "L-installazzjoni lesta"
  ${LangFileString} MUI_TEXT_FINISH_SUBTITLE "L-installazzjoni tlestiet b'suċċess."
  ${LangFileString} MUI_TEXT_ABORT_TITLE "L-installazzjoni twaqqfet"
  ${LangFileString} MUI_TEXT_ABORT_SUBTITLE "L-installazzjoni ma tlestietx b'suċċess."
!endif

!ifdef MUI_UNINSTFILESPAGE
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_TITLE "Qed jitneħħa"
  ${LangFileString} MUI_UNTEXT_UNINSTALLING_SUBTITLE "Stenna waqt li $(^NameDA) qed jitneħħa."
  ${LangFileString} MUI_UNTEXT_FINISH_TITLE "It-tneħħija lesta"
  ${LangFileString} MUI_UNTEXT_FINISH_SUBTITLE "It-tneħħija tlestiet b'suċċess."
  ${LangFileString} MUI_UNTEXT_ABORT_TITLE "It-tneħħija twaqqfet"
  ${LangFileString} MUI_UNTEXT_ABORT_SUBTITLE "It-tneħħija ma tlestietx b'suċċess."
!endif

!ifdef MUI_FINISHPAGE
  ${LangFileString} MUI_TEXT_FINISH_INFO_TITLE "L-installazzjoni ta' $(^NameDA) lesta"
  ${LangFileString} MUI_TEXT_FINISH_INFO_TEXT "$(^NameDA) ġie installat fuq il-kompjuter tiegħek.$\r$\n$\r$\nIkklikkja Lest biex tagħlaq l-installatur."
  ${LangFileString} MUI_TEXT_FINISH_INFO_REBOOT "Il-kompjuter irid jerġa' jinbeda biex titlesta l-installazzjoni ta' $(^NameDA). Trid terġa' tibdieh issa?"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTNOW "Erġa' ibda issa"
  ${LangFileString} MUI_TEXT_FINISH_REBOOTLATER "Nerġa' nibdieh jien aktar tard"
  ${LangFileString} MUI_TEXT_FINISH_RUN "&Ibda $(^NameDA)"
  ${LangFileString} MUI_TEXT_FINISH_SHOWREADME "&Uri l-manwal"
  ${LangFileString} MUI_BUTTONTEXT_FINISH "&Lest"
!endif

!ifdef MUI_UNCONFIRMPAGE
  ${LangFileString} MUI_UNTEXT_CONFIRM_TITLE "Neħħi $(^NameDA)"
  ${LangFileString} MUI_UNTEXT_CONFIRM_SUBTITLE "Neħħi $(^NameDA) mill-kompjuter tiegħek."
!endif

!ifdef MUI_ABORTWARNING
  ${LangFileString} MUI_TEXT_ABORTWARNING "Żgur li trid toħroġ mill-installazzjoni ta' $(^Name)?"
!endif
