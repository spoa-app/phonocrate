# PhonoCrate 0.58.0

Jissejvja CDs tal-awdjo fuq Windows 10 u 11 (64 bit) bħala FLAC, MP3 jew it-tnejn, bit-tags, il-qxur u l-ismijiet tal-fajls li tagħżel int. It-tab **DVD** jagħmel kopji ta' DVDs.

## Biex tibda

1. Niżżel `PhonoCrate-…-Setup.exe` mill-[paġna tal-verżjonijiet](https://github.com/spoa-app/phonocrate/releases/latest) u ħaddmu. M'hemmx bżonn ta' drittijiet ta' amministratur. Jekk tippreferi ma tinstalla xejn, oħroġ il-fajl ZIP u kklikkja darbtejn fuq `PhonoCrate.exe`.
2. Jekk Windows jgħid “Windows protected your PC”, ikklikkja **More info** u mbagħad **Run anyway**. Il-messaġġ jidher għax il-programm mhux iffirmat. Iċ-checksum (SHA-256) fuq il-paġna tal-verżjonijiet turi jekk it-tniżżil hux ġenwin.
3. Agħżel il-fowlders u l-formati taħt **Issettjar**. Normalment FLAC u MP3 imorru f'`PhonoCrate` fil-fowlder tal-mużika tiegħek.
4. Daħħal CD tal-awdjo.

## Installazzjoni, aġġornament, tneħħija

Is-Setup ipoġġi PhonoCrate f'`%LOCALAPPDATA%\Programs\PhonoCrate` għall-kont tiegħek ta' Windows, b'entrata fil-menu Start u, jekk trid, fuq id-desktop. Ħallih hemm: f'fowlders bħal `C:\Program Files`, l-aġġornament integrat ma jista' jibdel xejn.

- **Aġġornament bl-idejn:** Ħaddem is-Setup tal-verżjoni l-ġdida. Jagħraf l-installazzjoni eżistenti u jibdel il-programm biss. Jekk PhonoCrate ikun għadu miftuħ, joffri li jagħlqu.
- **Jekk s'issa użajt iż-ZIP:** Is-Setup isib dik il-kopja u joffri li jieħu postha. Ix-shortcuts, il-bidu awtomatiku u l-issettjar jgħaddu, il-fajls qodma tal-programm jitneħħew, il-fajls tiegħek fil-fowlder jibqgħu. Jekk tinsab taħt `C:\Program Files`, Windows jitlob darba d-drittijiet ta' amministratur.
- **Tneħħija:** Fl-issettjar ta' Windows taħt Apps. L-issettjar, il-kollezzjoni u l-mużika jibqgħu.

## Lingwa

Il-programm jeżisti fi 48 lingwa: l-24 lingwa uffiċjali tal-UE, kif ukoll ir-Romanx, il-Ġermaniż Żvizzeru, in-Norveġiż, l-Ukren, it-Tork, l-Għarbi, l-Ebrajk, il-Ġappuniż, l-Afrikaans, l-Iżlandiż, il-Lussemburgiż, il-Katalan, il-Welsh, l-Albaniż, is-Serb, il-Maċedonjan, iċ-Ċiniż issimplifikat, il-Korean, il-Ħindi, ir-Russu, il-Persjan, il-Vjetnamiż, l-Indoneżjan u l-Filippin. Bl-Għarbi, bl-Ebrajk u bil-Persjan it-twieqi jmorru mil-lemin għax-xellug. L-installazzjoni tipproponi l-lingwa ta' Windows, u hemmhekk tista' tagħżel oħra. Mingħajr l-installazzjoni, il-programm jimxi ma' Windows; jekk il-lingwa ma teżistix, juża l-Ingliż. Tista' tibdilha taħt Issettjar, Output, fuq nett. Wara, il-programm jerġa' jibda.

Jekk traduzzjoni ma tinstemax sew, tista' ttejjibha int stess: **Iftaħ il-fajls tal-lingwa** ħdejn l-għażla tal-lingwa juri l-fowlder għal dan, b'mudell tat-testi kollha u spjegazzjoni qasira. Hemmhekk tista' żżid ukoll lingwa ġdida. Dan il-manwal jeżisti bil-Malti, bil-Ġermaniż, bl-Ingliż, bil-Franċiż, bl-Ispanjol, bit-Taljan u bil-Portugiż; fil-lingwi l-oħra kollha jinfetaħ dak bl-Ingliż. Issibu fil-fajl ZIP u taħt Issettjar, Għajnuna, **Iftaħ il-manwal**; il-buttuna turih fil-browser. “X'hemm ġdid?” jeżisti bil-Ġermaniż biss. Il-kodiċijiet bħal `{titel}` u l-fowlders “Alte Fassungen” (verżjonijiet qodma) u “PhonoCrate-Protokolle” (reġistri) għandhom l-istess isem f'kull lingwa, biex kollezzjoni tibqa' taqbel wara li tibdel il-lingwa.

## Biex tipprova mingħajr CD

Fil-Command Prompt, fil-fowlder tal-programm:

- `PhonoCrate.exe --demo` jissimula CD magħruf.
- `PhonoCrate.exe --demo-unbekannt` jissimula CD mhux magħruf. Ikteb pereżempju “Die Demoband” bħala artist.

Id-demo jissejvja fajls veri fil-fowlder tas-CDs estratti u juża dejta ivvintata.

## X'jiġri meta ddaħħal CD

- **Jinstab b'ċertezza:** Il-programm iġib id-dejta u l-qoxra, jissejvja kollox u joħroġ is-CD. Imbagħad tista' ddaħħal dak li jmiss. Wara li joħroġ, l-aħħar CD moqri jibqa’ jidher sakemm iddaħħal wieħed ġdid. Hekk tista’ tirranġah mill-ewwel: ibdel l-artist, l-album, in-numru tas-CD jew it-titli, jew fittex fuq l-internet, imbagħad **Ikteb it-tags**. Dan ibiddel it-tags, l-ismijiet tal-fajls u l-folder. Sakemm ikun hemm xi ħaġa mhux issejvjata, is-CD li jmiss jistenna. Biex titfih: Issettjar, **Drajv**.
- **Ma jinstabx, jew mhux b'ċertezza:** Ma jiġi ssejvjat xejn. Il-programm idoqq ħoss. Ikteb l-artist u/jew l-album u agħfas Enter. Jekk jinstab album li jaqbel fin-numru u fit-tul tat-traċċi, il-bqija jsir waħdu. Inkella agħżel l-edizzjoni t-tajba mil-lista u kklikkja **Issejvja**.
- **Barcode minflok isem:** Ikteb in-numru taħt il-barcode fil-kaxxa **Barcode** u agħfas Enter. Jaħdem ukoll scanner tal-idejn li jaġixxi bħal tastiera, anke jekk il-cursor ikun fl-artist jew fl-album. It-tiftix isir f’MusicBrainz. Mhux kull CD għandu l-barcode tiegħu mniżżel hemm; f’dak il-każ fittex bl-isem.
- **Skennja l-barcode:** **Skennja** ħdejn il-kaxxa jiftaħ tieqa b'żewġ modi. **Webcam:** Żomm in-naħa ta' wara tal-kaxxa quddiemha; it-tieqa tingħalaq hekk kif in-numru jingħaraf. **Mowbajl:** Skennja l-kodiċi QR bl-app tal-kamera u ħu ritratt tal-barcode fil-paġna li tinfetaħ. It-tieqa tibqa' miftuħa għas-CDs li jmiss. M'għandek tinstalla xejn, iżda l-PC u l-mowbajl iridu jkunu fl-istess Wi-Fi. Jekk isaqsi l-firewall tal-Windows, ippermetti n-netwerks privati. L-istampi jiġu eżaminati biss fuq il-PC tiegħek u ma jiġux issejvjati.
- **Discogs bħala t-tieni sors:** Jekk MusicBrainz ma jsib xejn ċert għal barcode jew isem, il-programm jistaqsi lil Discogs. Għandek bżonn kont b'xejn hemmhekk u ċavetta tiegħek: **Issettjar > Dejta > Ġib iċ-ċavetta**, ikklikkja “Generate new token” f'Discogs u waħħalha. M'għandekx għalfejn toħloq applikazzjoni. Mingħajr ċavetta jew mingħajr il-marka fil-kaxxa Discogs jibqa' mitfi. Minn hemm jiġi biss it-tagħrif tal-album, mhux il-qxur. Link fuq il-lista tat-traċċi juri meta t-tagħrif ikun minn Discogs.
- **Ma jinstab imkien:** Ikteb it-titli bl-idejn u kklikkja **Issejvja**. Jekk MusicBrainz għadu ma jafx is-CD, tidher **Żid f'MusicBrainz**: jinfetaħ il-browser bid-dettalji mimlija, tiċċekkjahom u tibgħathom hemm int stess b'kont b'xejn. CDs oriġinali mixtrija biss, l-ebda CD maħruq id-dar u l-ebda kopja, u dettalji mill-qoxra jew mis-CD biss. L-ewwel ara jekk l-album diġà hemmx. Jekk MusicBrainz ma jirrispondix, it-tieqa toffri **Erġa' ċċekkja**. Hekk kif tibdel xi ħaġa, ir-ringiela **Edizzjoni** tisparixxi. **Erġa' uri r-riżultati** iġġibha lura, u dak li ktibt ikun hemm bħala **Id-dettalji tiegħi**. Jekk il-qoxra tkun nieqsa, **Fittex qoxra** tiftaħ Cover Art Archive u Google Images bid-dettalji tiegħek. Jew kaxkar stampa mill-browser jew mill-Explorer fuq il-post tal-qoxra, **Ctrl+V** jaħdem ukoll. **Aqta'** tagħmilha kwadru mingħajr bordura; fil-kollezzjoni ssibha fil-qoxra l-kbira u taħt **Editja**.
- **Żbalji fil-qari:** Is-CD jibqa' fid-drajv, u t-traċċa kkonċernata tkun immarkata fil-lista tat-traċċi u fir-reġistru. L-album imbagħad jidher fil-lista **X'jitlesta**. Jekk id-drajv jeħel fuq traċċa għal ħames minuti b'kollox, ikompli bit-traċċa li jmiss. **Oħroġ is-CD** jaħdem ukoll waqt il-qari u jikkanċellah.
- **Protezzjoni kontra l-ikkupjar:** Mis-sena 2000 kien hemm CDs b'werrej ħażin apposta. Il-programm jgħid bihom u ma jaqrahomx. Jekk CD jew DVD ma tistax tinqara, tinfetaħ tieqa bir-raġuni u l-buttuna **Oħroġ is-CD**. Ma twaqqaf xejn u ma teħux it-tastiera minn programmi oħra. Titfiha fis-settings, fit-tab tad-drive.
- **Traċki moħbija:** Xi CDs għandhom qabel l-ewwel kanzunetta mużika li l-ebda plejer ma juri. Il-programm ifittixha u jissejvjaha bħala traċka 0. Mhux kull drajv jista’ jaqra dan il-post. Jekk tneħħi l-għażla tat-traċka, wara ma tgħoddx bħala nieqsa.
- **CDs qodma b’pre-emphasis:** Xi CDs, l-aktar mis-snin tmenin, għandhom it-trebble imsaħħaħ, li l-plejers tas-CD biss ibaxxu lura. Il-programm jagħraf dan u jikkoreġih waqt l-issejvjar. It-tqabbil isir qabel, bid-data mhux mibdula.
- **Vidjos mużikali:** Xi CDs tal-mużika fihom ukoll vidjos. Il-programm jissejvjahom ħdejn il-mużika, bħala l-oriġinal, bħala MP4 jew it-tnejn. Qabel tista’ tbiddel l-isem, u fil-kollezzjoni tista’ tara l-vidjo. Tagħżel dan fis-settings, fit-tab tal-output. MP4 jeħtieġ ffmpeg.

Taħt Issettjar, Drajv, tista' titfi l-issejvjar awtomatiku. Hemm tista' tagħżel ukoll li CDs mhux magħrufa jiġu ssejvjati mingħajr mistoqsija, biex tittaggjahom aktar tard.

Meta ddaħħal diska, it-tieqa prinċipali taqleb għat-tab **CD** jew **DVD**, sakemm fl-oħra ma jkun hemm xejn għaddej jew mhux issejvjat. Dan u l-aħħar żewġ punti titfihom ukoll taħt Issettjar, Drajv.

## Ħafna CDs wara xulxin: modalità ta' sensiela

Immarka **Modalità ta' sensiela** fuq fit-tieqa prinċipali. Il-programm imbagħad jaqra kull CD mingħajr ma jistaqsi u joħorġu, anke jekk xi ħaġa mhix ċara. Meta tixgħelha, it-trej jinfetaħ jekk ma jkunx hemm CD fid-drajv. Tibqa' mixgħula sakemm titfiha.

Is-CDs mhux ċari jinġabru fil-lista **X'jitlesta**. Il-buttuna tidher hekk kif ikun hemm xi ħaġa fiha:

- **Neqsin l-artist u t-titlu:** Il-mużika diġà hija ssejvjata, għalissa taħt “Artist mhux magħruf”. Ikklikkja **Żid id-dejta**, fittex l-album u kklikkja **Ikteb it-tags**. Il-fajls u l-fowlders imbagħad jieħdu l-ismijiet it-tajba. M'għandekx bżonn is-CD.
- **Traċċi mhux żguri:** Naddaf is-CD u erġa' daħħlu. Il-programm jagħrfu u jerġa' jaqra dawn it-traċċi biss.

L-albums lesti jisparixxu waħedhom. Il-lista taħdem ukoll mingħajr il-modalità ta' sensiela u tinsab f'`nacharbeiten.json` ħdejn l-issettjar.

Jekk il-programm ma jistax jikteb, pereżempju għax id-diska mimlija, is-CD jibqa' fid-drajv u s-sensiela tieqaf.

## Kollezzjoni

L-artisti qegħdin fuq ix-xellug bl-albums tagħhom ħdejhom, u l-album magħżul bil-qoxra u t-traċċi tiegħu fuq il-lemin, jew taħt fi twieqi dojoq. Jekk tagħżel aktar minn album wieħed, fuq il-lemin jidhru t-traċċi tal-albums kollha magħżula, wieħed taħt l-ieħor. Il-buttuni t'isfel jgħoddu għall-albums magħżula jew, jekk tagħżel traċċi fuq il-lemin, għal dawk biss. Dak kollu li jikkonċerna l-kollezzjoni kollha qiegħed taħt **Aktar azzjonijiet**: Importa mużika antika, Ittrasferixxi għall-plejer, Qabbel id-doppji, Żid il-qxur neqsin, Esporta l-lista. Fuq il-lista tagħżel l-ordni: **Skont l-artist**, **Skont it-titlu tal-album** jew **Skont is-sena**.

Ikklikkja artist fuq ix-xellug biex tara l-albums tiegħu biss, jew **L-artisti kollha** biex terġa’ tara kollox. Fuq il-lista tista’ taqleb għal **Kompożituri**, pereżempju għall-mużika klassika. Il-programm jiftakar dan għal kull qasam. L-albums mingħajru jinsabu taħt **Mingħajr kompożitur**; daħħlu hemm b’**Editja**, anke għal diversi albums f’daqqa. Biex tara l-albums biss, agħżel **Albums** minflok **Artisti u albums** fuq il-lemin. Il-kollezzjoni terġa’ tinfetaħ hekk id-darba li jmiss.

Il-kollezzjoni hija tieqa għaliha, b'postha fit-taskbar. Jekk tagħlaq it-tieqa prinċipali, il-kollezzjoni tibqa' miftuħa u l-mużika tkompli. **Uri t-tieqa prinċipali**, fost l-azzjonijiet l-oħra, iġġibha lura, u l-istess meta ddaħħal CD jew DVD. Il-programm jintemm meta ż-żewġ twieqi jkunu magħluqa. Tibdel dan fis-settings, l-ewwel tab, b'**Kollezzjoni f'tieqa għaliha**. B'**Iftaħ il-kollezzjoni fil-bidu** tkun hemm mill-ewwel. Is-**settings** tiftaħhom hawn bir-rota fuq fil-lemin, bħal fit-tieqa prinċipali.

Il-buttuna **Kollezzjoni** turi s-CDs kollha fil-fowlder tal-kollezzjoni. It-tfittxija ssib ukoll partijiet minn kliem fit-titlu, l-artist, l-album, il-ġeneru u s-sena. Aktar kliem idejqu t-tfittxija, l-aċċenti ma jgħoddux. Tista' wkoll tillimita s-snin u taqleb bejn **Albums** u **Traċċi waħidhom**. Il-lista **Is-CDs kollha** taħt it-tfittxija turi x'hemm nieqes u f'kemm CDs. Agħżel waħda biex tara dawk biss, u b'**Agħżel kollox** u **Editja** tibdilhom f'daqqa:

- **Bla qoxra:** M'hemmx stampa la fil-fowlder u lanqas fil-mużika.
- **Mhux kompluti:** Hemm fajls tal-mużika neqsin.
- **Doppji:** L-istess CD jew l-istess album jinsab aktar minn darba. Int tiddeċiedi x'jiġri minnhom, ara hawn taħt.
- **Bla sena**, **Bla ġeneru:** Din l-informazzjoni hija nieqsa mill-album.
- **Bla dejta:** L-artist u t-titli għadhom neqsin.
- **Qari mhux żgur:** Mill-inqas traċċa waħda ma setgħetx tinqara b'mod affidabbli jew hija differenti mill-kopji magħrufa kollha.
- **B'telf:** Dawn l-albums jeżistu biss bħala MP3 jew f'format simili.
- **Kwalità baxxa:** Mill-inqas traċċa waħda hija kkompressata tant li tinstema'.

Kull album u kull traċċa juru l-kwalità tagħhom, minn **oriġinal ikkonfermat** (oħrajn qraw l-istess data mill-istess CD) sa **baxxa**, u bejniethom **mingħajr telf**, **tajba ħafna** u **tajba**, flimkien mal-format u r-rata tal-bits. Għaddi l-maws fuq album biex taraha għal kull traċċa. Il-programm jaqra d-dettalji tekniċi tal-fajl: ma jistax jgħid jekk fajl FLAC kienx qabel MP3. L-oriġini hija żgura biss għall-oriġinal ikkonfermat.

It-tieqa tista' tibqa' miftuħa waqt l-estrazzjoni. Turi biss CDs li dan il-programm issejvja jew importa, għax jagħrafhom mill-`cd-info.json`.

Kollox jinsab f'database SQLite, `sammlung.db`, ħdejn l-issettjar. Fowlder ieħor tagħżlu fis-Setup jew taħt Issettjar, Output; database eżistenti tiċċaqlaq ukoll. Uża diska f'dan il-PC, mhux drajv tan-netwerk: jekk taqa' l-konnessjoni, id-database tista' ssirilha ħsara. Tista' tiftaħha bi programmi bħal DB Browser for SQLite, imma tibdilhiex: dak li jgħodd huma l-fajls `cd-info.json` fil-fowlders tal-albums. Jekk tħassar id-database, il-programm jerġa' jibniha meta jinfetaħ li jmiss.

Jekk il-fowlder tal-kollezzjoni ma jistax jintlaħaq, pereżempju għax in-NAS mitfi, il-kollezzjoni turi l-aħħar stat magħruf.

**Esporta l-lista** jissejvja l-kollezzjoni kollha jew ir-riżultat tat-tiftixa bħala PDF biex tistampa u tibgħat, jew bħala tabella (CSV) għal Excel. Tagħżel jekk ikunx fiha l-albums biss jew it-traċċi kollha wkoll, u jekk tiġix indikata l-kwalità. Il-fowlders jidhru biss jekk timmarka l-kaxxa: jikxfu fejn tinsab il-mużika tiegħek, għalhekk ħallihom barra jekk tgħaddi l-lista lil ħaddieħor.

**Fittex qoxra:** Jekk il-qoxra tkun nieqsa, ħdejn l-album magħżul jidhru **Fittex qoxra** u **Agħżel stampa mill-PC**. It-tiftix juri qxur mill-Internet għall-artist u l-album, anke ta' edizzjonijiet differenti. Jekk ma jsib xejn, qassar it-titlu. L-istampa magħżula tmur fil-fowlder u fil-fajls tal-mużika, il-bqija jibqa' kif inhu. Jekk l-ebda waħda ma tkun tajba, **Fittex stampi fuq Google** jiftaħ il-browser tiegħek bl-artist u l-album. Hemm ikklikkja bil-lemin fuq l-istampa, agħżel “Ikkopja l-istampa” u kklikkja fil-programm fuq **Waħħal stampa** jew agħfas Ctrl+V. Tista' wkoll tkaxkar l-istampa mill-browser, jew fajl ta' stampa, fit-tieqa. Stampi mill-web jistgħu jkunu protetti bid-drittijiet tal-awtur.

**Għaqqad il-kitbiet:** Jekk artist, album jew titlu jidher fil-kollezzjoni b'kitbiet differenti, bħal “AC-DC” u “ACDC”, il-buttuna **Kitbiet tal-isem** fuq il-lista turi n-numru ta' suġġerimenti. Hemm tara l-kitbiet bil-qoxra u n-numru ta' albums. Klikk waħda tistabbilixxi dik it-tajba, jew tikteb oħra, pereżempju “AC/DC”. F'każ ta' dubju jgħodd dak li hemm fuq il-qoxra. **Fittex fuq l-internet** jistaqsi lil MusicBrainz u Wikidata. Imbagħad il-programm jgħaqqad l-albums kollha fl-isfond, u l-kitba tgħodd ukoll għal CDs ġodda u mużika meħuda. Taħt **Stabbiliti** tibdilha jew tħassarha u treġġa' lura l-bidliet. Kemm-il darba l-programm ifittex differenzi ġodda tissettjah taħt Issettjar, Dejta, f'**Iċċekkja l-kitbiet**, anke “Qatt”. Waħdu jibdel biss dak li stabbilixxejt int. Il-fajls u l-fowlders iżommu isimhom, sakemm ma timmarkax **Semmi mill-ġdid il-fajls u l-fowlders skont il-mudell**. Jiġu ċċekkjati wkoll żbalji tat-tajpjar bħal “Alanis Morrisette” u l-kompożitur. Fit-tieqa ewlenija u waqt l-editjar, il-programm diġà jistaqsi taħt il-qasam tal-artist, pereżempju: Ridt tgħid “Alanis Morissette”? Għal dan jibgħat l-isem lil MusicBrainz, jekk ikun mixgħul. Ma jinbidel xejn jekk ma tikklikkjax int. Jekk tibdel l-artist tal-album, it-traċċi bl-istess isem jinbidlu miegħu.

**Kumpilazzjonijiet:** Skont is-sors, albums ta’ diversi artisti jkollhom “Various”, “VA”, “Diverse” jew xi ħaġa simili. Meta tirrippja, timporta u teditja, il-programm dejjem ibiddilha għal “Various Artists”, fit-tags, fl-isem tal-folder u fil-kollezzjoni. L-artisti tat-tracks individwali jibqgħu. Fis-settings, fit-tab tad-data tat-titli, tista’ titfi **Isem wieħed għall-kumpilazzjonijiet** jew tikteb isem ieħor. Il-programm ma jibdilx waħdu l-albums li diġà qegħdin fil-kollezzjoni, jipproponihom taħt **Kitbiet tal-isem**.

**Fowlder:** Mal-album magħżul jidher il-fowlder fejn jinsabu l-fajls. Klikk tiftħu.

**L-albums b'diversi CDs** jidhru fil-lista bħala album wieħed, bis-CDs separati fuq il-lemin. Jekk il-fajls għandhom ismijiet differenti mill-issettjar, buttuna ħdejn l-album tibdilhom, wara previżjoni. Għall-kollezzjoni kollha uża **Qabbel in-numri** taħt **Aktar azzjonijiet**. Il-bdil isir fl-isfond, u tista' tkompli tisma' l-mużika u taqra CDs. Tista' twaqqfu: l-albums lesti jibqgħu hekk, l-oħrajn ma jinbidlux. Jekk id-drajv jisparixxi f'nofs ix-xogħol, il-programm iġib lura l-album li kien beda meta jerġa' jinfetaħ. Il-playlists jimxu miegħu.

**CDs maqsuma:** jekk it-traċċi ta' CD qegħdin fil-kollezzjoni bħala żewġ albums, pereżempju 1 sa 14 u 15 sa 17, **Għaqqad** jerġa' jagħmilhom wieħed. Jekk is-CDs ta' album għandhom titli ftit differenti, **Għaqqad it-titli tal-album** iġibhom l-istess.

**Qoxra kbira:** klikk fuq il-qoxra turiha kbira, b'link biex tfittex l-album fuq l-internet. Għal traċċi waħidhom, **Fittex qoxra** jgħodd għal kanzunetta waħda.

**Żid il-qxur neqsin:** Il-qoxra tiġi ssejvjata f'kull fowlder ta' album bħala `cover.jpg` u `folder.jpg`, għax il-plejers ifittxu ismijiet differenti. Il-buttuna żżid il-fajls neqsin fl-albums qodma u ma tibdilx dawk li hemm. L-ismijiet tagħżilhom taħt Issettjar, Qxur. Jekk stampa mniżżla tkun akbar minn 600 KB, il-programm jieħu waħdu l-verżjoni iżgħar.

**CDs doppji:** Jekk iddaħħal CD li diġà huwa ssejvjat kompletament, tisma' ħoss ta' twissija u l-programm jgħidlek fejn jinsab. Ma jerġax jinqara. Jekk trid taqrah xorta waħda, agħżel “Ikteb fuqu” għal “Jekk il-fajl diġà jeżisti” fl-issettjar.

## Tqabbil tad-doppji

**Qabbel id-doppji** fit-tieqa **Kollezzjoni** juri ħdejn xulxin CDs, albums u kanzunetti ssejvjati aktar minn darba, bil-fowlder, id-daqs, il-format u l-kwalità. Fejn hemm differenza ċara, tidher rakkomandazzjoni. Xejn mhu magħżul: int tiddeċiedi għal kull verżjoni jekk tibqax, tiċċaqlaqx jew titħassarx. Verżjoni waħda dejjem tibqa' fil-kollezzjoni, u l-programm l-ewwel jiċċekkja li tabilħaqq qiegħda hemm.

- **Mexxi:** Il-verżjoni tmur f'fowlder li tagħżel int barra mill-kollezzjoni.
- **Tħassir:** Il-fajls imorru fir-Recycle Bin. Fuq USB sticks jintilfu għal dejjem. Fuq drives tan-netwerk jistgħu jintilfu għal dejjem, sakemm in-NAS ma jkollux Recycle Bin tiegħu.

**Verżjonijiet:** Jekk album ikun issejvjat aktar minn darba, **Qabbel il-verżjonijiet** ħdejh jiftaħ il-verżjonijiet tiegħu biss. **Aċċetta r-rakkomandazzjoni** iżomm il-verżjoni rakkomandata u jimmarka l-oħrajn biex jiġu rranġati: imorru fir-Recycle Bin, jew jitmexxew fejn ma jkunx hemm. **Irranġa** biss iwettaq dan, wara li jistaqsik. Taħt hemm it-traċċi tal-verżjonijiet ħdejn xulxin, kif jinsabu tassew fil-fowlders, bit-tul u l-kwalità. Id-differenzi u t-traċċi neqsin huma b'tipa grassa. Fil-lista tad-doppji kollha, turihom **Qabbel it-traċċi**. Dak li jaqbel l-aħjar huwa aħdar ċar u għandu marka.

Kanzunetta li tinsab f'album u f'best-of ma tgħoddx bħala doppja. Biex tara wkoll kanzunetti bħal dawn, immarka **Uri wkoll kanzunetti li jinsabu f'aktar minn album wieħed, pereżempju f'best-of**. Jekk tħassar waħda, dak l-album ma jibqax komplut; il-programm iwissik. Dak li sar jinkiteb taħt `PhonoCrate-Protokolle`.

## Mużika klassika, mużika tal-films u awdjokotba

Il-programm iqassam l-albums fl-oqsma **Mużika**, **Klassika**, **Mużika tal-films**, **Awdjokotba**, **Ħsejjes tan-natura** u **Ħsejjes u effetti**. Jimxi mal-ġeneru, għas-CDs anke ma' MusicBrainz, u jgħodd il-fajls M4B bħala awdjokotba. Kollox jibqa' f'kollezzjoni waħda, fejn tista' turi qasam wieħed biss. Jekk il-programm jiżbalja, ibdel il-**Qasam** fit-tieqa ewlenija jew taħt **Editja**, anke għal diversi albums f'daqqa. Jekk tagħżel il-qasam int stess, il-programm jimla wkoll il-ġeneru li jaqbel, pereżempju “Awdjoktieb”. Jiġi l-ewwel, il-ġeneri eżistenti jibqgħu warajh, mifrudin b'punt u virgola, u valuri bla sens bħal “misc” jitneħħew. Jekk terġa' tibdel il-qasam, jisparixxi. Taħt Issettjar, **Oqsma**, tagħżel għal kull qasam liema ġeneru hu u jekk jimtliex. Jekk il-programm jagħraf il-qasam waħdu u l-ġeneru mis-sors ma jaqbilx, dak xieraq jiġi l-ewwel: għal soundtrack, “Classical” isir “Mużika tal-films; Classical”.

**Ġeneri bħala tikketti:** Fit-tieqa prinċipali u taħt **Editja** kull ġeneru jidher bħala tikketta. Ikteb wieħed u agħfas Enter biex iżżidu, il-✕ tneħħih, u taħt hemm l-aktar ġeneri komuni fil-kollezzjoni tiegħek biex tikklikkja. L-ewwel wieħed huwa l-ġeneru prinċipali u huwa kkulurit; klikk fuq ieħor tpoġġih l-ewwel. Fil-kollezzjoni, klikk fuq ġeneru ħdejn il-qoxra turi l-albums kollha b’dak il-ġeneru.

**Oqsma tiegħek:** Taħt Issettjar, **Oqsma**, toħloq tiegħek, pereżempju għall-kanzunetti tat-tfal. Tista' tibdel l-isem, tordna u titfi l-oqsma kollha ħlief Mużika, u tneħħi dawk tiegħek. Bil-**Kliem ewlieni** l-programm jikklassifika waħdu: jgħoddu fil-ġeneru u bħala kliem sħiħ fit-titlu tal-album. Ġeneru magħruf jiġi qabel it-titlu, għalhekk soundtrack ta' “Star Trek” jibqa' mużika tal-films. Dak li tissettja bl-idejn jibqa' dejjem. Jekk tneħħi qasam, il-programm jistaqsi f'liema qasam ieħor għandhom imorru l-albums tiegħu. Il-fajls jibqgħu fejn huma.

**Fowlders separati:** Mill-bidu l-oqsma kollha jużaw l-istess fowlders. Taħt Issettjar, **Oqsma**, tagħti lil kull qasam tiegħu, pereżempju `Klassika/{komponist}/{album}`. Ikun ġewwa l-kollezzjoni. Dan jgħodd għal albums ġodda. Dawk eżistenti jiċċaqalqu meta tagħżilhom u ssejvjahom taħt **Editja**; l-ewwel tara previżjoni.

**L-awdjokotba** jiġu importati bħall-mużika antika. Il-fajls M4B jibqgħu kif inhuma u jżommu l-kapitli. Jekk in-numri tat-traċċi jkunu neqsin, tgħodd l-ordni tal-ismijiet tal-fajls. Playlists mimlija skont regoli jinkludu awdjokotba biss jekk tikteb il-ġeneru tagħhom. Fil-qasam **Moqri minn** hemm il-qarrejja, mifrudin b'virgola. Jidher biss għall-awdjokotba, fit-tieqa prinċipali, taħt **Editja** u fil-kollezzjoni, u t-tfittxija ssibhom. L-artist jibqa' l-awtur. Jinżamm f'qasam għalih fil-fajl (`NARRATOR`) u, jekk ikun vojt, fil-qasam tal-kompożitur, għax xi plejers tal-awdjokotba jħarsu hemm biss. Jekk in-narratur ikun nieqes f'albums tal-kollezzjoni, tgħin **Fittex in-narraturi**, ħdejn l-album jew taħt **Aktar azzjonijiet** għal kollha. Agħżel suġġeriment mill-internet jew aqra l-isem minn fuq il-qoxra l-kbira. Ma jinżamm xejn qabel il-previżjoni.

## Kif teditja t-tags u l-qxur

Agħżel album fil-**Kollezzjoni**, jew diversi b'Ctrl u Shift, u kklikkja **Editja**. Dan jaħdem ukoll bi traċċi waħidhom jekk taqleb fuq għal **Traċċi waħidhom**.

**Agħraf mill-ħoss:** Jekk it-titli huma nieqsa jew ħżiena, ikklikkja **Agħraf mill-ħoss** fit-tieqa **Editja**. Il-programm jisma’ l-ewwel żewġ minuti ta’ kull titlu u jistaqsi lis-servizz AcoustID. Tara s-suġġerimenti kollha, dawk ċerti huma diġà mmarkati, u tagħżel x’jiġi applikat. Jekk diversi titli jinsabu flimkien fuq album, jissuġġerixxi wkoll l-album. Bħal dejjem, xejn ma jiġi ssejvjat qabel id-dehra minn qabel. AcoustID jitlob ċavetta personali b’xejn minn kull utent, u l-programm jitlobha l-ewwel darba. Is-servizz normalment ma jafx mużika li rrekordjajt int.

**Annulla l-bidla:** Wara bidla tidher il-buttuna **Annulla l-bidla** isfel. Din iġġib lura t-tags, l-ismijiet tal-fajls, il-folders u l-qxur tal-albums kollha ta’ dik il-bidla, anke jekk kienu ħafna. Dan jaħdem għall-aħħar bidla u sakemm il-programm ikun miftuħ.

**Mingħajr ma tgħaddi mill-kollezzjoni:** Kaxkar folder ta’ album jew il-fajls tiegħu mill-Explorer fuq it-tieqa prinċipali jew fuq il-kollezzjoni. Dan jaħdem ukoll b’albums li għadhom fil-folder tas-CDs ikkupjati. Il-folder irid ikollu l-fajl `cd-info.json`. Jekk il-folder ikun x’imkien ieħor, pereżempju fuq stick, jinbidlu biss it-tags u l-ismijiet tal-fajls, u l-folder iżomm ismu.

- **Oqsma komuni:** L-artist, l-album, is-sena u l-ġeneru jgħoddu għall-albums magħżula kollha. Fejn huma differenti, il-qasam juri “‹żomm›” u kull album iżomm il-valur tiegħu. “‹battal›” ineħħi s-sena jew il-ġeneru. Il-lista fiha l-valuri li diġà jintużaw.
- **Traċċi:** Fil-lista tibdel in-numri, it-titli u l-artisti waħda waħda. **Imla** jpoġġi artist wieħed għat-traċċi kollha fil-lista. Jekk tibdel l-artist tal-album, it-traċċi bl-istess artist jinbidlu wkoll, il-mistednin jibqgħu.
- **Biex tgħaqqad diversi CDs:** Agħżilhom, agħtihom kollha l-istess isem tal-album u mmarka **Innumera s-CDs f'din l-ordni**. Tgħodd l-ordni fil-lista.
- **Qoxra:** Stampa magħżula tieħu post il-qoxra tal-albums magħżula kollha. Għal album wieħed, il-programm jista' jfittex fuq l-Internet.
- **Tibdil tal-ismijiet:** Il-fajls u l-fowlders jieħdu ismijiet skont il-mudell tiegħek. Mingħajr il-marka jinbidlu t-tags biss. Jekk għandek l-istess CD darbtejn, it-tieni wieħed jieħu fowlder tiegħu li jispiċċa b'“(2)”.

**Previżjoni** turi kull bidla bil-valur il-qadim u l-ġdid, u l-ismijiet qodma u ġodda tal-fajls. **Issejvja** biss jiktibhom. Wara, tabella tal-bidliet tinsab fil-kollezzjoni taħt `PhonoCrate-Protokolle`.

L-album, is-sena, il-ġeneru, il-kompożitur, il-qasam u l-qoxra dejjem jgħoddu għal album sħiħ, mhux għal traċċi waħidhom. Il-programm iħalli tags oħra kif inhuma, bħall-kumment. Għal dawk hemm Mp3tag.

## Tisma' l-mużika

Fil-**Kollezzjoni** agħżel albums jew traċċi u kklikkja fuq **Daqq**. Taħdem ukoll klikk doppja. Klikk doppja fuq traċċa ddoqq l-album minn hemm, u t-traċċa li tkun qed tindaqq tkun immarkata. L-istrixxa t'isfel turi x'qed jindaqq, b'pawża, li jmiss, każwali, irrepeti u volum.

- **Kju:** tiftaħha l-buttuna bil-linji fl-istrixxa. Iġbed fiha albums jew traċċi bil-maws u ibdel l-ordni hemm, jew uża l-buttuni u t-tasta Alt mal-vleġeġ.
- **Taħlit bejn it-traċċi:** issettja sa 12-il sekonda fil-kju. Meta jkun mitfi, it-traċċi jindaqqu wara xulxin bla waqfa, kif jixraq għal albums live u mużika klassika.
- **Wiri tal-mużika:** Fuq il-bar fil-kollezzjoni, b'żewġ labar bħal fuq tape deck, bi vireg skont it-toni jew bħala forma tal-mewġa. Aħdar huwa normali, oranġjo għoli, aħmar qrib il-limitu. Klikk fuq it-titlu jagħlqu.
- **Ekwalizzatur:** Ukoll fuq il-bar, fil-bidu magħluq u mitfi. Għaxar slajders minn 31 Hz sa 16 kHz, mudelli lesti bħal **Għolli l-baxx** jew **Klassika** u tiegħek. Klikk doppja ġġib slajder għal żero. B'**Skont il-qasam** il-mudell jinbidel waħdu, pereżempju għall-awdjokotba. Ibiddel biss dak li tisma', qatt il-fajls, u jbaxxi l-volum biex xejn ma jitgħawweġ. Fl-ekwalizzatur tagħżel 5, 10, 15 jew 31 medda u tista’ ddaħħal tiegħek taħt **Frekwenzi**.
- **Fil-ġenb minflok isfel:** Taħt Issettjar, **Dehra**, tpoġġi l-wirja u l-equalizer fuq ix-xellug jew il-lemin, kull wieħed għalih. Jekk it-tieqa tkun dejqa wisq, jibqgħu isfel.
- **Agħmel il-wisa’:** Klikk fuq l-intestatura titwi l-artisti, l-albums, il-qoxra jew it-traċċi fi strixxa dejqa, il-klikk li jmiss iġibhom lura. **Kompatt** iħalli biss l-albums u t-traċċi, **Uri kollox** iġib kollox lura.
- **Ara inqas:** Fis-settings taħt **Dehra**, neħħi l-marka minn dak kollu li m’għandekx bżonn fit-twieqi, jew ikklikkja **L-essenzjali biss**. Il-funzjonijiet jibqgħu, jisparixxi biss dak li jintwera. It-twissijiet u l-iżbalji tarahom dejjem.
- **X'jiġi wara:** fil-kollezzjoni u fil-kju, it-traċċa li qed tindaqq hija ħadra u għandha ▶. Dik li jmiss hija safra ċara (+1), ta' warajha safra aktar skura (+2), u t-tielet waħda oranġjo ċar (+3). Anke l-Auto-DJ jagħżel it-tlieta li jmiss minn qabel, hekk kif ikun jaf it-tempo tagħhom. Jekk iċċaqlaq xi ħaġa, l-ordni tinbidel mill-ewwel.
- **Auto-DJ:** il-buttuna bil-headphones fil-barra tixgħelu. Jagħżel mill-kju t-traċċa li t-tempo tagħha jaqbel l-aktar, jaġġusta t-tempo sa 8% mingħajr ma jbiddel it-ton, u jħallat it-tnejn mar-ritmu. Wara, it-traċċa terġa' lura għat-tempo tagħha. Dak li ċċaqlaq int jibqa' f'postu. Jekk l-ebda tempo ma jaqbel jew ma jkunx hemm ritmu ċar, isir taħlit sempliċi bejn it-traċċi. L-ewwel darba jsib it-tempo fl-isfond, u dan jieħu ftit sekondi għal kull traċċa. Ma jbiddilx il-fajls tal-mużika tiegħek, iżda biss l-ordni tal-kju.
- **Żewġ decks:** il-buttuna biż-żewġ diski fil-barra tiftaħhom, biex tħallat int stess. Kaxkar traċċi mill-kollezzjoni jew mill-kju fuq deck A u deck B. Meta traċċa titgħabba l-ewwel darba, il-programm isib it-tempo, ir-ritmu u l-forma tal-mewġa. Fuq, iż-żewġ forom jimxu waħda fuq l-oħra: il-blu huwa l-bass, il-griż il-bqija, linji sħaħ juru l-bidu ta' kull miżura, sinjali qosra t-taħbitiet l-oħra. **Fit-tempo** jieħu t-tempo u r-ritmu mid-deck l-ieħor, l-għoli tal-ħoss ma jinbidilx. Bl-idejn tista' tbiddel it-tempo sa 16 %, klikk doppja fuq il-kontroll treġġgħu lura. Bil-kontroll tat-tranżizzjoni taqleb bejn id-decks, **Għaddi għall-ieħor** jagħmilha fi 8 sekondi. Id-decks u l-plejer normali qatt ma jdoqqu flimkien. Jekk tagħlaq it-tieqa, il-mużika tieqaf. M'hemmx smigħ minn qabel bil-headphones.
- **Mingħajr il-modalità DJ:** jekk ma tridx tara la Auto-DJ u lanqas decks, neħħi l-marka minn **Uri l-modalità DJ** fl-issettjar, taħt **Dehra**.
- **L-istess volum għat-traċċi kollha:** il-programm ikejjel kull traċċa l-ewwel darba li tismagħha u jżomm ir-riżultat ħdejn is-settings. Ma jibdilx il-fajls tal-mużika. Album li jindaqq bl-ordni jżomm il-partijiet baxxi u għoljin tiegħu.
- **Formati:** il-programm idoqq waħdu FLAC, MP3, OGG, Opus, WAV u AIFF. Għal M4A, M4B, WMA u oħrajn jeħtieġ ffmpeg.

Jekk id-drive tan-network jaqta' għal ftit, it-traċċa li tkun għaddejja normalment tkompli, għax tkun diġà fil-memorja.

## Playlists

Fit-tieqa **Kollezzjoni**, **Playlists** jiftaħ il-listi tiegħek. Hemm żewġ tipi:

- **Bl-idejn:** agħżel albums jew traċċi u kklikkja fuq **Żid ma' playlist**. Ibdel l-ordni b'**Mexxi 'l fuq** u **Mexxi 'l isfel**.
- **Imla skont ir-regoli:** indika ġeneru, snin jew kliem, pereżempju rock mill-1980 sal-1989. Il-lista mbagħad ikun fiha t-traċċi kollha li jaqblu u żżid il-ġodda waħedha.

Kull lista hija fajl M3U8 fil-fowlder `Playlists` tal-kollezzjoni. VLC u plejers oħra jiftħuh. **Daqq** idoqqha f'PhonoCrate u **Iftaħ f’player ieħor** jiftaħha fil-programm predefinit ta' Windows. Jekk tibdel l-isem tat-traċċi jew tibdilhom b'verżjoni aħjar, il-programm jaġġorna l-listi.

**Ittrasferixxi għall-plejer** jieħu l-listi miegħu u jpoġġihom fuq il-plejer bħala `.m3u`, għax Bluesound isemmi dan it-tip biss. Imbagħad ħalli l-plejer jerġa' jindiċja. Dan għadu ma ġiex ippruvat fuq Bluesound Vault.

## Estratti f'A, miġbura f'B

Taħt Issettjar, Output, hemm żewġ fowlders: **Issejvja s-CDs estratti fi** u **Fowlder tal-kollezzjoni**. Jekk it-tieni wieħed ikun vojt, it-tnejn huma l-istess fowlder. Hekk tista' testratta malajr fuq id-diska lokali u żżomm il-kollezzjoni fuq in-NAS.

Jekk il-fowlders ikunu differenti, fit-tieqa **Kollezzjoni** tidher buttuna biex **iżżid is-CDs estratti** hekk kif ikun hemm xi ħaġa tistenna. Turi previżjoni u tikkopja s-CDs fil-kollezzjoni b'verifika, checksums u reġistru. Il-fajls lokali jibqgħu sakemm tħassarhom int. Il-programm iwissik fiż-żewġ każi dwar CDs li diġà għandek. L-ebda wieħed mill-fowlders ma jista' jkun ġewwa l-ieħor.

“Agħmel backup tal-kollezzjoni” u “Ittrasferixxi għall-plejer” dejjem jitilqu mill-kollezzjoni.

## Kopji ta' DVDs

It-tab **DVD** jibdel DVDs tal-films f'fajls MP4 u DVDs tad-dejta f'fajls ISO. Meta ddaħħal DVD, il-programm jaqleb hemm u jibda jekk “DVDs ġodda jiġu ssejvjati minnufih” ikun mixgħul. Il-fowlder, il-formati u l-kwalità jinsabu hemm taħt **Issettjar**.

- Il-programm jagħraf DVDs protetti mill-ikkupjar u javżak. Ma jissejvjahomx, lanqas bħala ISO jew folder, għax ikollu jevita l-protezzjoni.
- Qabel tissejvja, tagħżel bil-kaxxi liema titli jsiru MP4 jew MKV, u jekk trid tagħtihom ismijiet tiegħek. It-titli l-qosra għall-ewwel ma jkunux magħżula. L-ISO u l-fowlder dejjem ikun fihom id-DVD sħiħa. Is-sejvjar awtomatiku juża l-għażla tal-bidu.
- **Aqra d-DVD** jerġa’ jibda bid-DVD li hemm ġewwa, **Oħroġ is-CD** jiftaħ it-trej.
- Jekk id-drajv ma jirrispondix waqt il-qari, tista’ f’kull ħin tagħżel **Ikkanċella** jew **Oħroġ is-CD**. Jekk għal 60 sekonda ma jasal xejn mid-diska, il-programm jieqaf waħdu u jgħid ir-raġuni. Il-ħin tbiddlu fis-settings tad-DVDs, fil-parti avvanzata.
- Jekk il-folder diġà jeżisti jew id-DVD diġà ssejvjat, jiddeċiedi s-setting. B’**Staqsi** il-programm jistenna r-risposta tiegħek. Is-settings tad-DVD tasal għalihom ukoll mir-rota.
- Waqt li jinqara CD jew meta l-modalità ta' sensiela tkun mixgħula, l-għarfien tad-DVDs jieqaf. Bil-maqlub, is-CDs jistennew waqt li jiġi ssejvjat DVD.
- Għal MP4 hemm żewġ żidiet, it-tnejn tista' titfihom fis-settings tad-DVDs. **Moviment lixx** jagħmel minn kunċerti u rekordings tat-TV 50 minflok 25 stampa fis-sekonda, il-films taċ-ċinema jibqgħu kif inhuma. **Żomm ukoll il-ħoss oriġinali** iżid ħdejn it-traċċa sterjo l-ħoss tad-DVD mingħajr telf, anke surround. Din it-tieni traċċa tagħżilha fil-plejer.
- Għal MP4 hemm bżonn ta' ffmpeg, ara aktar 'l isfel.

## Aġġornamenti

Taħt Issettjar, **Aġġornamenti**, tara jekk hemmx verżjoni ġdida u x'jinbidel. Il-buttuna tal-aġġornament tniżżilha minn GitHub, tivverifika ċ-checksum u tibdel `PhonoCrate.exe`. L-issettjar u l-kollezzjoni jibqgħu. Il-programm jiċċekkja fil-bidu u mbagħad kull sitt sigħat. Sakemm ikun hemm verżjoni ġdida, ir-rota u t-tab **Aġġornamenti** ikunu kkuluriti. Ma jinstalla xejn waħdu. Il-programm jaħdem darba biss: jekk terġa' tiftħu, it-tieqa miftuħa tiġi quddiem. Wara aġġornament, **Erġa' ibda issa** jidher fuq fit-tieqa prinċipali. Jekk xi ħaġa tkun għadha għaddejja, il-programm jistenna sakemm tispiċċa.

Jekk verżjoni ġdida ma tibdiex, dik ta' qabel tinsab ħdejha bħala `PhonoCrate.alt.exe`.

## Qabel “CD-Ripper”

Sal-verżjoni 0.12.0 il-programm kien jismu CD-Ripper. Jekk il-fajl tal-programm għadu jismu `CD-Ripper.exe`, isir `PhonoCrate.exe` meta jinfetaħ li jmiss. Il-bidu awtomatiku u x-shortcuts fuq id-desktop, fil-menu Start u fit-taskbar jiġu adattati. Erġa' oħloq shortcuts li jinsabu xi mkien ieħor.

Mill-verżjoni 0.15.0 il-fowlders ukoll jisimhom PhonoCrate. Meta jinfetaħ l-ewwel darba, `%APPDATA%\CdRipper` u `%LOCALAPPDATA%\CdRipper` jingħataw l-isem il-ġdid, u l-issettjar jimxi magħhom. Fowlder `CD-Ripper` fil-fowlder tal-mużika tiegħek jibqa' u jibqa' jintuża. Jekk wieħed minnhom ikun qed jintuża, jibqa' u l-bidu li jmiss jerġa' jipprova. Fil-kollezzjoni, `CD-Ripper-Protokolle` isir `PhonoCrate-Protokolle`. Il-backups iżommu l-fajl tagħhom `cd-ripper-sicherung.json`. Il-fowlders l-oħra kollha li għażilt int jibqgħu kif inhuma.

## ffmpeg

Il-programm bla ħlas ffmpeg jikkonverti formati qodma tal-mużika u films fuq DVD. M'hemmx bżonnu biex testratta CDs. Mhuwiex parti mill-pakkett:

- Jekk diġà hemm ffmpeg xieraq fuq il-PC, il-programm isibu u jużah. Ifittex ħdejn `PhonoCrate.exe`, fil-path ta' Windows, f'winget, Chocolatey u Scoop u fil-fowlders tal-programmi. Verżjonijiet imnaqqsa mingħajr il-formati meħtieġa jiġu injorati.
- Inkella klikk waħda tniżżlu (39 MB, ftit aktar minn 100 MB wara li jinħareġ): fejn ikun nieqes, jew taħt Issettjar, **Aġġornamenti**. Is-sors huwa l-pakkett [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) bil-verżjoni għal Windows ta' [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). Iċ-checksum u l-bidu jiġu vverifikati qabel ma jieħu post verżjoni eqdem. Wara jinsab f'`%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- Taħt **Aġġornamenti** tara l-verżjoni, fejn jinsab u jekk hemmx verżjoni aktar ġdida ta' ffmpeg imniżżel. Il-programm ma jibdilx ffmpeg installat xi mkien ieħor.

## Importa mużika antika

Iġib fil-kollezzjoni tiegħek mużika minn fowlders qodma, pereżempju minn Bluesound Vault jew minn diska tal-backup.

1. Iftaħ il-**Kollezzjoni** u kklikkja **Aktar azzjonijiet**, **Importa mużika antika**.
2. Bħala destinazzjoni agħti l-fowlder tal-kollezzjoni l-ġdida, pereżempju `\\NAS\Mużika\Kollezzjoni`. Ma jistax ikun l-istess bħal fowlder qadim. Il-programm jiftakru.
3. Żid fowlder qadim wieħed jew aktar, anke paths tan-network, u kklikkja **Oħloq previżjoni**. Dan il-pass jaqra biss.
4. Għaddi mill-previżjoni. Il-marka tiddeċiedi x'jiddaħħal. Poġġi l-maws fuq album biex tara l-ismijiet qodma u ġodda tal-fajls.
5. Ikklikkja **Ikkopja**.

Xi tfisser il-previżjoni:

- **Lest:** Id-dettalji kollha hemm. L-album jiġi kkupjat, jingħata isem ġdid u jiġi ttaggjat. Jekk jonqos xi ħaġa, il-programm ifittixha fuq l-Internet. Id-dettalji li diġà hemm jibqgħu.
- **Doppju:** L-album diġà jinsab fil-kollezzjoni, jew f'verżjoni aħjar f'wieħed mill-fowlders qodma. FLAC jiġi qabel MP3, komplut qabel mhux komplut. La jiġi kkupjat u lanqas jitħassar. Jekk MP3 ikun mixgħul fl-issettjar, verżjonijiet MP3 li diġà hemm jiddaħħlu flimkien ma' FLAC.
- **Verżjoni aħjar:** L-album diġà jeżisti, imma hawn jinstema' aħjar. Il-previżjoni turi l-kwalità taż-żewġ verżjonijiet u rakkomandazzjoni, u l-kaxxa hija mmarkata. L-ikkopjar jibdel biss it-traċċi aħjar; it-tags, l-ismijiet tal-fajls u l-qoxra tal-kollezzjoni jibqgħu. Il-fajls ta' qabel imorru fil-folder `PhonoCrate-Ersetzt` tal-kollezzjoni, skont id-data. Tista' tbattlu b'idejk.
- **Mhux ċar:** L-artist, l-album jew it-titli neqsin u ma nstabux. Jekk timmarkah xorta waħda, l-album jiddaħħal u jidher fil-lista **X'jitlesta**.

Il-buttuna **CDs estratti** żżid il-fowlder li fih jestratta l-programm. Jekk tibdel il-fowlder tal-kollezzjoni, agħti hawn dak ta' qabel bħala fowlder qadim. Iċ-checksums u r-reġistri tas-CDs estratti tiegħek jiġu magħhom.

Il-fowlders il-qodma jibqgħu kif inhuma sakemm ma tixgħelx **Ħassar is-sors wara l-ikkupjar**. Kull kopja terġa' tinqara u titqabbel mal-oriġinal. X'mar fejn jiġi rreġistrat fil-kollezzjoni taħt `PhonoCrate-Protokolle`. Jekk tikkanċella, l-albums lesti jibqgħu, u dawra ġdida tkompli bil-bqija.

**Ħassar is-sors wara l-ikkupjar** inaddaf il-fowlders il-qodma wara l-ikkupjar. Il-kaxxa tkun dejjem mingħajr tikka fil-bidu. Il-programm iqabbel il-mużika ta' kull fajl mal-kopja darb'oħra permezz taċ-checksum, isemmi l-għadd, id-daqs u l-fowlders, u jistaqsik. Fajls ikkonvertiti u dak kollu li ma jistax jitqabbel b'ċertezza jibqgħu. Fuq drives tan-network ma jħassar qatt. Fuq hard disks il-fajls imorru fir-Recycle Bin; fuq USB sticks jintilfu għal dejjem.

**Kanzunetti waħidhom:** Fajls bħal `Ace of Base - Cool Summer.mp3` li ma jagħmlux parti minn album komplut imorru f'`Ace of Base/Traċċi waħidhom`. Jekk it-tags ikunu neqsin, il-programm jieħu l-artist u t-titlu mill-isem tal-fajl. Jekk it-tags isemmu album, ifittex in-numru t-tajjeb tat-traċċa f'MusicBrainz u jpoġġi l-kanzunetta fil-fowlder tal-album. Jekk l-istess kanzunetta diġà tinsab fil-kollezzjoni, tgħodd bħala doppja. Jibqgħu mhux ċari biss il-kanzunetti li l-artist jew it-titlu tagħhom ma jistax jinstab.

**Formati:**

| Fajl qadim | Fil-kollezzjoni |
|---|---|
| FLAC, MP3 | mhux mibdul |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, ivverifikat bit b'bit |
| DSF (DSD) | FLAC bi 88.2 kHz u 24 bit |
| M4A, OGG, WMA | mhux mibdul, jew MP3 jekk trid |
| M4B (awdjoktieb) | kif inhu, bil-kapitli |
| AAC | M4A mingħajr kodifikazzjoni ġdida, jew MP3 jekk trid |
| Opus, Musepack | MP3 |

Jekk iżżomm M4A, OGG u WMA jinstemgħu aħjar, għax kull konverżjoni oħra tnaqqas il-kwalità. Il-konverżjoni jagħmilha l-programm bla ħlas ffmpeg. Jekk ikun nieqes, tidher buttuna biex tniżżlu. Il-K-Lite Codec Pack ma jiħux post ffmpeg: huwa maħsub biex iddoqq. It-tnejn jaħdmu ħdejn xulxin. Fajls protetti (M4P) u formati rari bħal DFF jingħaddu biss fil-previżjoni.

F'kopji FLAC kompluti, il-programm jagħraf is-CD mit-tul tat-traċċi. Jekk iddaħħlu aktar tard, ikun jaf li diġà għandek. **Ivverifika l-kopja** taħdem ukoll b'dawn l-albums.

## Backup tal-kollezzjoni

Iżomm aġġornata kopja tal-kollezzjoni kollha fuq diska oħra. Issibu fit-tieqa **Kollezzjoni**.

1. Agħżel fowlder fuq id-diska l-oħra. Jekk diġà jkun fih xi ħaġa oħra, il-programm jissuġġerixxi s-sottofowlder `Musik-Sicherung`, biex ma jitħallat xejn.
2. Il-programm iqabbel u juri x'inhu ġdid, x'inbidel u x'sparixxa.
3. **Agħmel backup issa** jittrasferixxi dawn il-fajls biss u jerġa' jaqra kull kopja biex jivverifikaha.

Ma jitħassar xejn: fajls mibdula u li sparixxew imorru fil-fowlder `Alte Fassungen` tal-backup, skont id-data. Tista' tbattlu bl-idejn meta jonqos l-ispazju. Jekk tibdel biss l-ismijiet tal-fajls, il-programm ibiddel ukoll l-ismijiet tal-kopji minflok jerġa' jittrasferihom.

Backup ikkanċellat ikompli minn hemm id-darba li jmiss. Jekk il-kollezzjoni ma tistax tintlaħaq jew tkun vojta, ma jiġri xejn. Jekk ikun hemm għadd kbir ta' fajls neqsin, il-programm iwissik qabel il-backup.

**Backup awtomatiku:** Meta tkun għamilt backup wieħed bl-idejn, il-programm jagħmlu waħdu, normalment kull ġimgħa. Taħt Issettjar, **Backup**, tagħżel kuljum, kull ġimgħa, kull xahar, kull meta tqabbad id-diska jew qatt, u minn x'ħin.

- Jekk id-diska ma tkunx hemm meta jmissu jsir, il-backup isir hekk kif tqabbadha. Jekk iddum nieqsa, il-programm ifakkrek.
- Il-programm irid ikun miftuħ. Jekk trid, jibda minimizzat ma' Windows.
- Il-progress u r-riżultat jidhru fuq fit-tieqa prinċipali. Tiskonnettjax id-diska qabel ma l-backup ikun lest.
- Jekk fil-kollezzjoni jkun hemm għadd kbir ta' fajls neqsin, jieqaf u jistaqsik, minflok ma jwarrabhom fil-backup ukoll.
- Ma jibda l-ebda backup waqt li jinqara CD.

**Ivverifika l-backup** jaqra l-backup kollu u jqabblu maċ-checksums f'`phonocrate-sicherung.json`. Hekk toħroġ ħsara fid-diska. Jaqbel li tagħmlu wara l-ewwel backup u mbagħad darba jew darbtejn fis-sena.

## Trasferiment għal plejer

Iġib plejer bil-memorja tiegħu, pereżempju l-Bluesound Vault, fl-istess stat tal-kollezzjoni. Issibu fit-tieqa **Kollezzjoni**.

- Jiġu ttrasferiti l-mużika u l-qxur biss. Jekk traċċa teżisti bħala FLAC u MP3, imur FLAC biss, inkella kull album jidher darbtejn fil-librerija.
- Id-darba li jmiss jiġu ttrasferiti biss fajls ġodda u mibdula. Dak li tneħħi mill-kollezzjoni jisparixxi wkoll mill-plejer. Dan jgħodd biss għal fajls li poġġa hemm il-programm innifsu. Qatt ma jmiss fajls oħra.
- Il-programm ma jżommx verżjonijiet qodma fuq il-plejer. Għal dan hemm il-backup.

**Kif iġġib il-Vault aġġornat:**

1. Ġib il-mużika tal-Vault fil-kollezzjoni b'**Importa mużika antika**.
2. Erġa' oħloq il-previżjoni għall-Vault. Jekk issa l-albums kollha jgħidu “doppju” u l-ebda fajl ma jidher bħala li ma jinqarax jew mhux appoġġjat, daħal kollox.
3. Agħmel backup tal-kollezzjoni u ħaddem **Ivverifika l-backup**.
4. Biex tipprova, ittrasferixxi f'sottofowlder vojt fuq il-Vault u ismgħu.
5. Imbagħad biss battal il-fowlder tal-mużika tal-Vault fil-Windows Explorer. Il-programm apposta ma jagħmilx dan waħdu.
6. **Ittrasferixxi għall-plejer**, u mbagħad ibda “Reindex music collection” fl-app BluOS.

Issib il-Vault fl-Explorer taħt “Network” jew bl-indirizz IP tiegħu, pereżempju `\\192.168.1.50`. Jekk Windows jitolbok tidħol, idħol bħala Guest. Skont il-manifattur, il-mużika tinsab fil-fowlder `Shared` jew `Music`.

## Oħloq MP3 minn FLAC

Immarka albums jew traċċi fil-kollezzjoni u kklikkja **Oħloq MP3** isfel. Il-fajls MP3 jitpoġġew bit-tags u l-qoxra ħdejn il-fajls FLAC, li jibqgħu l-istess. Il-kwalità tissettjaha minn **Issettjar**, **Output**. Dak li diġà jeżisti bħala MP3 jinqabeż. FLAC b'riżoluzzjoni ogħla minn ta' CD jeħtieġ ffmpeg għal dan.

## Mużika għal stick, kard tal-memorja, plejer MP3 jew mowbajl

**Għal stick jew mowbajl** jikkopja l-mużika mmarkata, ir-riżultat tat-tfittxija, playlist jew il-kollezzjoni kollha.

- **Format:** Bħala MP3 tindaqq fuq kull apparat. L-MP3 eżistenti jiġu kkupjati, il-bqija kollha jiġi kkonvertit. Inkella l-fajls jiġu kkupjati kif inhuma.
- **Id-darba li jmiss** il-programm jikkopja biss dak li hu ġdid jew mibdul. Fid-destinazzjoni ma jħassar xejn u ma jmissx fajls li mhumiex tiegħu. Dak li kkopja jniżżlu hemm f'`phonocrate-export.json`.
- **Android:** Jekk Windows ma jurix ittra ta' drajv għall-mowbajl, agħżel fowlder fuq il-PC u mbagħad iġbdu fl-Explorer għal ġol-fowlder “Music” tal-mowbajl.
- **iPhone u iPod touch:** L-eħfef mod hu l-app b'xejn [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Ikkopja l-mużika hawn f'fowlder fuq il-PC, ixgħel il-qsim bil-Wi-Fi taħt Netwerk f'VLC, iftaħ l-indirizz li jidher fil-browser tal-PC u kaxkar il-fajls għal fuq il-paġna. Iż-żewġ apparati jridu jkunu fl-istess Wi-Fi, u VLC irid jibqa' miftuħ. Il-mużika mbagħad tkun f'VLC, mhux fl-app tal-mużika ta' Apple. Il-passi jinsabu wkoll fit-tieqa, taħt **iPhone u iPod touch: hekk taħdem**. Għall-app tal-mużika ta' Apple, żid il-fowlder fil-programm ta' Apple fuq il-PC; iTunes ma jappoġġjax FLAC.

Oħroġ l-istick jew il-kard minn Windows qabel ma taqlagħha. **Ittrasferixxi għall-plejer** hija ħaġa oħra: iżżomm apparat bħall-Bluesound Vault aġġornat mal-kollezzjoni kollha.

## Isma’ fil-browser

**Isma’ fil-browser** fil-kollezzjoni juri l-albums tiegħek fuq mowbajl, tablet jew iPod, bil-qoxriet, tiftix u plejer. M’għandekx bżonn app. Fil-bidu huwa mitfi.

- Ixgħelu fit-tieqa u skennja l-kodiċi QR bl-app tal-kamera. Kull kodiċi jgħodd għal apparat wieħed. Wara, issejvja l-paġna bħala bookmark.
- Il-PC irid ikun mixgħul u PhonoCrate qed jaħdem, u t-tnejn iridu jkunu fl-istess netwerk. Tista’ tneħħi l-apparati konnessi meta trid. Ma jistgħu jbiddlu jew iħassru xejn.
- Dak li l-browser ma jistax idoqq jinbidel f’MP3 waqt id-daqq, u għalhekk l-ewwel diska tibda ftit aktar tard. Għal formati oħra minbarra FLAC u MP3 hemm bżonn ffmpeg.

## Ittaggjar aktar tard

Kull fowlder ta' album fih `cd-info.json` bl-ID tad-diska ta' MusicBrainz, l-ID ta' FreeDB, l-indiċi tas-CD u ċ-checksums. L-ID tad-diska jinsab ukoll fit-tags.

B'**Erġa' ttaggja** tagħżel fowlder ta' album. Il-programm jerġa' jfittex, anke skont artist jew album mibdul. **Ikteb it-tags** imbagħad jaġġorna t-tags, l-ismijiet tal-fajls, il-fowlder u l-qoxra. M'għandekx bżonn is-CD. Mp3tag jista' jeditja l-fajls ukoll. Jekk tbiddlilhom isimhom hemm, Erġa' ttaggja ma jsibhomx aktar.

## Issettjar

Kollox jinsab fit-tieqa **Issettjar**. L-issettjar jiġi ssejvjat f'`%APPDATA%\PhonoCrate\einstellungen.json`. Jekk ħdejn l-EXE jkun hemm `einstellungen.json`, jgħodd dak. Klikk fuq il-punt interrogattiv ħdejn issettjar tispjegah fil-qosor.

**Fl-Explorer:** Klikk bil-lemin fuq folder jew fajls tal-mużika juri l-menu **PhonoCrate** bi **Daqq**, **Editja**, **Żid fil-kollezzjoni** u **Oħloq MP3**. Fil-Windows 11 jinsab taħt “Show more options”. Titfih fis-settings, u jisparixxi meta tneħħi l-programm.

Kodiċijiet għall-fowlders u l-ismijiet tal-fajls:

| Kodiċi | Tifsira |
|---|---|
| `{cdnr}` | Numru sħiħ tat-traċċa: 01, 02, jew 101, 201 b'diversi CDs |
| `{nr}` | Numru tat-traċċa mingħajr in-numru tas-CD |
| `{titel}`, `{kuenstler}` | Titlu u artist tat-traċċa |
| `{albumkuenstler}`, `{album}` | Artist u isem tal-album |
| `{jahr}`, `{genre}` | Sena, ġeneru |
| `{komponist}` | Kompożitur, inkella l-artist tal-album |
| `{sprecher}` | Qarrej ta' awdjoktieb, inkella vojt |
| `{cd}`, `{cds}` | Numru tas-CD, għadd ta' CDs |
| `{cdordner}` | “CD 1” b'diversi CDs, inkella vojt |
| `{format}` | FLAC jew MP3 |

Slash tifred il-fowlders. Għal fowlder separat għal kull format, uża pereżempju `{format}/{albumkuenstler}/{album} ({jahr})`.

Taħt **Ismijiet**, **Albums b’iktar minn CD waħda**, tagħżel jekk is-CDs kollha jkunux f'fowlder wieħed jew kull wieħed f'tiegħu. F'fowlder wieħed, `{cdnr}` ipoġġi n-numru tas-CD quddiem: 101, 102, 201, 202. B'fowlders “CD 1” u “CD 2”, kull CD jibda minn 01. Meta tibdel, il-programm jistaqsi jekk għandux jadatta l-albums eżistenti. Albums b'CD wieħed iżommu 01, 02. `{nr}` diġà jinsab f'`{cdnr}`. Bis-selettur **Numri** fuq fit-tieqa prinċipali tagħżel 01 jew 101 bl-idejn, anke qabel ma ddaħħal is-CD. Jgħodd sakemm tibdlu jew tagħlaq il-programm.

DVDs bonus ma jingħaddux. Jekk in-numru tas-CD ikun nieqes mid-dejta, iktbu fit-tieqa prinċipali.

## Minn fejn tiġi d-dejta

- MusicBrainz għad-dejta tat-traċċi, Cover Art Archive għall-qxur: mixgħulin, bla ħlas, mingħajr kont. Wikidata biss meta tfittex kitba.
- GnuDB, is-suċċessur ta' freedb: jiġi mfittex meta MusicBrainz ma jkunx ċert. Is-servizz jitlob indirizz tal-imejl. Iktbu taħt Issettjar, Dejta, inkella jinqabeż.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Librerija Nazzjonali Ġermaniża (Deutsche Nationalbibliothek): biss meta tfittex in-narraturi tal-awdjokotba, mingħajr kont. Jintbagħtu l-awtur u t-titlu.
- AcoustID: biss meta tikklikkja “Agħraf mill-ħoss”, biċ-ċavetta tiegħek b’xejn.
- Id-database ta' CUETools biex jitqabblu ċ-checksums: mixgħula, mingħajr kont. Jintbagħat biss l-indiċi tas-CD.

Il-folder `Datenschutz` jispjega liema data tintbagħat (`mt.md`).

## Il-kopja hija mingħajr żbalji?

Wara l-qari, il-programm iqabbel kull traċċa maċ-checksums ta' nies oħra:

- **Ikkonfermata (n kopji):** Oħrajn qraw eżattament l-istess dejta. Il-kopja hija mingħajr żbalji.
- **Issejvjata, iżda mhux żgura:** Il-bqija tas-CD jaqbel ma' kopji oħra, din it-traċċa le. Naddaf is-CD u erġa' daħħlu, u terġa' tinqara din it-traċċa biss. Barra mill-modalità ta' sensiela ma joħroġx waħdu.
- **Mhux ikkonfermata:** Id-database ma tafx din l-edizzjoni. Dan ma jfissirx li hemm żball.

Iċ-checksums tal-kopja tiegħek jinsabu f'`cd-info.json` u fir-reġistru. Biex tivverifika mingħajr CD albums diġà ssejvjati: **Erġa' ttaggja**, agħżel il-fowlder tal-album, **Ivverifika l-kopja**. Dan jaħdem b'fajls FLAC biss. Jekk traċċa tkun differenti, l-album imur fil-lista **X'jitlesta**. Il-programm jerġa’ jaqra wkoll kull fajl FLAC lest u jqabblu ma’ dak li ġie mis-CD. Waqt li jkun qed jaqra, il-PC ma jorqodx waħdu.

AccurateRip mhuwiex inkluż, għax jeħtieġ permess mill-operaturi tiegħu.

## Tastiera, screen readers u kitba kbira

- Kollox jaħdem mingħajr maws. It-tast Tab jimxi minn qasam għal ieħor, il-vleġeġ jgħinu fil-listi u fit-tabs, l-ispace bar tagħfas il-buttuni u tagħmel il-marki.
- L-oqsma, il-listi u l-progress bars għandhom isem għal screen readers bħal Windows Narrator jew NVDA. Il-messaġġi jinqraw hekk kif jidhru.
- PhonoCrate isegwi t-temi ta' kuntrast tal-Windows u d-daqs tat-test mis-settings tal-Windows taħt “Accessibility”. Daqs ġdid jgħodd wara li terġa' tiftaħ il-programm.

Għadu ħadd ma pprova dan bi screen reader. Jekk tuża wieħed, nieħdu pjaċir nisimgħu mingħandek fuq GitHub.

## Jekk xi ħaġa ma taħdimx

Tista' tagħżel it-testi bil-maws u tikkopjahom b'Ctrl+C. Fil-listi, fuq il-buttuni u t-tikketti uża l-buttuna tal-lemin. **Ikkopja d-dettalji** fit-tieqa prinċipali jpoġġi fil-clipboard dak kollu dwar is-CD li hemm fid-drajv.

- It-tieqa tibqa' vojta jew il-programm ma jinfetaħx: ibgħat `start.log`, `fehler.log` u, jekk jeżisti, `haenger.dmp` minn `%APPDATA%\PhonoCrate`. Il-fajls jibqgħu fuq il-PC tiegħek sakemm tibgħathom int.
- CD ma jintgħarafx: ikklikkja **Aqra s-CD** u ara l-qasam “Drajv” taħt Issettjar, Drajv.
- Żewġ drajvs ifixklu lil xulxin jew huma bil-mod: **Ittestja d-drives** fis-settings, fit-tab tad-drive, l-ewwel jaqra minn kull wieħed waħdu, imbagħad minn kollha flimkien, u jgħidlek x’jaqbillek. Xejn ma jiġi ssejvjat. Tista’ tikkopja r-rapport.

## Biex tibnih int

Il-kodiċi sors jinsab fuq [GitHub](https://github.com/spoa-app/phonocrate). Bl-SDK ta' .NET 10:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

It-testijiet jeħtieġu ffmpeg.

Libreriji użati: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (dominju pubbliku), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, fiha fost oħrajn LAME, mpg123 u FLAC).

## Liċenzja

Copyright © 2026 SPoA.app. Taħt il-liċenzja EUPL, verżjoni 1.2 (`LICENSE.txt`, [verżjonijiet bil-lingwi kollha tal-UE](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Il-liċenzji tal-komponenti użati jinsabu fil-fowlder `Lizenzen`.
