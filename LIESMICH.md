# PhonoCrate 0.58.0

Speichert Audio-CDs unter Windows 10 und 11 (64 Bit) als FLAC, MP3 oder beides, mit Tags, Cover und wählbaren Dateinamen. Der Reiter **DVD** sichert DVDs.

## Starten

1. Lade von der [Release-Seite](https://github.com/spoa-app/phonocrate/releases/latest) `PhonoCrate-…-Setup.exe` und starte sie. Administratorrechte sind nicht nötig. Wer nichts installieren möchte, entpackt stattdessen das ZIP und doppelklickt `PhonoCrate.exe`.
2. Meldet Windows „Der Computer wurde durch Windows geschützt“, klick auf **Weitere Informationen** und dann auf **Trotzdem ausführen**. Die Meldung kommt, weil das Programm nicht signiert ist. Ob der Download echt ist, zeigt seine Prüfsumme (SHA-256) auf der Release-Seite.
3. Unter **Einstellungen** Ordner und Formate festlegen. Ohne Änderung landen FLAC und MP3 im Musikordner unter `PhonoCrate`.
4. Audio-CD einlegen.

## Installieren, aktualisieren, entfernen

Das Setup legt PhonoCrate für dein Windows-Konto unter `%LOCALAPPDATA%\Programs\PhonoCrate` ab, mit Eintrag im Startmenü und auf Wunsch auf dem Desktop. Lass es dort: In Ordnern wie `C:\Program Files` darf das eingebaute Update nichts austauschen.

- **Von Hand aktualisieren:** Starte das Setup der neuen Version. Es erkennt die vorhandene Installation und ersetzt nur das Programm. Läuft PhonoCrate noch, bietet es an, es zu beenden.
- **Bisher das ZIP benutzt:** Das Setup findet diese Fassung und bietet an, sie abzulösen. Verknüpfungen, Autostart und Einstellungen ziehen um, die alten Programmdateien werden entfernt, eigene Dateien im Ordner bleiben. Liegt sie unter `C:\Program Files`, fragt Windows dafür einmal nach Administratorrechten.
- **Entfernen:** In den Windows-Einstellungen unter Apps. Einstellungen, Sammlung und Musik bleiben.

## Sprache

Das Programm gibt es in 48 Sprachen: in allen 24 Amtssprachen der EU sowie auf Rätoromanisch, Schweizerdeutsch, Norwegisch, Ukrainisch, Türkisch, Arabisch, Hebräisch, Japanisch, Afrikaans, Isländisch, Luxemburgisch, Katalanisch, Walisisch, Albanisch, Serbisch, Mazedonisch, Chinesisch (vereinfacht), Koreanisch, Hindi, Russisch, Persisch, Vietnamesisch, Indonesisch und Philippinisch. Auf Arabisch, Hebräisch und Persisch laufen die Fenster von rechts nach links. Das Setup schlägt die Sprache von Windows vor, dort kannst du auch eine andere wählen. Ohne Setup richtet sich das Programm nach Windows, gibt es die Sprache hier nicht, ist es Englisch. Ändern kannst du sie unter Einstellungen, Ausgabe, ganz oben. Danach startet das Programm neu.

Klingt eine Übersetzung falsch, kannst du sie selbst verbessern: **Sprachdateien öffnen** neben der Sprachwahl zeigt den Ordner dafür, mit einer Vorlage aller Texte und einer kurzen Erklärung. Auch eine neue Sprache lässt sich dort ergänzen. Diese Anleitung gibt es auf Deutsch, Englisch, Französisch, Spanisch, Italienisch, Portugiesisch und Maltesisch, in allen anderen Sprachen öffnet sich die englische. Du findest sie im ZIP und über Einstellungen, Hilfe und Info, **Anleitung öffnen**; der Knopf zeigt sie im Browser. „Was ist neu?“ gibt es nur auf Deutsch. Auch die Platzhalter wie `{titel}` und die Ordner „Alte Fassungen“ und „PhonoCrate-Protokolle“ heißen in jeder Sprache gleich, damit eine Sammlung beim Umstellen zusammenpasst.

## Ausprobieren ohne CD

In der Eingabeaufforderung im Programmordner:

- `PhonoCrate.exe --demo` simuliert eine bekannte CD.
- `PhonoCrate.exe --demo-unbekannt` simuliert eine unbekannte CD. Gib als Künstler zum Beispiel „Die Demoband“ ein.

Die Demo speichert echte Dateien im Ordner für gerippte CDs und verwendet erfundene Titeldaten.

## Was beim Einlegen passiert

- **Eindeutiger Treffer:** Das Programm lädt Titeldaten und Cover, speichert alles und wirft die CD aus. Danach kannst du die nächste einlegen. Nach dem Auswerfen bleibt die zuletzt gelesene CD stehen, bis du eine neue einlegst. So kannst du gleich nachbessern: Künstler, Album, CD-Nummer oder Titel ändern oder im Internet suchen, dann **Tags schreiben**. Das ändert Tags, Dateinamen und Ordner. Solange etwas nicht gespeichert ist, wartet die nächste CD. Abschalten: Einstellungen, **Laufwerk**.
- **Kein oder kein sicherer Treffer:** Es speichert nichts, sondern meldet sich mit einem Ton. Trag Künstler und/oder Album ein und drücke Enter. Passt ein gefundenes Album in Titelzahl und Titellängen, läuft der Rest automatisch. Sonst wählst du die richtige Ausgabe aus der Liste und klickst auf **Speichern**.
- **Strichcode statt Name:** Tipp die Nummer unter dem Strichcode ins Feld **Strichcode** und drücke Enter. Ein Handscanner, der wie eine Tastatur arbeitet, geht auch, sogar wenn der Cursor bei Künstler oder Album steht. Gesucht wird bei MusicBrainz. Nicht zu jeder CD ist dort der Strichcode eingetragen, dann hilft die Suche nach dem Namen.
- **Strichcode scannen:** **Scannen** neben dem Feld öffnet ein Fenster mit zwei Wegen. **Webcam:** Halte die Rückseite der Hülle davor, das Fenster schließt sich, sobald die Nummer erkannt ist. **Handy:** Scanne den QR-Code mit der Kamera-App und fotografiere auf der Seite, die sich öffnet, den Strichcode. Das Fenster bleibt für die nächsten CDs offen. Installieren musst du nichts, PC und Handy müssen aber im selben WLAN sein. Fragt die Windows-Firewall, erlaube private Netzwerke. Die Bilder werden nur auf deinem PC ausgewertet und nicht gespeichert.
- **Discogs als zweite Quelle:** Findet MusicBrainz zu Strichcode oder Namen nichts Sicheres, fragt das Programm Discogs. Dafür brauchst du dort ein kostenloses Konto und einen eigenen Schlüssel: **Einstellungen > Titeldaten > Schlüssel holen**, bei Discogs auf „Generate new token“ klicken und ihn einfügen. Eine Anwendung musst du dort nicht anlegen. Ohne Schlüssel oder ohne Häkchen bleibt Discogs aus. Von dort kommen nur Albumdaten, keine Cover. Ein Verweis über der Titelliste zeigt, wenn die Angaben von Discogs stammen.
- **Nirgends zu finden:** Titel von Hand eintragen und **Speichern** klicken. Kennt MusicBrainz die CD noch nicht, erscheint **Bei MusicBrainz eintragen**: Der Browser öffnet sich mit den ausgefüllten Angaben, du prüfst sie und schickst sie dort mit einem kostenlosen Konto selbst ab. Bitte nur gekaufte Original-CDs, keine selbst gebrannten, keine Kopien, und nur Angaben von der Hülle oder der CD. Sieh vorher nach, ob es das Album dort schon gibt. Antwortet MusicBrainz gerade nicht, zeigt das Fenster **Noch einmal nachsehen**. Sobald du etwas änderst, verschwindet die Zeile **Edition**. **Treffer wieder zeigen** holt sie zurück, deine Eingaben stehen dort als **Eigene Angaben**. Fehlt das Cover, öffnet **Cover suchen** das Cover Art Archive und Google Bilder mit deinen Angaben. Oder du ziehst ein Bild aus dem Browser oder dem Explorer auf die Coverfläche, auch **Strg+V** geht. **Zuschneiden** macht daraus ein Quadrat ohne Rand, in der Sammlung geht das im großen Cover und unter **Bearbeiten**.
- **Lesefehler:** Die CD bleibt im Laufwerk, und der betroffene Titel ist in der Titelliste und im Protokoll markiert. Das Album steht dann auf der Liste **Nacharbeiten**. Hängt das Laufwerk bei einem Titel insgesamt fünf Minuten, geht es mit dem nächsten weiter. **Auswerfen** geht auch während des Einlesens und bricht es ab.
- **Kopierschutz:** Ab dem Jahr 2000 gab es CDs mit absichtlich falschem Inhaltsverzeichnis. Das Programm meldet sie und liest sie nicht. Lässt sich eine CD oder DVD nicht lesen, öffnet sich dafür ein eigenes Fenster mit dem Grund und dem Knopf **Auswerfen**. Es hält nichts an und nimmt anderen Programmen nicht die Tastatur weg. Abschalten geht unter Einstellungen, Laufwerk.
- **Versteckte Titel:** Manche CDs haben vor dem ersten Lied noch Musik, die kein Player anzeigt. Das Programm sucht danach und speichert sie als Titel 0. Nicht jedes Laufwerk kann diese Stelle lesen. Wählst du den Titel ab, fehlt er später nicht.
- **Alte CDs mit Pre-Emphasis:** Einige CDs, vor allem aus den achtziger Jahren, haben angehobene Höhen, die nur CD-Player wieder absenken. Das Programm erkennt das und korrigiert es beim Speichern. Verglichen wird vorher mit den unveränderten Daten.
- **Musikvideos:** Manche Musik-CDs enthalten auch Videos. Das Programm speichert sie neben die Musik, als Original, als MP4 oder beides. Den Namen kannst du vorher ändern, in der Sammlung startet **Video ansehen** das Video. Einstellen lässt es sich unter Einstellungen, Ausgabe. MP4 braucht ffmpeg.

Unter Einstellungen, Laufwerk, kannst du das automatische Speichern abschalten. Dort lässt sich auch einstellen, dass unbekannte CDs ohne Nachfrage gespeichert werden, damit du sie später taggst.

Beim Einlegen wechselt das Hauptfenster zum Reiter **CD** oder **DVD**, solange im anderen nichts läuft oder ungespeichert ist. Das und die beiden letzten Punkte schaltest du ebenfalls unter Einstellungen, Laufwerk, ab.

## Viele CDs am Stück: Stapelbetrieb

Setz oben im Hauptfenster den Haken bei **Stapelbetrieb**. Das Programm liest dann jede CD ohne Rückfrage und wirft sie aus, auch wenn etwas unklar ist. Beim Einschalten öffnet sich die Schublade, falls keine CD im Laufwerk liegt. Der Haken bleibt bis zum Ausschalten gesetzt.

Unklare CDs sammelt die Liste **Nacharbeiten**. Der Knopf erscheint, sobald etwas darauf steht:

- **Künstler und Titel fehlen:** Die Musik ist schon gespeichert, vorläufig unter „Unbekannter Künstler“. Klick auf **Titeldaten ergänzen**, such das Album und klick auf **Tags schreiben**. Dateien und Ordner bekommen dann die richtigen Namen. Die CD brauchst du nicht.
- **Titel unsicher:** Reinige die CD und leg sie wieder ein. Das Programm erkennt sie und liest nur diese Titel neu.

Erledigte Alben verschwinden von selbst. Die Liste gilt auch ohne Stapelbetrieb und liegt als `nacharbeiten.json` neben den Einstellungen.

Kann das Programm nicht schreiben, etwa weil die Festplatte voll ist, bleibt die CD im Laufwerk und der Stapel hält an.

## Sammlung

Links stehen die Interpreten, daneben ihre Alben und rechts das gewählte Album mit Cover und Titeln, in schmalen Fenstern darunter. Sind mehrere Alben markiert, stehen rechts die Titel aller markierten Alben untereinander. Die Knöpfe unten gelten für die markierten Alben oder, wenn du rechts Titel markierst, nur für diese. Alles, was die ganze Sammlung betrifft, steht unter **Weitere Aktionen**: Alte Musik übernehmen, Auf Player übertragen, Doppelte vergleichen, Cover ergänzen, Liste exportieren. Über der Liste wählst du die Reihenfolge: **Nach Interpret**, **Nach Albumtitel** oder **Nach Jahr**.

Ein Klick links zeigt nur die Alben dieses Interpreten, **Alle Interpreten** wieder alle. Über der Liste wechselst du zu **Komponisten**, zum Beispiel für den Bereich Klassik. Das merkt sich das Programm für jeden Bereich. Alben ohne Angabe stehen unter **Ohne Komponist**, dort trägst du ihn unter **Bearbeiten** ein, auch für mehrere Alben auf einmal. Willst du nur die Alben sehen, wähl oben rechts **Alben** statt **Interpreten und Alben**. Beim nächsten Mal geht die Sammlung wieder so auf.

Die Sammlung ist ein eigenes Fenster mit eigenem Platz in der Taskleiste. Schließt du das Hauptfenster, bleibt sie offen und die Musik läuft weiter. **Weitere Aktionen**, **Hauptfenster zeigen** holt es zurück, und auch eine eingelegte CD oder DVD bringt es wieder. Das Programm endet, wenn beide Fenster zu sind. Unter Einstellungen, Ausgabe, schaltest du das mit **Sammlung als eigenes Fenster** um. Mit **Sammlung beim Start öffnen** ist sie gleich da. Die **Einstellungen** öffnest du hier wie im Hauptfenster über das Zahnrad oben rechts.

Der Knopf **Sammlung** zeigt alle CDs im Ordner der Sammlung. Die Suche findet auch Wortteile in Titel, Künstler, Album, Genre und Jahr. Mehrere Wörter grenzen weiter ein, Akzente spielen keine Rolle. Zusätzlich kannst du Jahre von bis angeben und zwischen **Alben** und **Einzelne Titel** umschalten. Die Auswahl **Alle CDs** unter der Suche zeigt, wo etwas fehlt und bei wie vielen CDs. Wähle einen Punkt, dann siehst du nur diese, **Alle markieren** und **Bearbeiten** ändert sie auf einmal:

- **Ohne Cover:** Weder im Ordner noch in der Musik steckt ein Bild.
- **Unvollständig:** Es fehlen Musikdateien.
- **Doppelt:** Dieselbe CD oder dasselbe Album ist mehrfach gespeichert. Was mit ihnen geschieht, entscheidest du, siehe unten.
- **Ohne Jahr**, **Ohne Genre:** Die Angabe fehlt beim Album.
- **Ohne Titeldaten:** Künstler und Titel fehlen noch.
- **Unsicher gelesen:** Mindestens ein Titel ließ sich nicht sicher lesen oder weicht von allen bekannten Kopien ab.
- **Mit Verlust:** Diese Alben gibt es nur als MP3 oder in einem ähnlichen Format.
- **Schwache Qualität:** Mindestens ein Titel ist hörbar stark komprimiert.

Bei jedem Album und jedem Titel steht die Qualität, von **bestätigtes Original** (andere haben von derselben CD dieselben Daten gelesen) über **verlustfrei**, **sehr gut** und **gut** bis **schwach**, dazu Format und Bitrate. Fährst du mit der Maus über ein Album, siehst du sie für jeden Titel. Das Programm liest dafür die technischen Angaben der Datei: Ob eine FLAC-Datei früher einmal ein MP3 war, erkennt es nicht. Sicher ist die Herkunft nur beim bestätigten Original.

Das Fenster kann beim Rippen offen bleiben. Angezeigt werden nur CDs, die dieses Programm gespeichert oder übernommen hat, denn es erkennt sie an der `cd-info.json`.

Alles steht in einer SQLite-Datenbank, `sammlung.db` neben den Einstellungen. Einen anderen Ordner wählst du im Setup oder unter Einstellungen, Ausgabe; eine vorhandene Datenbank zieht dann mit um. Nimm dafür eine Festplatte in diesem PC, kein Netzlaufwerk: Bricht die Verbindung ab, kann die Datenbank Schaden nehmen. Du kannst sie mit Programmen wie DB Browser for SQLite öffnen, aber ändere sie nicht: Maßgeblich sind die `cd-info.json` in den Albumordnern. Löschst du die Datenbank, baut das Programm sie beim nächsten Start neu auf.

Ist der Ordner der Sammlung nicht erreichbar, etwa weil das NAS aus ist, zeigt die Sammlung den letzten bekannten Stand.

**Liste exportieren** speichert die ganze Sammlung oder das aktuelle Suchergebnis als PDF zum Ausdrucken und Verschicken oder als Tabelle (CSV) für Excel. Du wählst, ob nur die Alben oder auch alle Titel darin stehen und ob die Qualität dabei ist. Die Ordner kommen nur mit, wenn du den Haken setzt: Sie verraten, wo deine Musik liegt, also lass sie weg, wenn du die Liste weitergibst.

**Cover suchen:** Fehlt das Cover, stehen neben dem gewählten Album **Cover suchen** und **Bild vom PC wählen**. Die Suche zeigt Cover aus dem Internet zu Künstler und Album, auch von verschiedenen Ausgaben. Findet sie nichts, kürze den Titel. Das gewählte Bild kommt in den Ordner und in die Musikdateien, alles andere bleibt, wie es ist. Passt keines, öffnet **Bei Google Bilder suchen** deinen Browser mit Künstler und Album. Klick dort mit der rechten Maustaste auf das Bild, wähl „Bild kopieren“ und klick im Programm auf **Bild einfügen** oder drück Strg+V. Du kannst das Bild auch aus dem Browser oder als Datei ins Fenster ziehen. Bilder aus dem Netz können urheberrechtlich geschützt sein.

**Schreibweisen angleichen:** Steht ein Künstler, Album oder Titel in verschiedenen Schreibweisen in der Sammlung, etwa „AC-DC“ und „ACDC“, zeigt der Knopf **Schreibweisen** über der Liste die Zahl der Vorschläge. Darin siehst du die Schreibweisen mit Cover und der Zahl der Alben. Ein Klick legt die richtige fest, oder du tippst eine andere ein, zum Beispiel „AC/DC“. Im Zweifel gilt, was auf dem Cover steht. **Im Internet nachsehen** fragt MusicBrainz und Wikidata. Das Programm gleicht dann alle Alben im Hintergrund an, und die Festlegung gilt auch für neue CDs und übernommene Musik. Unter **Festgelegt** änderst oder löschst du sie und nimmst die Änderungen zurück. Wie oft das Programm nach neuen Unterschieden sucht, stellst du unter Einstellungen, Titeldaten, bei **Schreibweisen prüfen** ein, auch „Nie“. Von selbst ändert es nur, was du festgelegt hast. Dateien und Ordner behalten ihre Namen, außer du setzt den Haken bei **Dateien und Ordner nach dem Muster umbenennen**. Auch Tippfehler wie „Alanis Morrisette“ und der Komponist werden geprüft. Schon im Hauptfenster und unter **Bearbeiten** fragt das Programm unter dem Feld „Künstler“ zum Beispiel „Meintest du „Alanis Morissette“?“. Dafür schickt es den Namen an MusicBrainz, sofern eingeschaltet. Geändert wird nur, wenn du auf **Übernehmen** klickst. Änderst du den Künstler des Albums, gehen die Titel mit demselben Namen gleich mit.

**Sampler:** Je nach Quelle steht bei Alben mit verschiedenen Künstlern „Various“, „VA“, „Diverse“ oder Ähnliches. Das Programm macht daraus beim Rippen, Übernehmen und Bearbeiten immer „Various Artists“, in den Tags, im Ordnernamen und in der Sammlung. Die Künstler der einzelnen Titel bleiben. Unter Einstellungen, Titeldaten, schaltest du **Sampler einheitlich nennen** ab oder trägst einen anderen Namen ein. Alben, die schon in der Sammlung sind, ändert das Programm nicht von selbst, es schlägt sie unter **Schreibweisen** vor.

**Ordner:** Beim gewählten Album steht der Ordner, in dem die Dateien liegen. Ein Klick darauf öffnet ihn.

**Alben mit mehreren CDs** stehen in der Liste als ein Album, rechts sind die CDs getrennt. Heißen die Dateien anders als eingestellt, benennt ein Knopf am Album sie um, nach einer Vorschau. Für die ganze Sammlung geht das mit **Nummerierung angleichen** unter **Weitere Aktionen**. Das Umbenennen läuft im Hintergrund, Musik hören und CDs einlesen geht weiter. Du kannst es abbrechen: Fertige Alben bleiben so, die übrigen sind unverändert. Verschwindet mittendrin das Laufwerk, stellt das Programm das angefangene Album beim nächsten Start wieder her. Wiedergabelisten ziehen mit.

**Geteilte CDs:** Liegen die Titel einer CD als zwei Alben in der Sammlung, etwa 1 bis 14 und 15 bis 17, macht **Zusammenführen** daraus wieder eines. Heißen die CDs eines Albums leicht verschieden, gleicht **Albumtitel angleichen** sie an.

**Großes Cover:** Ein Klick auf das Cover zeigt es groß, mit einem Link zur Suche nach dem Album im Internet. Bei Einzeltiteln gilt **Cover suchen** für ein Lied.

**Cover ergänzen:** Das Cover liegt in jedem Albumordner als `cover.jpg` und `folder.jpg`, weil Player unterschiedliche Namen suchen. Der Knopf ergänzt fehlende Dateien bei älteren Alben und ändert keine vorhandenen. Die Namen stellst du unter Einstellungen, Cover, ein. Ist ein heruntergeladenes Bild größer als 600 KB, nimmt das Programm von selbst die kleinere Fassung.

**Doppelte CDs:** Legst du eine CD ein, die schon vollständig gespeichert ist, kommt ein Warnton, und das Programm sagt dir, wo sie liegt. Sie wird nicht noch einmal gelesen. Willst du sie trotzdem neu einlesen, stell in den Einstellungen „Datei schon vorhanden“ auf „Überschreiben“.

## Doppelte vergleichen

**Doppelte vergleichen** im Fenster **Sammlung** zeigt mehrfach gespeicherte CDs, Alben und Lieder nebeneinander, mit Ordner, Größe, Format und Qualität. Wo es einen klaren Unterschied gibt, steht eine Empfehlung dabei. Ausgewählt ist nichts: Du legst für jede Fassung fest, ob sie bleibt, umzieht oder gelöscht wird. Eine Fassung bleibt immer in der Sammlung, und das Programm sieht vorher nach, ob sie wirklich da ist.

- **Verschieben:** Die Fassung kommt in einen Ordner deiner Wahl außerhalb der Sammlung.
- **Löschen:** Die Dateien kommen in den Papierkorb. Auf USB-Sticks sind sie endgültig weg. Auf Netzlaufwerken sind sie möglicherweise endgültig weg, außer das NAS hat einen eigenen Papierkorb.

**Fassungen:** Steht bei einem Album „Mehrfach vorhanden“, öffnet **Fassungen vergleichen** daneben nur dessen Fassungen. **Empfehlung übernehmen** behält die empfohlene Fassung und wählt die anderen zum Aufräumen aus: Sie kommen in den Papierkorb, oder sie ziehen um, wo es keinen gibt. Erst **Aufräumen** führt es aus, nach einer Rückfrage. Darunter stehen die Titel der Fassungen nebeneinander, so wie sie wirklich in den Ordnern liegen, mit Länge und Qualität. Unterschiede und fehlende Titel sind fett. In der Liste aller Doppelten zeigt sie **Titel vergleichen**. Was am besten passt, ist leicht grün und trägt einen Haken.

Ein Lied, das auf einem Album und auf einem Best-of liegt, gilt nicht als doppelt. Willst du auch solche Lieder sehen, setz den Haken bei **Auch Lieder zeigen, die auf mehreren Alben liegen, etwa auf einem Best-of**. Löschst du dort eines, ist das Album danach nicht mehr vollständig; das Programm weist darauf hin. Was geschehen ist, steht unter `PhonoCrate-Protokolle`.

## Klassik, Filmmusik und Hörbücher

Das Programm teilt Alben in die Bereiche **Musik**, **Klassik**, **Filmmusik**, **Hörbücher**, **Naturgeräusche** und **Geräusche & Effekte** ein. Es richtet sich nach dem Genre, bei CDs auch nach MusicBrainz, und zählt M4B-Dateien zu den Hörbüchern. Alles bleibt in einer Sammlung, dort zeigst du einen Bereich allein an. Liegt das Programm falsch, änderst du den **Bereich** im Hauptfenster oder unter **Bearbeiten**, auch für mehrere Alben auf einmal. Wählst du den Bereich selbst, trägt das Programm auch das passende Genre ein, zum Beispiel „Hörbuch“. Es steht dann vorn, vorhandene Genres bleiben dahinter, getrennt durch einen Strichpunkt, und Nichtssagendes wie „misc“ entfällt. Wechselst du den Bereich noch einmal, verschwindet es wieder. Welches Genre das ist und ob es eingetragen wird, stellst du unter Einstellungen, **Bereiche**, für jeden Bereich ein. Erkennt das Programm den Bereich selbst und passt das Genre aus der Quelle nicht dazu, kommt das passende davor: Aus „Classical“ wird bei einem Soundtrack „Filmmusik; Classical“.

**Genres als Schildchen:** Im Hauptfenster und unter **Bearbeiten** steht jedes Genre als Schildchen. Tippen und Enter fügt eines hinzu, das ✕ entfernt es, darunter stehen die häufigsten Genres deiner Sammlung zum Anklicken. Das erste ist das Hauptgenre und farbig, ein Klick auf ein anderes stellt es nach vorn. In der Sammlung zeigt ein Klick auf ein Genre neben dem Cover alle Alben damit.

**Eigene Bereiche:** Unter Einstellungen, **Bereiche**, legst du eigene an, etwa für Kinderlieder. Alle außer Musik kannst du umbenennen, ordnen und abschalten, eigene auch entfernen. Mit **Stichwörter** ordnet das Programm selbst ein: Sie zählen im Genre und als ganzes Wort im Albumtitel. Ein bekanntes Genre geht dabei dem Titel vor, ein Soundtrack zu „Star Trek“ bleibt also Filmmusik. Was du von Hand festlegst, bleibt immer. Entfernst du einen Bereich, fragt das Programm, in welchen anderen seine Alben kommen. Die Dateien bleiben, wo sie sind.

**Eigene Ordner:** Ab Werk liegen alle Bereiche in denselben Ordnern. Unter Einstellungen, **Bereiche**, gibst du jedem Bereich einen eigenen, zum Beispiel `Klassik/{komponist}/{album}`. Er liegt innerhalb der Sammlung. Das gilt für neue Alben. Vorhandene ziehen um, wenn du sie markierst und unter **Bearbeiten** speicherst, vorher siehst du eine Vorschau.

**Hörbücher** übernimmst du wie alte Musik. M4B-Dateien bleiben unverändert und behalten ihre Kapitel. Fehlen Titelnummern, gilt die Reihenfolge der Dateinamen. In Wiedergabelisten nach Regeln kommen Hörbücher nur, wenn du ihr Genre angibst. Im Feld **Gelesen von** stehen die Sprecher, mehrere mit Komma getrennt. Es erscheint nur bei Hörbüchern, im Hauptfenster, unter **Bearbeiten** und in der Sammlung, und die Suche findet sie. Der Künstler bleibt der Autor. Gespeichert wird in einem eigenen Feld der Datei (`NARRATOR`) und, wenn es frei ist, im Feld Komponist, weil manche Hörbuch-Player nur dort nachsehen. Fehlt der Sprecher bei Alben der Sammlung, hilft **Sprecher nachschlagen**, beim Album oder unter **Weitere Aktionen** für alle. Wähl einen Vorschlag aus dem Internet oder lies den Namen vom großen Cover ab. Gespeichert wird erst nach der Vorschau.

## Tags und Cover bearbeiten

Markiere in der **Sammlung** ein Album oder mit Strg und Umschalt mehrere und klick auf **Bearbeiten**. Das geht auch mit einzelnen Titeln, wenn du oben auf **Einzelne Titel** umschaltest.

**Am Klang erkennen:** Fehlen die Titel oder stimmen sie nicht, klick im Fenster **Bearbeiten** auf **Am Klang erkennen**. Das Programm hört die ersten zwei Minuten jedes Titels an und fragt den Dienst AcoustID. Du siehst alle Vorschläge, sichere sind schon angehakt, und wählst aus, was übernommen wird. Stehen mehrere Titel zusammen auf einem Album, schlägt es auch das Album vor. Gespeichert wird wie immer erst nach der Vorschau. AcoustID verlangt von jedem Nutzer einen eigenen kostenlosen Schlüssel, das Programm fragt beim ersten Mal danach. Selbst aufgenommene Musik kennt der Dienst meist nicht.

**Rückgängig:** Nach einer Änderung erscheint unten der Knopf **Rückgängig**. Er stellt Tags, Dateinamen, Ordner und Cover aller Alben dieser Änderung wieder her, auch wenn es viele waren. Das geht für die letzte Änderung und solange das Programm offen ist.

**Ohne Umweg über die Sammlung:** Zieh einen Albumordner oder seine Dateien aus dem Explorer auf das Hauptfenster oder die Sammlung. Das geht auch mit Alben, die noch im Ordner für gerippte CDs liegen. Nötig ist die Datei `cd-info.json` im Ordner. Liegt der Ordner ganz woanders, zum Beispiel auf einem Stick, ändern sich nur Tags und Dateinamen, der Ordner behält seinen Namen.

- **Felder für alle:** Künstler, Album, Jahr und Genre gelten für alle markierten Alben. Wo sie sich unterscheiden, steht „‹beibehalten›“, und jedes Album behält seinen Wert. „‹leeren›“ entfernt Jahr oder Genre. Im Auswahlfeld stehen die Werte, die schon vorkommen.
- **Titel:** In der Liste änderst du Nummer, Titel und Künstler einzeln. **Eintragen** setzt einen Künstler für alle Titel der Liste. Änderst du den Künstler des Albums, gehen Titel mit demselben Künstler mit, Gäste bleiben.
- **Mehrere CDs zusammenführen:** Markiere sie, gib allen denselben Albumnamen und setz den Haken bei **CDs in dieser Reihenfolge durchnummerieren**. Es gilt die Reihenfolge in der Liste.
- **Cover:** Ein gewähltes Bild ersetzt das Cover aller markierten Alben. Bei einem einzelnen Album sucht das Programm auf Wunsch im Internet.
- **Umbenennen:** Dateien und Ordner bekommen Namen nach deinem Muster. Ohne den Haken ändern sich nur die Tags. Hast du dieselbe CD zweimal, bekommt die zweite einen eigenen Ordner mit „(2)“ am Ende.

**Vorschau** zeigt jede Änderung mit altem und neuem Wert und alten und neuen Dateinamen. Erst **Speichern** schreibt sie. Was geändert wurde, steht danach als Tabelle in der Sammlung unter `PhonoCrate-Protokolle`.

Album, Jahr, Genre, Komponist, Bereich und Cover gelten immer für ein ganzes Album, nicht für einzelne Titel. Andere Tags, etwa den Kommentar, lässt das Programm unverändert. Dafür gibt es Mp3tag.

## Musik hören

In der **Sammlung** markierst du Alben oder Titel und klickst auf **Abspielen**. Ein Doppelklick geht auch. Ein Doppelklick auf einen Titel spielt das Album ab dort weiter, das laufende Stück ist markiert. Die Leiste unten zeigt, was läuft, mit Pause, Weiter, Zufall, Wiederholen und Lautstärke.

- **Warteschlange:** Der Knopf mit den Linien in der Leiste öffnet sie. Zieh Alben oder Titel mit der Maus hinein und ordne sie dort um, oder nimm die Knöpfe und die Alt-Taste mit den Pfeiltasten.
- **Überblenden:** In der Warteschlange stellst du bis zu 12 Sekunden ein. Ausgeschaltet folgen die Stücke ohne Pause aufeinander, richtig für Live-Alben und Klassik.
- **Anzeige zur Musik:** Über der Leiste in der Sammlung, als zwei Zeiger wie am Tapedeck, als Balken über die Tonhöhen oder als Schwingung. Grün ist normal, orange laut, rot nah an der Grenze. Ein Klick auf die Überschrift klappt sie ein.
- **Equalizer:** Ebenfalls über der Leiste, anfangs zugeklappt und aus. Zehn Regler von 31 Hz bis 16 kHz, fertige Vorlagen wie **Bass anheben** oder **Klassik** und eigene. Doppelklick auf einen Regler stellt ihn auf null. Mit **Passend zum Bereich** wechselt die Vorlage von selbst, zum Beispiel für Hörbücher. Er ändert nur, was du hörst, nie die Dateien, und regelt so herunter, dass nichts übersteuert. Im Equalizer wählst du 5, 10, 15 oder 31 Bänder und trägst unter **Frequenzen** auf Wunsch eigene ein.
- **Am Rand statt unten:** Unter Einstellungen, **Ansicht**, stellst du Anzeige und Equalizer einzeln nach links oder rechts. Ist das Fenster dafür zu schmal, stehen sie unten.
- **Platz schaffen:** Ein Klick auf die Überschrift klappt Interpreten, Alben, Cover oder Titel zu einem schmalen Streifen ein, der nächste holt sie zurück. **Kompakt** lässt nur Alben und Titel stehen, **Alles zeigen** holt alles zurück.
- **Weniger sehen:** In den Einstellungen unter **Ansicht** nimmst du den Haken bei allem weg, was du auf den Fenstern nicht brauchst, oder klickst auf **Nur das Nötigste**. Die Funktionen bleiben, nur die Anzeige verschwindet. Warnungen und Fehler siehst du immer.
- **Was als Nächstes kommt:** In der Sammlung und in der Warteschlange ist das laufende Stück grün und trägt ein ▶. Das nächste ist hellgelb (+1), das übernächste dunkler gelb (+2), das dritte hellorange (+3). Auch der Auto-DJ legt die nächsten drei vorab fest, sobald er ihr Tempo kennt. Verschiebst du etwas, ändert sich die Reihenfolge sofort.
- **Auto-DJ:** Der Knopf mit dem Kopfhörer in der Leiste schaltet ihn ein. Er nimmt als Nächstes das Stück aus der Warteschlange, dessen Tempo am besten passt, gleicht das Tempo bis zu 8 % an, ohne die Tonhöhe zu ändern, und mischt beide im Takt. Danach läuft das Stück wieder in seinem eigenen Tempo. Was du selbst verschiebst, bleibt an seinem Platz. Passt kein Tempo oder ist kein klarer Takt zu hören, blendet er einfach über. Das Tempo ermittelt er beim ersten Mal im Hintergrund, das dauert je Stück einige Sekunden. Die Musikdateien ändert er nicht, nur die Reihenfolge der Warteschlange.
- **Zwei Decks:** Der Knopf mit den zwei Platten in der Leiste öffnet sie, zum Selbermischen. Zieh Titel aus der Sammlung oder der Warteschlange auf Deck A und Deck B. Beim ersten Laden ermittelt das Programm Tempo, Takt und Wellenform. Oben laufen beide Wellenformen übereinander: Blau ist der Bass, grau der Rest, durchgehende Linien zeigen den Anfang jedes Takts, kurze Striche die übrigen Schläge. **Im Takt** übernimmt Tempo und Takt vom anderen Deck, die Tonhöhe bleibt. Von Hand änderst du das Tempo um bis zu 16 %, ein Doppelklick auf den Regler stellt es zurück. Mit dem Überblendregler wechselst du zwischen den Decks, **Hinüberblenden** erledigt das in 8 Sekunden. Die Decks und der normale Player spielen nie gleichzeitig. Schließt du das Fenster, hört die Musik auf. Vorhören über einen Kopfhörer gibt es nicht.
- **Ohne DJ-Modus:** Willst du weder Auto-DJ noch Decks sehen, nimm in den Einstellungen unter **Ansicht** den Haken bei **DJ-Modus anzeigen** weg.
- **Gleiche Lautstärke für alle Stücke:** Das Programm misst jedes Stück beim ersten Hören und merkt sich das Ergebnis neben den Einstellungen. Die Musikdateien ändert es nicht. Ein Album am Stück behält seine leisen und lauten Stellen.
- **Formate:** FLAC, MP3, OGG, Opus, WAV und AIFF spielt das Programm selbst. Für M4A, M4B, WMA und andere braucht es ffmpeg.

Bricht das Netzlaufwerk kurz ab, spielt das laufende Stück meist weiter, weil es schon im Arbeitsspeicher liegt.

## Wiedergabelisten

Im Fenster **Sammlung** öffnet **Wiedergabelisten** deine Listen. Es gibt zwei Arten:

- **Von Hand:** Markiere Alben oder Titel und klick auf **Zur Wiedergabeliste**. Die Reihenfolge änderst du mit **Nach oben** und **Nach unten**.
- **Nach Regeln füllen:** Gib Genre, Jahre oder Suchwörter an, zum Beispiel Rock von 1980 bis 1989. Die Liste enthält dann alle passenden Titel und nimmt neue von selbst auf.

Jede Liste ist eine M3U8-Datei im Ordner `Playlists` der Sammlung. VLC und andere Player öffnen sie. **Abspielen** spielt sie in PhonoCrate und **In anderem Player öffnen** im Standardprogramm von Windows. Benennst du Titel um oder ersetzt sie durch eine bessere Fassung, zieht das Programm die Listen nach.

**Auf Player übertragen** nimmt die Listen mit und legt sie auf dem Player als `.m3u` ab, weil Bluesound nur diese Endung nennt. Lass den Player danach neu einlesen. Am Bluesound Vault ist das noch nicht erprobt.

## Rippen nach A, sammeln in B

Unter Einstellungen, Ausgabe, gibt es zwei Ordner: **Gerippte CDs speichern in** und **Sammlung liegt in**. Bleibt der zweite leer, ist beides derselbe Ordner. So kannst du schnell auf die lokale Festplatte rippen und die Sammlung auf dem NAS halten.

Sind die Ordner verschieden, erscheint im Fenster **Sammlung** der Knopf **gerippte CDs übernehmen**, sobald etwas wartet. Er zeigt eine Vorschau und kopiert die CDs geprüft in die Sammlung, mit Prüfsummen und Protokoll. Die lokalen Dateien bleiben stehen, bis du sie selbst löschst. Bei schon vorhandenen CDs warnt das Programm in beiden Fällen. Die Ordner dürfen nicht ineinander liegen.

„Sammlung sichern“ und „Auf Player übertragen“ gehen immer von der Sammlung aus.

## DVDs sichern

Im Reiter **DVD** werden aus Film-DVDs MP4-Dateien und aus Daten-DVDs ISO-Dateien. Beim Einlegen einer DVD wechselt das Programm dorthin und legt los, wenn „Neue DVDs werden sofort gesichert“ eingeschaltet ist. Zielordner, Formate und Qualität stehen dort unter **Einstellungen**.

- Kopiergeschützte DVDs erkennt das Programm und meldet sie. Es sichert sie nicht, auch nicht als ISO oder Ordner, weil es dafür den Kopierschutz umgehen müsste.
- Vor dem Sichern wählst du mit den Häkchen aus, welche Titel MP4 oder MKV werden, und gibst ihnen auf Wunsch eigene Dateinamen. Kurze Titel sind zuerst abgewählt. ISO und Ordner enthalten immer die ganze DVD. Beim automatischen Sichern gilt die Vorgabe.
- Mit **DVD einlesen** startest du die eingelegte DVD noch einmal, **Auswerfen** öffnet die Schublade.
- Antwortet das Laufwerk beim Einlesen nicht, kannst du jederzeit **Abbrechen** oder **Auswerfen**. Kommt 60 Sekunden lang nichts von der Disc, hört das Programm von selbst auf und nennt den Grund. Die Zeit stellst du in den Einstellungen für DVDs unter „Erweitert“ ein.
- Gibt es den Ordner schon oder ist die DVD schon gesichert, entscheidet die Einstellung. Mit **Fragen** wartet das Programm auf deine Antwort. Die Einstellungen für DVDs erreichst du auch über das Zahnrad.
- Solange eine CD gelesen wird oder der Stapelbetrieb an ist, ruht die DVD-Erkennung. Umgekehrt ruhen die CDs, solange eine DVD gesichert wird.
- Für MP4 gibt es zwei Extras, beide in den Einstellungen für DVDs abschaltbar. **Flüssige Bewegung** macht aus Konzerten und Fernsehaufnahmen 50 statt 25 Bilder pro Sekunde, Kinofilme bleiben, wie sie sind. **Originalton zusätzlich behalten** legt neben die Stereospur den Ton der DVD ohne Verlust, auch als Surround. Diese zweite Spur wählst du im Player.
- Für MP4 wird ffmpeg gebraucht, siehe unten.

## Updates

Unter Einstellungen, **Updates**, siehst du, ob es eine neue Version gibt und was sich ändert. **Aktualisieren** lädt sie von GitHub, prüft die Prüfsumme und tauscht `PhonoCrate.exe` aus. Einstellungen und Sammlung bleiben. Das Programm sieht beim Start und danach alle sechs Stunden nach. Solange eine neue Version bereitsteht, sind das Zahnrad und der Reiter **Updates** farbig. Es installiert aber nichts von selbst. Das Programm läuft nur einmal: Ein zweiter Start holt das offene Fenster nach vorn. Nach einem Update steht oben im Hauptfenster **Jetzt neu starten**. Läuft noch etwas, wartet das Programm, bis es fertig ist.

Einen Zugangsschlüssel braucht es dafür nicht mehr. Startet eine neue Version nicht, liegt die vorige als `PhonoCrate.alt.exe` daneben.

## Früher „CD-Ripper“

Bis Version 0.12.0 hieß das Programm CD-Ripper. Heißt die Programmdatei noch `CD-Ripper.exe`, wird daraus beim ersten Start von 0.13.1 `PhonoCrate.exe`. Autostart und Verknüpfungen auf dem Desktop, im Startmenü und in der Taskleiste werden angepasst. Verknüpfungen an anderen Orten legst du neu an.

Auch die Ordner heißen ab 0.15.0 PhonoCrate. Beim ersten Start werden `%APPDATA%\CdRipper` und `%LOCALAPPDATA%\CdRipper` umbenannt, die Einstellungen ziehen mit. Ein Ordner `CD-Ripper` in deinem Musikordner bleibt und wird weiter benutzt. Ist einer davon gerade in Benutzung, bleibt er und der nächste Start versucht es wieder. In der Sammlung wird aus `CD-Ripper-Protokolle` der Ordner `PhonoCrate-Protokolle`. Sicherungen behalten ihre Datei `cd-ripper-sicherung.json`. Alle anderen Ordner, die du selbst gewählt hast, bleiben, wie sie sind.

## ffmpeg

Das kostenlose Programm ffmpeg wandelt alte Musikformate und DVD-Filme um. Das Rippen von CDs braucht es nicht. Es liegt nicht im Paket:

- Ist ein passendes ffmpeg schon auf dem PC, findet und benutzt es das Programm. Gesucht wird neben `PhonoCrate.exe`, im Suchpfad von Windows, bei winget, Chocolatey und Scoop und in den Programmordnern. Abgespeckte Fassungen ohne die nötigen Formate bleiben außen vor.
- Sonst lädt es ein Klick herunter (39 MB, entpackt gut 100 MB): dort, wo es fehlt, oder unter Einstellungen, **Updates**. Quelle ist das Paket [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) mit der Windows-Fassung von [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). Prüfsumme und Start werden kontrolliert, erst dann ersetzt es eine ältere Fassung. Es liegt danach in `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- Unter **Updates** siehst du Version und Ort und ob es für das heruntergeladene ffmpeg eine neuere Fassung gibt. Ein anderswo installiertes ffmpeg ändert das Programm nicht.

## Alte Musik übernehmen

Bringt Musik aus älteren Ordnern, etwa vom Bluesound Vault oder von einer Sicherungsplatte, in deine Sammlung.

1. **Sammlung** öffnen und auf **Weitere Aktionen**, **Alte Musik übernehmen** klicken.
2. Bei **Ziel** den Ordner der neuen Sammlung eintragen, zum Beispiel `\\NAS\Musik\Sammlung`. Er darf nicht derselbe sein wie ein alter Ordner. Das Programm merkt ihn sich.
3. Einen oder mehrere alte Ordner eintragen, auch Netzwerkpfade, und auf **Vorschau erstellen** klicken. Dabei wird nur gelesen.
4. Vorschau durchsehen. Der Haken entscheidet, was mitkommt. Fährst du mit der Maus über ein Album, siehst du die alten und neuen Dateinamen.
5. Auf **Kopieren** klicken.

Was die Vorschau bedeutet:

- **Bereit:** Alle Angaben sind da. Das Album wird kopiert, umbenannt und getaggt. Fehlt etwas, sucht das Programm es im Internet. Vorhandene Angaben bleiben.
- **Doppelt:** Das Album gibt es schon in der Sammlung oder in besserer Fassung in einem der alten Ordner. FLAC geht vor MP3, vollständig vor unvollständig. Es wird nicht kopiert und nicht gelöscht. Ist MP3 in den Einstellungen eingeschaltet, kommen vorhandene MP3-Fassungen zusätzlich zu FLAC mit.
- **Bessere Fassung:** Das Album gibt es schon, aber hier klingt es besser. Die Vorschau zeigt die Qualität beider Fassungen und eine Empfehlung, der Haken ist gesetzt. Beim Kopieren werden nur die besseren Titel ersetzt, Tags, Dateinamen und Cover der Sammlung bleiben. Die bisherigen Dateien kommen in den Ordner `PhonoCrate-Ersetzt` in der Sammlung, nach Datum sortiert. Den kannst du von Hand leeren.
- **Unklar:** Künstler, Album oder Titel fehlen und ließen sich nicht finden. Setzt du den Haken trotzdem, kommt das Album mit und steht auf der Liste **Nacharbeiten**.

Der Knopf **Gerippte CDs** trägt den Ordner ein, in den das Programm rippt. Wechselst du den Ordner der Sammlung, trägst du den bisherigen hier als alten Ordner ein. Prüfsummen und Protokolle deiner gerippten CDs ziehen dann mit um.

Die alten Ordner bleiben, wie sie sind, solange du **Quelle nach dem Kopieren löschen** nicht einschaltest. Jede Kopie wird zur Kontrolle noch einmal gelesen und mit dem Original verglichen. Welche Datei wohin kam, steht in der Sammlung unter `PhonoCrate-Protokolle`. Brichst du ab, bleiben fertige Alben erhalten, und ein neuer Lauf macht beim Rest weiter.

**Quelle nach dem Kopieren löschen** räumt die alten Ordner nach dem Kopieren auf. Der Haken ist jedes Mal zuerst aus. Das Programm vergleicht dafür die Musik jeder Datei noch einmal per Prüfsumme mit der Kopie, nennt Anzahl, Größe und Ordner und fragt nach. Umgewandelte Dateien und alles, was sich nicht sicher vergleichen lässt, bleiben. Auf Netzlaufwerken löscht es nie. Auf Festplatten kommen die Dateien in den Papierkorb, auf USB-Sticks sind sie endgültig weg.

**Lose Lieder:** Dateien wie `Ace of Base - Cool Summer.mp3`, die zu keinem vollständigen Album gehören, kommen nach `Ace of Base/Einzeltitel`. Fehlen Tags, nimmt das Programm Künstler und Titel aus dem Dateinamen. Steht ein Album in den Tags, sucht es die richtige Titelnummer bei MusicBrainz und legt das Lied in den Albumordner. Gibt es dasselbe Lied schon in der Sammlung, gilt es als doppelt. Unklar bleiben nur Lieder, bei denen sich Künstler oder Titel nicht feststellen lassen.

**Formate:**

| Alte Datei | In der Sammlung |
|---|---|
| FLAC, MP3 | unverändert |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, auf das Bit genau geprüft |
| DSF (DSD) | FLAC mit 88,2 kHz und 24 Bit |
| M4A, OGG, WMA | unverändert, oder auf Wunsch MP3 |
| M4B (Hörbuch) | unverändert, mit Kapiteln |
| AAC | M4A ohne neues Kodieren, oder auf Wunsch MP3 |
| Opus, Musepack | MP3 |

M4A, OGG und WMA zu behalten klingt besser, denn jedes weitere Umwandeln kostet Qualität. Zum Umwandeln dient das kostenlose ffmpeg. Fehlt es, erscheint ein Knopf zum Herunterladen. Das K-Lite Codec Pack ersetzt ffmpeg nicht: Es ist für die Wiedergabe in Playern gedacht. Beides verträgt sich nebeneinander. Kopiergeschützte Dateien (M4P) und seltene Formate wie DFF zählt die Vorschau nur.

Bei vollständigen FLAC-Kopien erkennt das Programm die CD an den Titellängen. Legst du sie später ein, weiß es, dass du sie schon hast. Auch **Kopie prüfen** geht mit diesen Alben.

## Sammlung sichern

Hält eine Kopie der ganzen Sammlung auf einer anderen Festplatte aktuell. Du findest es im Fenster **Sammlung**.

1. Wähle einen Ordner auf der anderen Festplatte. Liegt dort schon etwas anderes, schlägt das Programm den Unterordner `Musik-Sicherung` vor, damit sich nichts vermischt.
2. Das Programm vergleicht und zeigt, was neu, geändert oder entfallen ist.
3. **Jetzt sichern** überträgt nur diese Dateien und liest jede Kopie zur Kontrolle zurück.

Gelöscht wird nichts: Ersetzte und entfallene Dateien kommen in der Sicherung in den Ordner `Alte Fassungen`, nach Datum sortiert. Den kannst du von Hand leeren, wenn der Platz knapp wird. Benennst du Dateien nur um, benennt das Programm auch die Kopien um, statt sie noch einmal zu übertragen.

Eine abgebrochene Sicherung macht beim nächsten Mal dort weiter. Ist die Sammlung nicht erreichbar oder leer, passiert nichts. Fehlen auffällig viele Dateien, warnt das Programm vor dem Sichern.

**Automatisch sichern:** Hast du einmal von Hand gesichert, sichert das Programm danach von selbst, voreingestellt wöchentlich. Unter Einstellungen, **Sicherung**, wählst du täglich, wöchentlich, monatlich, immer beim Anstecken der Platte oder aus, dazu die früheste Uhrzeit.

- Ist die Platte zum Termin nicht da, wird gesichert, sobald du sie anschließt. Bleibt sie lange weg, erinnert dich das Programm.
- Das Programm muss dafür laufen. Auf Wunsch startet es minimiert mit Windows.
- Fortschritt und Ergebnis stehen oben im Hauptfenster. Zieh die Platte erst ab, wenn dort nicht mehr gesichert wird.
- Fehlen in der Sammlung auffällig viele Dateien, hält es an und fragt dich, statt sie auch in der Sicherung beiseitezulegen.
- Während eine CD gelesen wird, beginnt keine Sicherung.

**Sicherung prüfen** liest die ganze Sicherung und vergleicht sie mit den Prüfsummen in `phonocrate-sicherung.json`. So fallen Schäden an der Festplatte auf. Das lohnt sich nach der ersten Sicherung und danach ein- bis zweimal im Jahr.

## Auf Player übertragen

Bringt einen Player mit eigenem Speicher auf den Stand der Sammlung, zum Beispiel den Bluesound Vault. Du findest es im Fenster **Sammlung**.

- Übertragen werden nur Musik und Cover. Liegt ein Titel als FLAC und MP3 vor, kommt nur FLAC mit, sonst stünde jedes Album doppelt in der Bibliothek.
- Beim nächsten Mal wird nur Neues und Geändertes übertragen. Was du aus der Sammlung entfernst, verschwindet auch vom Player. Das gilt nur für Dateien, die das Programm selbst dort abgelegt hat. Andere Dateien fasst es nie an.
- Alte Fassungen hebt das Programm auf dem Player nicht auf. Dafür ist die Sicherung da.

**So kommt der Vault auf den neuen Stand:**

1. Übernimm die Musik vom Vault mit **Alte Musik übernehmen** in die Sammlung.
2. Erstelle die Vorschau für den Vault noch einmal. Steht jetzt bei jedem Album „doppelt“ und ist keine Datei als nicht lesbar oder nicht unterstützt gemeldet, ist alles übernommen.
3. Sichere die Sammlung und lass **Sicherung prüfen** laufen.
4. Übertrage zum Ausprobieren in einen leeren Unterordner auf dem Vault und hör hinein.
5. Leere erst dann den Musikordner auf dem Vault im Windows-Explorer. Das Programm macht das absichtlich nicht selbst.
6. **Auf Player übertragen**, danach in der BluOS-App „Reindex music collection“ starten.

Den Vault findest du im Explorer unter „Netzwerk“ oder über seine IP-Adresse, zum Beispiel `\\192.168.1.50`. Fragt Windows nach einer Anmeldung, melde dich als Gast (Guest) an. Die Musik liegt laut Hersteller im Ordner `Shared` beziehungsweise `Music`.

## MP3 aus FLAC erstellen

Markier in der Sammlung Alben oder Titel und klick unten auf **MP3 erstellen**. Die MP3-Dateien kommen mit Tags und Cover neben die FLAC-Dateien, die unverändert bleiben. Die Qualität legst du unter **Einstellungen**, **Ausgabe** fest. Was schon als MP3 da ist, wird übersprungen. FLAC in höherer Auflösung als auf einer CD braucht dafür ffmpeg.

## Musik auf Stick, Speicherkarte, MP3-Player oder Handy

**Auf Stick oder Handy** kopiert die markierte Musik, das Suchergebnis, eine Wiedergabeliste oder die ganze Sammlung.

- **Format:** Als MP3 spielt es jedes Gerät. Vorhandene MP3 werden kopiert, alles andere wird dafür umgewandelt. Sonst kommen die Dateien so mit, wie sie sind.
- **Beim nächsten Mal** kopiert das Programm nur, was neu oder geändert ist. Am Ziel löscht es nichts, und Dateien, die nicht von ihm stammen, lässt es in Ruhe. Was es kopiert hat, merkt es sich dort in `phonocrate-export.json`.
- **Android:** Zeigt Windows für das Handy keinen Laufwerksbuchstaben, wähl einen Ordner auf dem PC und zieh ihn danach im Explorer in den Ordner „Music“ des Handys.
- **iPhone und iPod touch:** Am einfachsten geht es mit der kostenlosen App [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Kopier die Musik hier in einen Ordner auf dem PC, schalte in VLC unter Netzwerk das Teilen über WLAN ein, öffne die angezeigte Adresse am PC im Browser und zieh die Dateien auf die Seite. Beide Geräte müssen im selben WLAN sein, und VLC muss dabei offen bleiben. Die Musik liegt danach in VLC, nicht in der Musik-App von Apple. Die Schritte stehen auch im Fenster unter **iPhone und iPod touch: So geht es**. Für Apples Musik-App nimm den Ordner in Apples Programm am PC auf; FLAC kennt iTunes nicht.

Wirf Stick oder Karte in Windows aus, bevor du sie abziehst. **Auf Player übertragen** ist etwas anderes: Es hält ein Gerät wie den Bluesound Vault auf dem Stand der ganzen Sammlung.

## Im Browser hören

**Im Browser hören** in der Sammlung zeigt deine Alben auf Handy, Tablet oder iPod, mit Covern, Suche und Player. Eine App brauchst du nicht. Ab Werk ist das aus.

- Schalte es im Fenster ein und scanne den QR-Code mit der Kamera-App. Jeder Code gilt für ein Gerät. Speichere die Seite danach als Lesezeichen.
- Der PC muss an sein und PhonoCrate laufen, und beide müssen im selben Netz sein. Verbundene Geräte kannst du jederzeit entfernen. Ändern oder löschen können sie nichts.
- Was der Browser nicht abspielen kann, wandelt das Programm beim Abspielen in MP3 um, das erste Stück beginnt dann etwas später. Für andere Formate als FLAC und MP3 braucht es dafür ffmpeg.

## Später neu taggen

In jedem Albumordner liegt `cd-info.json` mit der MusicBrainz-Disc-ID, der FreeDB-ID, dem Inhaltsverzeichnis der CD und den Prüfsummen. Die Disc-ID steht außerdem in den Tags.

Mit **Neu taggen** wählst du einen Albumordner. Das Programm sucht erneut, auch nach geändertem Künstler oder Album. **Tags schreiben** aktualisiert dann Tags, Dateinamen, Ordner und Cover. Die CD brauchst du dafür nicht. Auch Mp3tag kann die Dateien bearbeiten. Benennst du sie dort um, findet „Neu taggen“ sie nicht mehr.

## Einstellungen

Alle Einstellungen stehen im Fenster **Einstellungen**. Gespeichert werden sie in `%APPDATA%\PhonoCrate\einstellungen.json`. Liegt eine `einstellungen.json` neben der EXE, gilt stattdessen diese. Ein Klick auf das Fragezeichen neben einer Einstellung erklärt sie kurz.

**Im Explorer:** Ein Rechtsklick auf einen Ordner oder Musikdateien zeigt das Menü **PhonoCrate** mit **Abspielen**, **Bearbeiten**, **In die Sammlung übernehmen** und **MP3 erstellen**. In Windows 11 steht es unter „Weitere Optionen anzeigen“. In den Einstellungen schaltest du es ab, beim Deinstallieren verschwindet es.

Platzhalter für Ordner und Dateinamen:

| Platzhalter | Bedeutung |
|---|---|
| `{cdnr}` | Fertige Titelnummer: 01, 02 oder bei mehreren CDs 101, 201 |
| `{nr}` | Titelnummer ohne CD-Nummer |
| `{titel}`, `{kuenstler}` | Titel und Künstler des Stücks |
| `{albumkuenstler}`, `{album}` | Künstler und Name des Albums |
| `{jahr}`, `{genre}` | Jahr, Genre |
| `{komponist}` | Komponist, sonst Künstler des Albums |
| `{sprecher}` | Sprecher eines Hörbuchs, sonst leer |
| `{cd}`, `{cds}` | Nummer der CD, Anzahl der CDs |
| `{cdordner}` | „CD 1“ bei mehreren CDs, sonst leer |
| `{format}` | FLAC oder MP3 |

Ein Schrägstrich trennt Ordner. Für getrennte Ordner je Format zum Beispiel `{format}/{albumkuenstler}/{album} ({jahr})`.

Unter **Dateinamen**, **Alben mit mehreren CDs**, wählst du, ob alle CDs in einem Ordner liegen oder jede in einem eigenen. In einem Ordner stellt `{cdnr}` die CD-Nummer voran: 101, 102, 201, 202. Mit eigenen Ordnern „CD 1“ und „CD 2“ beginnt jede CD bei 01. Schaltest du um, fragt das Programm, ob es vorhandene Alben anpassen soll. Alben mit einer CD behalten 01, 02. `{nr}` ist in `{cdnr}` schon enthalten. Mit dem Umschalter **Nummerierung** oben im Hauptfenster legst du 01 oder 101 von Hand fest, auch vor dem Einlegen. Er gilt, bis du ihn änderst oder das Programm beendest.

Bonus-DVDs zählen nicht mit. Fehlt die CD-Nummer in den Titeldaten, trag sie im Hauptfenster bei „CD … von …“ ein.

## Woher die Daten kommen

- MusicBrainz für Titeldaten, Cover Art Archive für Cover: eingeschaltet, kostenlos, ohne Anmeldung. Wikidata nur, wenn du nach einer Schreibweise fragst.
- GnuDB, der Nachfolger von freedb: wird gefragt, wenn MusicBrainz unsicher ist. Der Dienst verlangt eine E-Mail-Adresse. Trag sie unter Einstellungen, Titeldaten, ein, sonst wird er übersprungen.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- Deutsche Nationalbibliothek: nur wenn du Sprecher von Hörbüchern nachschlägst, ohne Anmeldung. Übertragen werden Autor und Titel.
- AcoustID: nur wenn du auf „Am Klang erkennen“ klickst, mit eigenem kostenlosen Schlüssel.
- CUETools-Datenbank für den Vergleich der Prüfsummen: eingeschaltet, ohne Anmeldung. Übertragen wird nur das Inhaltsverzeichnis der CD.

Welche Daten dabei übertragen werden, steht im Ordner `Datenschutz`.

## Ist die Kopie fehlerfrei?

Nach dem Lesen vergleicht das Programm jeden Titel mit den Prüfsummen anderer Leute:

- **Bestätigt (n Kopien):** Andere haben exakt dieselben Daten gelesen. Die Kopie ist fehlerfrei.
- **Gespeichert, aber unsicher:** Der Rest der CD stimmt mit anderen Kopien überein, dieser Titel nicht. Reinige die CD und leg sie wieder ein, dann wird nur dieser Titel neu gelesen. Außerhalb des Stapelbetriebs wird sie nicht von selbst ausgeworfen.
- **Nicht bestätigt:** Die Datenbank kennt diese Pressung nicht. Das ist kein Hinweis auf einen Fehler.

Die Prüfsummen deiner Kopie stehen in `cd-info.json` und im Protokoll. Schon gespeicherte Alben prüfst du ohne CD: **Neu taggen**, Albumordner wählen, **Kopie prüfen**. Das geht nur mit FLAC-Dateien. Weicht ein Titel ab, kommt das Album auf die Liste **Nacharbeiten**. Außerdem liest das Programm jede fertige FLAC-Datei zurück und vergleicht sie mit dem, was von der CD kam. Solange es liest, geht der PC nicht von selbst in den Ruhezustand.

AccurateRip ist nicht eingebaut, weil dafür eine Genehmigung der Betreiber nötig ist.

## Tastatur, Sprachausgabe und große Schrift

- Alles lässt sich ohne Maus bedienen. Die Tabulatortaste geht von Feld zu Feld, in Listen und Reitern helfen die Pfeiltasten, die Leertaste drückt Knöpfe und setzt Häkchen.
- Felder, Listen und Fortschrittsbalken haben Namen für Bildschirmleseprogramme wie die Windows-Sprachausgabe oder NVDA. Meldungen werden vorgelesen, sobald sie erscheinen.
- PhonoCrate übernimmt die Kontrastdesigns von Windows und die Textgröße aus den Windows-Einstellungen unter „Barrierefreiheit“. Eine neue Textgröße gilt nach einem Neustart des Programms.

Mit einem Bildschirmleseprogramm ausprobiert hat das noch niemand. Wenn du eins benutzt, freuen wir uns über eine Rückmeldung auf GitHub.

## Wenn etwas klemmt

Texte kannst du mit der Maus markieren und mit Strg+C kopieren. In Listen, auf Knöpfen und Beschriftungen geht es per Rechtsklick. **Angaben kopieren** im Hauptfenster legt alles zur eingelegten CD in die Zwischenablage.

- Das Fenster bleibt leer oder das Programm startet nicht: Schick `start.log`, `fehler.log` und, falls vorhanden, `haenger.dmp` aus `%APPDATA%\PhonoCrate`. Die Dateien bleiben auf deinem PC, bis du sie verschickst.
- CD wird nicht erkannt: auf **CD einlesen** klicken und unter Einstellungen, Laufwerk, das Feld „Laufwerk“ prüfen.
- Zwei Laufwerke stören sich oder sind langsam: **Laufwerke testen** unter Einstellungen, Laufwerk, liest erst einzeln, dann gleichzeitig, und sagt dir, was sich bei dir lohnt. Gespeichert wird nichts. Den Bericht kannst du kopieren.

## Selbst bauen

Der Quellcode liegt auf [GitHub](https://github.com/spoa-app/phonocrate). Mit dem .NET-10-SDK:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

Die Tests brauchen ffmpeg.

Verwendete Bibliotheken: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (gemeinfrei), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, enthält unter anderem LAME, mpg123 und FLAC).

## Lizenz

Copyright © 2026 SPoA.app. Lizenziert unter der EUPL, Version 1.2 (`LICENSE.txt`, [Fassungen in allen EU-Sprachen](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Die Lizenzen der verwendeten Bausteine liegen im Ordner `Lizenzen`.
