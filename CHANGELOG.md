# Änderungen an PhonoCrate

## 0.58.0 (02.01.2027)

- Neu: **Flüssige Bewegung** für DVDs als MP4. Konzerte und Fernsehaufnahmen werden mit 50 statt 25 Bildern pro Sekunde gespeichert, in den USA und Japan mit 60 statt 30. Ob sich das lohnt, prüft das Programm an Proben aus jedem Film. Kinofilme bleiben, wie sie sind.
- Neu: **Originalton zusätzlich behalten** für DVDs als MP4. Neben der Stereospur, die überall läuft, steht der Ton der DVD ohne Verlust, auch als Surround. Beides ist eingeschaltet und lässt sich in den Einstellungen für DVDs abschalten.

## 0.57.0 (02.01.2027)

- Neu: **Sprecher nachschlagen** für Hörbücher in der Sammlung, beim Album oder unter „Weitere Aktionen“ für alle auf einmal. Das Programm fragt MusicBrainz, die Deutsche Nationalbibliothek und, mit deinem Schlüssel, Discogs. Daneben steht das Cover groß, zum Ablesen und Eintippen. Gespeichert wird erst nach einer Vorschau.
- Behoben: Nach einem Update ging der Knopf **Jetzt neu starten** verloren, wenn die Einstellungen zu waren oder gerade eine CD gelesen wurde. Er bleibt jetzt im Hauptfenster stehen. Läuft noch etwas, wartet der Neustart, bis es fertig ist. Auch das Laden geht weiter, wenn du die Einstellungen schließt.
- Behoben: **Jahr**, **CD** und **von** waren im Hauptfenster doppelt so hoch wie die anderen Felder, sobald unter dem Genre Vorschläge standen.

## 0.56.0 (02.01.2027)

- Neu: **Laufwerke testen**, unter Einstellungen, Laufwerk. Der Test liest aus jedem Laufwerk einzeln, dann aus allen gleichzeitig, vergleicht Tempo, Lesefehler und Daten und sagt, ob sich gleichzeitiges Lesen lohnt. Auf Wunsch prüft er, ob beim Auswerfen nur das richtige Laufwerk aufgeht. Den Bericht kannst du kopieren.
- Neu: **Musikvideos speichern.** Enthält eine Musik-CD auch Videos, kommen sie neben die Musik, als Original, als MP4 oder beides. Der Name lässt sich vorher ändern, abschalten geht unter Einstellungen, Ausgabe. Bei CDs, die schon in der Sammlung sind, holt **Nur Videos speichern** sie nach.
- Neu: **DVD-Titel auswählen.** Vor dem Sichern hakst du an, welche Titel MP4 oder MKV werden, und gibst ihnen auf Wunsch eigene Dateinamen.
- Neu: Jede fertige **FLAC-Datei wird zurückgelesen** und mit dem verglichen, was von der CD kam. Abschalten geht unter Einstellungen, Laufwerk.
- Neu: Solange eine CD gelesen wird, geht der PC nicht von selbst in den Ruhezustand.
- Behoben: Bei einer DVD, die sich nicht lesen ließ, blieb „Disc wird gelesen …“ stehen. Jetzt gibt es dabei **Abbrechen** und **Auswerfen**, und nach 60 Sekunden ohne Daten hört das Programm von selbst auf und nennt den Grund. Die Zeit ist einstellbar. Das andere Laufwerk geht währenddessen weiter.
- Geändert: Wird eine CD nicht sicher erkannt, springt die Tastatur nicht mehr zu „Künstler“, während du gerade woanders tippst.

## 0.55.0 (02.01.2027)

- Neu: **Hinweisfenster**, wenn sich eine CD oder DVD nicht lesen lässt, etwa wegen Kopierschutz. Es nennt den Grund und hat einen Knopf zum Auswerfen. Es hält nichts an, erscheint je Disc nur einmal und lässt sich in den Einstellungen unter „Laufwerk“ abschalten.
- Neu: Feld **Gelesen von** bei Hörbüchern, im Hauptfenster, unter „Bearbeiten“ und in der Sammlung, auch für die Suche und als Platzhalter `{sprecher}` in Datei- und Ordnernamen. Der Autor bleibt als Künstler stehen.
- Neu: **Cover suchen** auch im Hauptfenster, im Cover Art Archive und bei Google Bilder.
- Neu: **Bilder auf die Coverfläche ziehen**, aus dem Browser oder dem Explorer, oder mit Strg+V einfügen.
- Neu: **Cover zuschneiden.** Du ziehst ein Quadrat über das Bild, zum Beispiel bei einem Foto der ganzen Hülle. Das geht im Hauptfenster, unter „Bearbeiten“ und im großen Cover der Sammlung. Im Hauptfenster und unter „Bearbeiten“ holt „Ganzes Bild“ bis zum Speichern das ursprüngliche zurück.
- Neu: Änderst du selbst etwas an den Angaben, verschwindet die Zeile **Edition**. **Treffer wieder zeigen** holt sie zurück, und deine Eingaben stehen dort als „Eigene Angaben“.
- Behoben: Mit zwei Laufwerken konnten am Ende beide aufgehen, wenn im zweiten eine CD lag, die schon in der Sammlung ist. Jetzt geht nur das Laufwerk auf, aus dem gelesen wurde, die andere CD bleibt liegen. „CD einlesen“ zeigt sie an. Ein Laufwerk, aus dem gerade eine DVD gesichert wird, bleibt immer zu.
- Geändert: Bei CDs mit weniger als vier Titeln sind Treffer von GnuDB nur noch ein Vorschlag, weil die Kennung dort oft zu einer anderen CD gehört.
- Geändert: **Bei MusicBrainz eintragen** ist auch da, wenn MusicBrainz beim Einlegen nicht geantwortet hat. Vorher sieht das Programm auf Wunsch noch einmal nach.

## 0.54.0 (02.01.2027)

- Neu: **Genres als Schildchen**, im Hauptfenster und unter „Bearbeiten“. Eintippen und Enter fügt hinzu, das ✕ entfernt, darunter stehen Vorschläge aus deiner Sammlung. Das erste ist das Hauptgenre. In der Sammlung zeigt ein Klick auf ein Genre alle Alben damit.
- Neu: **Sampler heißen einheitlich „Various Artists“**, auch wenn die Quelle „Various“, „VA“ oder „Diverse“ sagt. Das gilt für Tags, Ordnernamen und Sammlung, die Künstler der einzelnen Titel bleiben. In den Einstellungen unter „Titeldaten“ lässt es sich abschalten oder ein anderer Name eintragen. Alben, die schon in der Sammlung sind, schlägt das Programm unter „Schreibweisen“ vor.

## 0.53.0 (02.01.2027)

- Behoben: Erkannte das Programm den Bereich selbst, etwa Filmmusik, stand im Genre trotzdem nur, was die Quelle sagt, zum Beispiel „Classical“. Jetzt steht das Genre des Bereichs davor: „Filmmusik; Classical“. Schon gespeicherte Alben bleiben, wie sie sind.
- Neu: **Versteckte Titel.** Manche CDs haben vor dem ersten Lied noch Musik, die kein Player anzeigt. Das Programm findet sie und speichert sie als Titel 0, wenn das Laufwerk diese Stelle lesen kann.
- Neu: **Alte CDs mit Pre-Emphasis** klingen nicht mehr zu schrill. Das Programm erkennt sie und senkt die angehobenen Höhen beim Speichern wieder ab.
- Neu: **Explorer-Kontextmenü.** Ein Rechtsklick auf einen Ordner oder Musikdateien bietet Abspielen, Bearbeiten, In die Sammlung übernehmen und MP3 erstellen. In Windows 11 steht das unter „Weitere Optionen anzeigen“.
- Neu: Beim Einlegen einer CD oder DVD springt das Hauptfenster zum passenden Reiter.
- Neu: **Anzeige und Equalizer am Rand.** Beide stehen auf Wunsch links oder rechts statt unten, einzeln wählbar unter Einstellungen, Ansicht.
- DVDs: Knöpfe **Auswerfen** und **DVD einlesen**, die Auswahl **Fragen** bei vorhandenem Ordner und schon gesicherter DVD, Hilfetexte zu allen Einstellungen und ein Weg dorthin über das Zahnrad. Die Meldung bei geschützten DVDs sagt jetzt, warum auch ISO nicht geht.
- Versteckte Titel, Pre-Emphasis, Springen und Kontextmenü lassen sich in den Einstellungen abschalten. Ab Werk sind sie an.

## 0.52.0 (02.01.2027)

- Neu: **Am Klang erkennen.** Fehlen die Titel oder stimmen sie nicht, hört das Programm im Fenster „Bearbeiten“ die Titel an und fragt AcoustID, was es ist. Es zeigt die Vorschläge mit dem passenden Album, und du wählst aus. Geschrieben wird erst nach der Vorschau. Die Musik verlässt den PC nicht, nur ein Klangabdruck. AcoustID verlangt von jedem Nutzer einen eigenen kostenlosen Schlüssel, das Programm fragt beim ersten Mal danach.

## 0.51.0 (02.01.2027)

- Neu: **Rückgängig.** Nach dem Bearbeiten erscheint in der Sammlung ein Knopf, der die letzte Änderung zurücknimmt: Tags, Dateinamen, Ordner und Cover, auch bei mehreren Alben auf einmal. Das geht, bis du das Programm schließt oder die nächste Änderung machst. Wurde ein Album danach noch anders geändert, bleibt es, wie es ist, und das Programm sagt es.

## 0.50.0 (02.01.2027)

- Neu: In der Sammlung klappst du Interpreten, Alben, Cover und Titel mit einem Klick auf die Überschrift zu einem schmalen Streifen ein, der nächste Klick holt sie zurück. Die übrigen Teile bekommen den Platz. **Kompakt** lässt nur Alben und Titel stehen, **Alles zeigen** holt alles zurück. Das Programm merkt es sich.
- Neu: **Einstellungen, Ansicht.** Hier blendest du aus, was du auf den Fenstern nicht brauchst, einzeln oder mit „Nur das Nötigste“. Ab Werk ist alles zu sehen. Warnungen und Fehler erscheinen immer. „DJ-Modus anzeigen“ steht jetzt auch dort.
- Equalizer: wahlweise 5, 10, 15 oder 31 Bänder, und jede Frequenz lässt sich selbst eintragen. Der eingestellte Klang bleibt dabei möglichst gleich.
- Behoben: Mit sehr großer Schrift konnte das Zahnrad in der Sammlung aus dem Fenster rutschen.

## 0.49.0 (02.01.2027)

- Neu: **Anzeige zur Musik** über der Abspielleiste der Sammlung, wahlweise zwei Zeiger wie am Tapedeck, Balken mit Frequenzen oder die Schwingung. Grün ist normal, orange laut, rot nah an der Grenze. Auch in den DJ-Decks, je Deck eine.
- Neu: **Equalizer** mit zehn Bändern von 31 Hz bis 16 kHz, fertigen und eigenen Vorlagen. Ab Werk ist er aus. Er ändert nur, was du hörst, nie die Dateien, und senkt die Lautstärke so weit, dass nichts übersteuert.
- Auf Wunsch wechselt die Vorlage passend zum Bereich, zum Beispiel für Hörbücher. Auch das ist ab Werk aus.
- „Gleiche Lautstärke für alle Stücke“ steht jetzt auch direkt über der Abspielleiste.
- Beide Teile lassen sich mit einem Klick auf die Überschrift einklappen, das Programm merkt es sich.

## 0.48.0 (02.01.2027)

- Neu: **Bei MusicBrainz eintragen.** Kennt MusicBrainz deine CD noch nicht, öffnet der Knopf dort die passende Seite, und alles ist schon ausgefüllt. Du prüfst die Angaben und schickst sie mit deinem kostenlosen Konto selbst ab. Danach erkennt jeder diese CD.
- Vorher steht deutlich da, was erlaubt ist: nur gekaufte Original-CDs, keine selbst gebrannten und keine Kopien, und nur Angaben von der Hülle oder der CD.

## 0.47.0 (02.01.2027)

- Neu: **Im Browser hören.** Scanne einen QR-Code mit Handy, Tablet oder iPod, und du siehst dort deine Sammlung mit Covern, Suche und Player. Ohne App, nur im eigenen Netz und nur, solange PhonoCrate läuft.
- Ab Werk ist das aus. Nur verbundene Geräte kommen hinein, sie können nichts ändern und lassen sich jederzeit entfernen.
- Kann der Browser ein Format nicht abspielen, kommt das Stück als MP3.
- Das Zahnrad für die Einstellungen steht jetzt auch in der Sammlung oben rechts, auch bei geschlossenem Hauptfenster.
- Einstellungen, Titeldaten: MusicBrainz, GnuDB und Discogs stehen jetzt in eigenen Abschnitten, und Discogs hat ein eigenes Häkchen. Ein eingetragener Schlüssel wirkt weiter. „Schlüssel holen“ steht nur da, solange keiner eingetragen ist.

## 0.46.0 (02.01.2027)

- Neu: Ist ein Künstler wohl vertippt, fragt das Programm gleich unter dem Feld, zum Beispiel „Meintest du „Alanis Morissette“?“. Im Hauptfenster und unter „Bearbeiten“, geändert wird nur auf Klick.
- Änderst du den Künstler eines Albums, gehen die Titel mit demselben Namen sofort mit.
- „Schreibweisen“ findet jetzt auch Tippfehler wie „Morrisette“ und prüft den Komponisten mit.
- Texte lassen sich fast überall mit der Maus markieren. In Listen, auf Knöpfen und Beschriftungen kopiert ein Rechtsklick.

## 0.45.0 (02.01.2027)

- Neu: **Musik auf iPhone und iPod touch.** Das Fenster „Auf Stick oder Handy“ zeigt Schritt für Schritt, wie sie mit der kostenlosen App VLC über WLAN dorthin kommt.
- Steht eine neue Version bereit, sind das Zahnrad und der Reiter „Updates“ farbig hinterlegt. Gesucht wird jetzt auch im laufenden Betrieb, alle sechs Stunden.
- Die Neuigkeiten zeigen Fettschrift statt Sternchen.

## 0.44.0 (02.01.2027)

- Neu: Wählst du bei einer CD oder einem Album den Bereich, steht das passende Genre gleich vorn, zum Beispiel „Hörbuch“. Vorhandene Genres bleiben dahinter, „misc“ und Ähnliches entfällt. Für jeden Bereich einstellbar, auch für eigene.
- Mehrere Genres trennt ein Strichpunkt. Beim Übernehmen alter Musik bleiben jetzt alle Genres erhalten, nicht nur das erste.

## 0.43.0 (02.01.2027)

- Neu: Discogs als zweite Quelle für Albumdaten, wenn MusicBrainz zu Strichcode oder Namen nichts Sicheres findet. Dafür trägst du einen eigenen kostenlosen Schlüssel ein (Einstellungen, Titeldaten). Ohne Schlüssel bleibt Discogs aus.

## 0.42.0 (02.01.2027)

- Neu: **Scannen** neben dem Feld „Strichcode“ liest die Nummer mit der Webcam.
- Oder mit dem Handy: QR-Code am Bildschirm scannen, auf der Seite den Strichcode fotografieren, fertig. Ohne App und nur im eigenen Netz. Das Fenster bleibt für die nächsten CDs offen.
- Der Datenschutztext beschreibt, was dabei mit den Bildern geschieht.

## 0.41.0 (02.01.2027)

- Neu: Eine CD lässt sich auch über den Strichcode finden. Nummer ins Feld „Strichcode“ tippen oder mit einem Handscanner einlesen, Enter drücken. Passen Titelzahl und Titellängen, läuft der Rest automatisch.
- Steht der Cursor bei Künstler oder Album, erkennt das Programm einen gescannten Strichcode dort ebenfalls.

## 0.40.0 (02.01.2027)

- Neu: Die Sammlung geht mit den Interpreten links auf, daneben stehen die Alben des gewählten. Die Suche und die Bereiche grenzen beide Listen ein.
- Neu: Links lässt sich auf Komponisten umschalten, zum Beispiel für Klassik. Das Programm merkt es sich für jeden Bereich. „Ohne Komponist“ zeigt die Alben, bei denen er noch fehlt.
- Die bisherige Ansicht gibt es weiter: oben rechts „Alben“ wählen, dann geht die Sammlung auch beim nächsten Mal so auf.

## 0.39.0 (01.01.2027)

- Neu: Die zuletzt gelesene CD lässt sich nach dem Auswerfen gleich bearbeiten. Künstler, Album, CD-Nummer und Titel ändern oder im Internet suchen, dann „Tags schreiben“: Tags, Dateinamen und Ordner der gespeicherten Dateien ziehen mit. Legst du vorher schon die nächste CD ein, wartet sie, bis gespeichert ist.
- Neu: Albumordner oder ihre Dateien aus dem Explorer auf das Hauptfenster oder die Sammlung ziehen öffnet „Bearbeiten“ mit Vorschau, auch für Alben, die noch nicht in der Sammlung sind.
- Geändert: Liegt eine vollständig gelesene CD noch im Laufwerk, heißt der Knopf rechts unten „Tags schreiben“ und ändert nur die gespeicherten Dateien. Neu lesen geht mit „CD einlesen“.

## 0.38.0 (01.01.2027)

- Neu: „MP3 erstellen“ in der Sammlung macht aus FLAC-Dateien MP3 und legt sie mit Tags und Cover daneben. Die FLAC-Dateien bleiben unverändert.
- Neu: „Auf Stick oder Handy“ kopiert markierte Musik, ein Suchergebnis, eine Wiedergabeliste oder die ganze Sammlung auf einen USB-Stick, eine Speicherkarte, einen MP3-Player oder in einen Ordner für das Handy, auf Wunsch alles als MP3. Beim nächsten Mal kommt nur Neues dazu, und am Ziel wird nichts gelöscht.

## 0.37.2 (01.01.2027)

- Neu: Die zuletzt gelesene CD bleibt nach dem Auswerfen mit Cover, Titelliste und Ergebnis stehen, bis du eine neue einlegst. Abschalten lässt sich das unter Einstellungen, Laufwerk, „Zuletzt gelesene CD anzeigen, bis eine neue eingelegt wird“.

## 0.37.1 (01.01.2027)

- Behoben: CDs mit falschem Inhaltsverzeichnis, etwa durch einen Kopierschutz aus der Zeit ab 2000, hielten das Programm lange auf. Jetzt erkennt und meldet es sie gleich beim Einlegen. Kopierschutz umgeht es nicht.
- Neu: „Auswerfen“ geht auch, während eine CD gelesen wird. Das Lesen bricht dann ab.
- Geändert: Hängt das Laufwerk bei einem Titel insgesamt fünf Minuten, geht es mit dem nächsten weiter. Steht der Balken länger still, sagt das Programm, woran es liegt.
- Behoben: Nach dem Abbrechen sah es so aus, als würde weitergelesen. Jetzt steht dort „abgebrochen“, leere Ordner bleiben nicht zurück, und die Meldung sagt, ob etwas gespeichert ist.

## 0.37.0 (01.01.2027)

- Neu: Die Sammlung ist ein eigenes Fenster mit eigenem Platz in der Taskleiste. Sie bleibt offen und die Musik läuft weiter, wenn du das Hauptfenster minimierst oder schließt. Das Programm endet, wenn beide Fenster zu sind. Wie früher geht es auch: Einstellungen, Ausgabe, „Sammlung als eigenes Fenster“ ausschalten.
- Neu: Die Sammlung öffnet sich auf Wunsch gleich beim Start. Einstellungen, Ausgabe, „Sammlung beim Start öffnen“.

## 0.36.2 (31.12.2026)

- Geändert: Ist MusicBrainz oder ein anderer Dienst überlastet, wartet das Programm so lange, wie der Dienst es wünscht, und fragt dann noch einmal.
- Geändert: „Im Internet nachsehen“ bei den Schreibweisen braucht bei MusicBrainz nur noch eine Anfrage statt bis zu vier.
- Behoben: Klappt eine Abfrage nicht, steht jetzt verständlich da, ob der Dienst überlastet ist oder nicht antwortet.

## 0.36.1 (31.12.2026)

Diese Version macht das Programm sicherer und robuster.

- Behoben: Antwortet ein Laufwerk nicht, etwa das NAS, spielt der Player Stücke von anderen Laufwerken trotzdem. Auch „Bearbeiten“, „Nacharbeiten“, „Liste speichern“ und das Einlegen einer CD warten nicht mehr darauf.
- Behoben: Wird das Ersetzen einzelner Titel beim Übernehmen unterbrochen, etwa durch einen Stromausfall, stellt das Programm den alten Stand wieder her.
- Behoben: Beim Überschreiben einer DVD-Kopie verschwindet die alte erst, wenn die neue an ihrem Platz ist.
- Geändert: „Doppelte vergleichen“ prüft vor dem Löschen und Verschieben, ob sich die behaltene Fassung lesen lässt.
- Geändert: Einstellungen, Listen und Albumangaben überstehen einen Stromausfall besser.
- Geändert: Dateien von fremden Servern in Wiedergabelisten, ungewöhnliche Audioformate und übergroße Bilder werden vorsichtiger behandelt. Komprimierte WAV- und AIFF-Dateien spielt das Programm über ffmpeg.
- Geändert: In Listen für Excel werden Texte, die wie eine Formel beginnen, immer als Text gespeichert.
- Geändert: Das Programm sucht ffmpeg nicht mehr von selbst in „C:\ffmpeg“. Liegt es dort, wähl es einmal in den Einstellungen aus.

## 0.36.0 (31.12.2026)

- Neu: Schreibweisen von Künstlern, Alben und Titeln lassen sich festlegen. Der Knopf „Schreibweisen“ in der Sammlung zeigt Unterschiede mit Cover, etwa „O, Yeah!“ und „Oh Yeah!“ bei zwei CDs desselben Albums. Ein Klick legt die richtige fest, das Programm gleicht dann alle Alben im Hintergrund an.
- Neu: Festgelegte Schreibweisen gelten auch für neue CDs und beim Übernehmen alter Musik. Du kannst sie ändern, löschen und die Änderungen zurücknehmen.
- Neu: Das Programm sucht regelmäßig nach neuen Unterschieden. Den Abstand stellst du unter Einstellungen, Titeldaten, ein, auch „Nie“. Von selbst ändert es nur, was du festgelegt hast.
- Neu: „Im Internet nachsehen“ fragt MusicBrainz und Wikidata, wie ein Name geschrieben wird, nur auf Klick.

## 0.35.1 (31.12.2026)

Diese Version schützt deine Musik besser. Bitte aktualisiere.

- Behoben: Beim Ändern von Titeldaten und Covern bleibt die Musikdatei jetzt in jedem Fall heil, auch wenn die Platte voll ist, das Netzlaufwerk verschwindet oder das Programm dabei endet. Das Programm schreibt eine Kopie, prüft die Musik darin und ersetzt erst dann das Original. Auf Netzlaufwerken dauert das etwas länger als bisher.
- Behoben: Ist die Platte beim Lesen einer CD voll, gilt eine unvollständige MP3 nicht mehr als fertig. Reicht der Platz nicht, sagt das Programm es vor dem Lesen.
- Behoben: Eine beschädigte Datei blendet nicht mehr die ganze Sammlung aus. Beim Abspielen und in den DJ-Decks wird sie übersprungen, das Programm läuft weiter.
- Behoben: Bricht das Umbenennen beim Bearbeiten eines Albums ab, stellt das Programm die alten Namen wieder her.
- Geändert: „Auf Player übertragen“ und die Sicherung ändern und löschen nur Dateien im gewählten Zielordner.
- Geändert: Passt eine Datei nicht in den Papierkorb, fragt Windows, bevor sie endgültig gelöscht wird.

## 0.35.0 (31.12.2026)

- Behoben: Hing das Speichern der Einstellungen, etwa an einem Virenscanner, fror das ganze Fenster ein, zum Beispiel nach dem Spulen. Jetzt wartet das Fenster höchstens kurz, die Musik und alle Knöpfe gehen weiter, und eine Meldung sagt, dass das Laufwerk nicht antwortet.
- Neu: Du siehst, was als Nächstes kommt. In der Sammlung und in der Warteschlange ist das laufende Stück grün, die nächsten drei sind hellgelb, dunkler gelb und hellorange, dazu ▶, +1, +2 und +3. Auch der Auto-DJ legt die nächsten drei vorab fest.
- Neu: Sind mehrere Alben markiert, stehen rechts die Titel aller markierten Alben.
- Neu: Zwei DJ-Decks zum Selbermischen, mit eigenem Tempo und eigener Lautstärke, Überblendregler und Wellenform mit Taktlinien. „Im Takt“ gleicht Tempo und Takt an das andere Deck an, ohne die Tonhöhe zu ändern. „Hinüberblenden“ wechselt in 8 Sekunden. Du öffnest sie über den Knopf mit den zwei Platten in der Leiste.
- Neu: Unter Einstellungen, Ausgabe, blendest du den ganzen DJ-Modus aus. Der normale Player bleibt.

## 0.34.0 (31.12.2026)

- Neu: Alben mit mehreren CDs stehen in der Sammlung als ein Album, darin sind die CDs getrennt.
- Neu: Unter Einstellungen, Dateinamen, wählst du für solche Alben einen gemeinsamen Ordner mit 101, 201 oder einen Ordner je CD mit 01. Beim Umschalten fragt das Programm, ob es vorhandene Alben umbenennen soll. Du siehst vorher eine Vorschau, danach läuft es im Hintergrund und lässt sich abbrechen. Wiedergabelisten ziehen mit, und ein unterbrochenes Album wird wiederhergestellt.
- Neu: Ist eine CD in mehreren Teilen gespeichert, etwa Titel 1 bis 14 und 15 bis 17, macht „Zusammenführen“ daraus wieder ein Album. Leicht verschiedene Albumtitel lassen sich angleichen.
- Neu: Im Vergleich der Doppelten sind die besten Fassungen leicht grün und tragen einen Haken.
- Neu: Ein Klick auf das Cover zeigt es groß, mit einem Link zur Suche im Internet. Bei Einzeltiteln sucht „Cover suchen“ nach dem Lied.
- Neu: Fragezeichen in den Einstellungen erklären kurz, was eine Einstellung bewirkt.
- Neu: Umbenannte Dateien werden in der Sicherung und auf dem Player ebenfalls umbenannt, statt noch einmal kopiert zu werden.
- Geändert: Hauptfenster, Sammlung und Einstellungen öffnen sich größer. „Cover suchen“ zeigt einen Fortschrittsbalken. Sind mehrere Alben markiert, steht rechts, welche.
- Behoben: Teile einer CD mit verschiedenen Titeln galten als doppelt. Nach dem Umbenennen fehlten Titel in der Warteschlange. Ist das Laufwerk weg, steht das jetzt dort statt nur „Datei fehlt“.

## 0.33.1 (31.12.2026)

- Behoben: In der Sammlung zeigte ein angeklicktes Album manchmal nur „2 CDs“ oder „3 CDs“ statt seiner Titel, und das blieb so bis zum Neustart. Es passierte, wenn sich die Sammlung genau während eines Klicks aktualisierte.

## 0.33.0 (31.12.2026)

- Neu: Auto-DJ. Der Knopf mit dem Kopfhörer in der Abspielleiste schaltet ihn ein. Er sucht aus der Warteschlange das Stück mit dem passendsten Tempo, gleicht das Tempo an, ohne die Tonhöhe zu ändern, und mischt beide im Takt. Passt nichts, blendet er normal über. Was du selbst verschiebst, bleibt an seinem Platz.
- Neu: Bei eingeschaltetem Auto-DJ steht in der Warteschlange das Tempo der Stücke in BPM. Es wird im Hintergrund ermittelt und neben den Einstellungen gemerkt, die Musikdateien bleiben unverändert.

## 0.32.1 (30.12.2026)

- Geändert: Das Zahnrad für die Einstellungen steht im Hauptfenster oben rechts in der Zeile mit CD und DVD, und zwar bei beiden Reitern.
- Behoben: Bilder lassen sich jetzt auch direkt aus dem Browser in das Fenster „Cover suchen“ ziehen. Bisher ging das nur mit gespeicherten Dateien.

## 0.32.0 (30.12.2026)

- Neu: Künstler, die mal so und mal so geschrieben sind, etwa AC-DC und ACDC, lassen sich angleichen. Der Hinweis steht am Album. Du wählst die richtige Schreibweise oder tippst eine ein, eine Vorschau zeigt vorher jede Änderung.
- Neu: Beim gewählten Album steht der Ordner mit den Dateien, ein Klick öffnet ihn.
- Neu: „Doppelte vergleichen“ stellt die Titel der Fassungen nebeneinander, mit Länge und Qualität. Grundlage sind die Dateien im Ordner, Unterschiede sind fett.
- Verbessert: Doppelte Alben findet das Programm auch, wenn Künstler oder Titel etwas anders geschrieben sind.
- Neu: „Cover suchen“ öffnet auf Wunsch die Google-Bildersuche im Browser. Kopierte Bilder fügst du mit „Bild einfügen“ oder Strg+V ein, Bilddateien lassen sich ins Fenster ziehen.
- Verbessert: „Alte Musik übernehmen“ sagt, dass zuerst die Vorschau kommt. Blau ist immer der nächste Schritt.
- Behoben: Änderte sich beim Bearbeiten nur die Groß- und Kleinschreibung des Ordners, konnten unter Windows Cover und Protokoll verloren gehen.

## 0.31.0 (30.12.2026)

- Neu: Fünf weitere Sprachen für Programm und Setup: Russisch, Persisch (von rechts nach links), Vietnamesisch, Indonesisch und Philippinisch. Damit sind es 48 Sprachen.

## 0.30.0 (30.12.2026)

- Neu: PhonoCrate gibt es auch auf Hebräisch, mit Fenstern, PDF-Liste und Setup von rechts nach links. Damit sind es 43 Sprachen.

## 0.29.0 (30.12.2026)

- Neu: Fehlt einem Album das Cover, stehen in der Sammlung direkt daneben „Cover suchen“ und „Bild vom PC wählen“. Die Suche zeigt mehrere Treffer aus dem Internet, du wählst einen aus.
- Neu: Die Albumliste lässt sich nach Interpret, Albumtitel oder Jahr ordnen. Das Programm merkt sich die Wahl.
- Verbessert: „Doppelte vergleichen“ steht sichtbar über der Liste. Bei einem doppelten Album öffnet „Fassungen vergleichen“ nur dessen Fassungen. Behalten, Verschieben und Löschen stehen offen zur Wahl, Empfehlungen übernimmst du mit einem Klick.
- Neu: Doppelte lassen sich auch auf Netzlaufwerken löschen. Die Rückfrage weist darauf hin, dass sie danach möglicherweise endgültig weg sind.

## 0.28.0 (30.12.2026)

- Neu: Zwei Bereiche mehr, „Naturgeräusche“ und „Geräusche & Effekte“. Das Programm erkennt sie am Genre und an eindeutigen Albumtiteln.
- Neu: Eigene Bereiche. Unter Einstellungen, Bereiche, legst du sie an, benennst sie um, ordnest sie, schaltest sie ab oder entfernst sie. Beim Entfernen fragt das Programm, in welchen anderen Bereich die Alben kommen. Musikdateien werden dabei weder verschoben noch gelöscht.
- Neu: Stichwörter je Bereich. Kommt eines im Genre oder im Albumtitel vor, ordnet das Programm das Album dort ein. Was du von Hand festgelegt hast, bleibt.

## 0.27.0 (30.12.2026)

- Neu: Die Sammlung zeigt links die Alben mit kleinem Cover und rechts das gewählte Album mit großem Cover und allen Titeln. Ein Doppelklick auf einen Titel spielt das Album ab dort weiter, das laufende Stück ist markiert. In schmalen Fenstern stehen die Titel unter den Alben.
- Neu: Einzelne Titel lassen sich direkt im Album markieren und dann abspielen, in eine Liste nehmen oder bearbeiten.
- Geändert: Die Leiste zum Abspielen steht nur noch in einem Fenster, in der Sammlung, solange sie offen ist, sonst im Hauptfenster.
- Geändert: Was fehlt oder doppelt ist, wählst du in der Sammlung aus einer Liste statt über zehn Knöpfe. Selteneres wie „Alte Musik übernehmen“, „Auf Player übertragen“ und „Liste exportieren“ steht unter „Weitere Aktionen“. So bleibt mehr Platz für die Musik.
- Behoben: Die wichtigen Knöpfe sind immer blau. Bisher folgten sie der Akzentfarbe von Windows und waren deshalb auf manchen PCs grau.

## 0.26.0 (29.12.2026)

- Neu: PhonoCrate spielt deine Musik jetzt selbst ab. Alben, Titel und Wiedergabelisten startest du mit „Abspielen“ oder per Doppelklick, die Leiste unten hat Pause, Weiter, Zufall, Wiederholen und Lautstärke.
- Neu: Warteschlange, in die du Alben und Titel mit der Maus ziehst und dort umordnest.
- Neu: Überblenden mit 1 bis 12 Sekunden. Ausgeschaltet laufen Live-Alben und Klassik ohne Pause durch.
- Neu: Gleiche Lautstärke für alle Stücke, ohne die Dateien zu ändern.
- Geändert: Ein Doppelklick in der Sammlung spielt ab. Den Ordner öffnet weiterhin „Ordner öffnen“. Wiedergabelisten öffnest du mit „In anderem Player öffnen“ wie bisher im Standardprogramm von Windows.

## 0.25.0 (29.12.2026)

- Neu: zehn weitere Sprachen, zusammen sind es 42: Isländisch, Luxemburgisch, Katalanisch, Walisisch, Albanisch, Serbisch, Mazedonisch, Chinesisch (vereinfacht), Koreanisch und Hindi.

## 0.24.0 (29.12.2026)

- Neu: „Ordner öffnen“ in der Sammlung markiert bei einem einzelnen Titel gleich die Datei. Statt des Explorers lässt sich ein anderer Dateimanager einstellen (Einstellungen, Ausgabe).
- Neu: Haftungshinweis unter „Hilfe und Info“.

## 0.23.0 (29.12.2026)

- Neu: PhonoCrate gibt es auch auf Arabisch, mit Fenstern, PDF-Liste und Setup von rechts nach links. Pfade und lateinische Titel bleiben lesbar.

## 0.22.0 (29.12.2026)

- Neu: „Doppelte vergleichen“ zeigt mehrfach gespeicherte CDs, Alben und Lieder nebeneinander. Du entscheidest für jede Fassung, ob sie bleibt, umzieht oder gelöscht wird. Eine bleibt immer, auf Netzlaufwerken geht nur Verschieben.
- Neu: Bereiche für Klassik, Filmmusik und Hörbücher. Das Programm erkennt sie, du kannst sie einzeln anzeigen, von Hand ändern und auf Wunsch in eigene Ordner legen, Klassik zum Beispiel nach Komponist.
- Neu: Hörbücher lassen sich übernehmen, auch als M4B mit Kapiteln.
- Neu: Komponist als eigenes Feld und als Platzhalter {komponist} in den Namensmustern.

## 0.21.0 (29.12.2026)

- Neu: „Liste exportieren“ speichert die Sammlung oder das Suchergebnis als PDF oder als Tabelle für Excel, mit oder ohne Titel, Qualität und Ordner. Das ersetzt „Inventar speichern“.
- Neu: Wiedergabelisten, von Hand oder nach Regeln wie „Rock, 1980 bis 1989“. Sie gehen beim Übertragen mit auf den Player.
- Neu: Beim Übernehmen alter Musik lässt sich die Quelle nach dem Kopieren löschen, nach einem Vergleich der Musik und einer Rückfrage. Auf Netzlaufwerken löscht das Programm nie.
- Neu: PhonoCrate gibt es auch auf Schweizerdeutsch und Rätoromanisch.
- Verbessert: „Sammlung“ im Hauptfenster ist farbig, „Einstellungen“ ist jetzt ein Zahnrad.

## 0.20.0 (29.12.2026)

- Neu: PhonoCrate gibt es auch auf Norwegisch, Ukrainisch, Türkisch, Japanisch und Afrikaans.
- Neu: Die Sammlung zeigt zu jedem Album und Titel die Qualität, von „bestätigtes Original“ bis „schwach“. Zwei neue Knöpfe finden Alben mit Verlust und mit schwacher Qualität. Dafür liest das Programm die Sammlung beim ersten Start einmal neu ein.
- Neu: Beim Übernehmen vergleicht das Programm die Qualität mit der Sammlung und gibt eine Empfehlung. Bessere Titel ersetzen die vorhandenen, die bisherigen Dateien kommen in den Ordner „PhonoCrate-Ersetzt“ in der Sammlung.
- Behoben: Die Spalte mit der Titelnummer war für manche Sprachen zu schmal.

## 0.19.0 (29.12.2026)

- Neu: PhonoCrate gibt es in allen 24 Amtssprachen der EU.
- Neu: Das Setup schlägt die Sprache von Windows vor und lässt dich eine andere wählen. Das Programm übernimmt sie.
- Neu: Die Texte liegen in eigenen Dateien. Mit „Sprachdateien öffnen“ (Einstellungen, Ausgabe) kannst du Übersetzungen verbessern oder eine Sprache ergänzen.
- Neu: Anleitung und Datenschutzhinweise auf Italienisch und Portugiesisch.
- Verbessert: „Sammlung sichern“ ist farbig hervorgehoben.
- Verbessert: Lange Beschriftungen brechen um, statt abgeschnitten zu werden.

## 0.18.1 (28.12.2026)

- Behoben: Antwortete Windows beim Auswählen eines Ordners oder einer Datei nicht, zum Beispiel wegen eines getrennten Netzlaufwerks, stand das ganze Programm. Jetzt läuft die Auswahl getrennt davon: PhonoCrate bleibt bedienbar, zeigt einen Hinweis, und der Pfad lässt sich eintippen.
- Verbessert: Die Auswahl beginnt in einem Ordner, der erreichbar ist, statt auf den zuletzt benutzten zu warten.
- Verbessert: Lässt sich die Datenbank der Sammlung nicht öffnen, weil ihr Laufwerk nicht antwortet, geht es nach 45 Sekunden mit einem Hinweis ohne sie weiter.

## 0.18.0 (28.12.2026)

- Neu: Felder, Listen, Knöpfe und Fortschrittsbalken haben Namen für Bildschirmleseprogramme, und Meldungen werden vorgelesen.
- Neu: PhonoCrate übernimmt die Kontrastdesigns und die Textgröße von Windows.
- Verbessert: Die Tabulatortaste geht jedes Fenster von oben nach unten durch, die Knöpfe am unteren Rand kommen zuletzt.
- Verbessert: Beispieltexte in leeren Feldern und die Schrift auf farbigen Knöpfen sind besser zu lesen.

## 0.17.2 (28.12.2026)

- Neu: PhonoCrate hat ein eigenes Symbol, eine CD in der Kiste.

## 0.17.1 (28.12.2026)

- Neu: Ein eigenes Cover darf auch im Format WebP sein, wie es Browser oft speichern. Es wird als JPG abgelegt.
- Entfernt: Die Abfrage bei iTunes, weil Apple die Bilder nur zur Werbung für den eigenen Store freigibt. Sie war anfangs ausgeschaltet.

## 0.17.0 (27.12.2026)

- Neu: Das Fenster „Sammlung“ zeigt auf einen Blick, bei wie vielen CDs etwas fehlt: Cover, Musikdateien, Jahr, Genre oder Titeldaten, dazu doppelte und unsicher gelesene. Ein Klick zeigt nur diese CDs.
- Neu: „Alle markieren“ wählt alles in der Liste aus, um es auf einmal zu bearbeiten.

## 0.16.0 (27.12.2026)

- Neu: Den Ort der Sammlungsdatenbank `sammlung.db` wählst du im Setup oder unter Einstellungen, Ausgabe. Voreingestellt ist der bisherige, eine vorhandene Datenbank zieht mit um. Vor einem Netzlaufwerk warnen beide.
- Neu: Ist dieser Ort nicht erreichbar oder fällt die Datenbank mittendrin aus, startet und arbeitet PhonoCrate trotzdem und sagt es.
- Geändert: Als beschädigt gilt die Datenbank nur noch, wenn sie es wirklich ist, nicht schon bei einem gestörten Laufwerk.

## 0.15.4 (27.12.2026)

- Behoben: Das Fenster konnte beim Start leer stehen bleiben („Keine Rückmeldung“), wenn die Grafikausgabe nicht antwortet. PhonoCrate zeichnet jetzt ohne Grafikkarte. `--mit-grafikkarte` schaltet sie wieder ein.
- Neu: Hängt das Programm trotzdem, legt es neben die Einstellungen eine Momentaufnahme `haenger.dmp`, die die hängende Stelle zeigt. Sie bleibt auf dem PC.
- Neu: Läuft PhonoCrate noch, bietet das Setup an, es zu beenden. Zuerst schließt es sich normal, mit Zwang nur nach einer zweiten Frage.
- Neu: Wer PhonoCrate schließt, während eine CD gelesen oder die Sammlung gesichert wird, wird vorher gefragt.

## 0.15.3 (27.12.2026)

- Behoben: Der Start blieb hängen, wenn sich die Datenbank der Sammlung nicht öffnen ließ, zum Beispiel weil ein anderes Programm sie sperrt. Sie öffnet sich jetzt erst, wenn das Fenster schon da ist, und lässt sich notfalls ersetzen.
- Neu: Dauert der Start länger, sagt PhonoCrate das. Ein zweiter Start wartet jetzt eine halbe Minute, bevor er das erste Programm für hängend hält.
- Neu: Bleibt das Fenster beim Aufbau hängen, startet diese Version beim nächsten Mal mit einfacher Grafikausgabe.
- Neu: `start.log` neben den Einstellungen hält jeden Startschritt fest, `fehler.log` auch ein Fenster, das nicht mehr antwortet.
- Behoben: Bricht ein Netzlaufwerk beim Durchsuchen ab, verschwinden keine Alben mehr aus der Liste, und `cd-info.json` bleibt nicht halb geschrieben zurück. Ist der Ordner der Sammlung nicht erreichbar, sagt das Programm es.
- Geändert: Ein Laufwerk, das nicht antwortet, verhindert das Beenden nicht mehr.

## 0.15.2 (27.12.2026)

- Neu: Ein Datenschutzhinweis nennt alle Dienste, die PhonoCrate abfragt, und was sie bekommen. Das Setup zeigt ihn an, danach liegt er im Ordner „Datenschutz“.
- Geändert: Ist „Beim Start nach neuen Versionen sehen“ ausgeschaltet, sucht PhonoCrate auch beim Öffnen der Einstellungen nicht mehr von selbst nach Updates, weder für sich noch für ffmpeg.

## 0.15.1 (26.12.2026)

- Behoben: Das Setup zeigte auf der letzten Seite „Keine Rückmeldung“, solange ein Virenscanner das neue Programm prüfte. Jetzt schließt sich sein Fenster sofort.
- Behoben: Hing ein unsichtbares PhonoCrate im Hintergrund, startete kein weiteres, und das ohne jede Meldung. Jetzt bietet das Programm an, das hängende zu beenden.
- Neu: Scheitert der Start, erscheint eine Meldung mit dem Grund. Dauert er zu lange, steht im Fehlerprotokoll, woran es liegt.
- Geändert: Der Ordner „CD-Ripper“ im Musikordner wird nicht mehr umbenannt.

## 0.15.0 (26.12.2026)

- Neu: Ein Setup-Programm installiert PhonoCrate mit Eintrag im Startmenü, aktualisiert eine vorhandene Installation von Hand und lässt sich über Windows wieder entfernen. Eine bisher aus dem ZIP entpackte Fassung löst es auf Wunsch ab.
- Geändert: Die Ordner für Einstellungen, ffmpeg und gerippte CDs, die noch „CD-Ripper“ heißen, werden beim Start in „PhonoCrate“ umbenannt. Einstellungen und Sammlung ziehen mit.
- Behoben: Der Autostart zeigte ins Leere, wenn man den Programmordner von Hand umbenannt hatte.
- Geändert: Liegt das Programm in einem geschützten Ordner, nennt das Update das Setup als Ausweg.

## 0.14.0 (25.12.2026)

- Neu: Tags, Titelnummern und Cover direkt in der Sammlung bearbeiten, auch für mehrere Alben auf einmal. Eine Vorschau zeigt alte und neue Werte und Dateinamen, erst „Speichern“ schreibt sie. Was geändert wurde, steht im Protokollordner der Sammlung.
- Neu: Mehrere einzeln gespeicherte CDs lassen sich zu einem Album zusammenführen und durchnummerieren.
- Neu: Die Anleitung gibt es auch auf Englisch, Französisch, Spanisch und Maltesisch. „Anleitung öffnen“ steht unter Hilfe und Info.
- Neu: In Listen lassen sich mehrere Zeilen auf einmal kopieren.

## 0.13.2 (25.12.2026)

- Behoben: Nach dem Umbenennen blieben `CD-Ripper.exe` und `CD-Ripper.alt.exe` liegen. Das Programm räumt sie jetzt beim Start weg, auch später noch.
- Behoben: Das alte Programm konnte nach einem Update unsichtbar weiterlaufen. Es beendet sich jetzt spätestens nach zehn Sekunden.
- Neu: PhonoCrate läuft nur noch einmal. Ein zweiter Start holt das offene Fenster nach vorn.

## 0.13.1 (25.12.2026)

- Geändert: Auch die Programmdatei heißt jetzt `PhonoCrate.exe`. Eine vorhandene `CD-Ripper.exe` wird beim Start umbenannt, Autostart und Verknüpfungen auf Desktop, Startmenü und Taskleiste werden angepasst.

## 0.13.0 (25.12.2026)

- Neu: Das Programm heißt jetzt PhonoCrate. Einstellungen, Sammlung, Sicherungen und Autostart werden weiter benutzt, auch in den bisherigen Ordnern.
- Neu: PhonoCrate ist freie Software unter der EUPL 1.2. Der Quellcode liegt auf GitHub.
- Geändert: Updates kommen aus dem öffentlichen Projekt und brauchen keinen Zugangsschlüssel mehr. Ein gespeicherter Schlüssel wird gelöscht.

## 0.12.0 (25.12.2026)

- Neu: Das Programm spricht Deutsch, Englisch, Französisch, Spanisch und Maltesisch. Es richtet sich nach Windows, umstellen lässt es sich unter Einstellungen, Ausgabe.
- Geändert: Das Auswahlfeld für mehrere Treffer heißt jetzt „Edition“ statt „Ausgabe“.
- Behoben: In den Einstellungen und bei „Alte Musik übernehmen“ waren einzelne Beschriftungen abgeschnitten.

## 0.11.0 (25.12.2026)

- Neu: Die Sammlung wird automatisch gesichert: täglich, wöchentlich, monatlich oder immer beim Anstecken der Platte. Einstellen lässt sich das unter Einstellungen, Sicherung. Die erste Sicherung startest du selbst.
- Neu: War die Platte zum Termin nicht da, holt das Programm die Sicherung nach und erinnert dich nach einer Weile.
- Neu: Die Sicherungsplatte wird auch gefunden, wenn Windows ihr einen anderen Laufwerksbuchstaben gibt.
- Neu: Auf Wunsch startet das Programm minimiert mit Windows.
- Behoben: Scheiterte das Auswahlfenster für Ordner oder Dateien, beendete sich das Programm. Jetzt erscheint ein Hinweis, und du kannst es noch einmal versuchen.
- Neu: Unerwartete Fehler stehen in einem Fehlerprotokoll. Der Ort steht unter „Hilfe und Info“.

## 0.10.0 (25.12.2026)

- Neu: Das Programm findet neue Versionen auf GitHub und aktualisiert sich auf Klick, unter Einstellungen, Updates. Dafür braucht es einmal einen Zugangsschlüssel, solange das Projekt privat ist.

## 0.9.0 (25.12.2026)

- Neu: Die Sammlung kann in einem anderen Ordner liegen als die gerippten CDs, zum Beispiel auf dem NAS. „Gerippte CDs übernehmen“ kopiert Neues geprüft dorthin.
- Neu: Bei „Alte Musik übernehmen“ lässt sich das Ziel direkt ändern.
- Neu: Reiter „DVD“ sichert Film-DVDs als MP4 und Daten-DVDs als ISO. Kopiergeschützte DVDs werden erkannt, aber nicht gesichert.
- Neu: Ein vorhandenes ffmpeg wird gefunden und mitbenutzt. Sonst lädt das Programm es auf Klick herunter, prüft es und zeigt unter Einstellungen, Updates, ob es eine neuere Fassung gibt.
- Geändert: ffmpeg liegt nicht mehr im Paket.

## 0.8.0 (25.12.2026)

- Neu: „Auf Player übertragen“ bringt zum Beispiel den Bluesound Vault auf den Stand der Sammlung. Übertragen werden Musik und Cover, von jedem Titel die beste Fassung.
- Neu: Lose Lieder ohne Album oder Titelnummer landen beim Übernehmen unter „Künstler/Einzeltitel“. Künstler und Titel liest das Programm notfalls aus dem Dateinamen. Steht das Album in den Tags, sucht es die Titelnummer im Internet.
- Neu: Das Programm ffmpeg zum Umwandeln alter Formate ist im Paket enthalten.
- Neu: Meldungen und Hinweise lassen sich markieren und kopieren, Zeilen in Listen mit Strg+C oder Rechtsklick. „Angaben kopieren“ im Hauptfenster kopiert Kennungen, Titelliste und Meldung der CD.

## 0.7.0 (25.12.2026)

- Neu: „Sammlung sichern“ hält eine geprüfte Kopie der ganzen Sammlung auf einer anderen Festplatte aktuell. Übertragen wird nur, was neu oder geändert ist. Ersetzte und entfallene Dateien kommen in den Ordner „Alte Fassungen“, gelöscht wird nichts.
- Neu: „Sicherung prüfen“ liest die ganze Sicherung und meldet beschädigte Dateien.

## 0.6.0 (25.12.2026)

- Neu: Die Sammlung liegt in einer Datenbank (SQLite). Die Suche findet Teile von Titeln, Künstler, Album, Genre und Jahr, auf Wunsch mit Jahren von bis und als Liste einzelner Titel.
- Neu: Die Sammlung bleibt durchsuchbar, wenn der Zielordner gerade nicht erreichbar ist.
- Neu: „Alte Musik übernehmen“ liest auch M4A, AAC, ALAC, OGG, Opus, WMA, WAV, AIFF, APE, WavPack, Musepack und DSF. Verlustfreie Dateien werden zu FLAC. M4A, OGG und WMA bleiben unverändert oder werden auf Wunsch zu MP3.
- Neu: Diese Liste der Änderungen, auch im Programm unter „Hilfe und Info“.
- Behoben: Lag ein Album verteilt in zwei Ordnern, galt der zweite Teil fälschlich als doppelt.

## 0.5.0 (25.12.2026)

- Neu: „Alte Musik übernehmen“ zeigt alte FLAC- und MP3-Ordner in einer Vorschau und kopiert sie geprüft in die Sammlung.
- Neu: Inventar aller CDs und Titel als Tabelle für Excel.

## 0.4.2 (25.12.2026)

- Neu: Ist ein Cover größer als 600 KB, wird die kleinere Fassung genommen.

## 0.4.1 (25.12.2026)

- Neu: Beim Einschalten des Stapelbetriebs öffnet sich die Schublade.
- Neu: Das Cover wird als `cover` und `folder` gespeichert. „Cover ergänzen“ holt das bei älteren Alben nach.

## 0.4.0 (25.12.2026)

- Neu: Fenster „Sammlung“ mit Suche und Filtern.
- Neu: Schon gespeicherte CDs werden beim Einlegen erkannt und nicht noch einmal gelesen.
- Neu: Findet „Kopie prüfen“ einen abweichenden Titel, kommt das Album auf die Liste „Nacharbeiten“.

## 0.3.0 (25.12.2026)

- Neu: Stapelbetrieb. Jede CD wird ohne Rückfrage gelesen und ausgeworfen.
- Neu: Liste „Nacharbeiten“ für CDs ohne Titeldaten und mit unsicheren Titeln. Beim Wiedereinlegen werden nur die unsicheren Titel neu gelesen.

## 0.2.0 (25.12.2026)

- Neu: Vergleich der Prüfsummen mit anderen Kopien über die CUETools-Datenbank, auch nachträglich mit „Kopie prüfen“.
- Neu: Der freedb-Nachfolger GnuDB wird mit abgefragt, sobald eine E-Mail-Adresse eingetragen ist.
- Neu: Umschalter für die Nummerierung auf der Hauptseite.
- Neu: Reiter „Hilfe und Info“ und Version im Fenstertitel.
- Geändert: Ordner heißen „Album (Jahr)“. Alte Standardmuster werden automatisch umgestellt.
- Behoben: Eine komplett übersprungene CD überschreibt das Protokoll nicht mehr.

## 0.1.2 (24.12.2026)

- Behoben: Eine Bonus-DVD zählt nicht mehr als zweite CD.

## 0.1.1 (24.12.2026)

- Geändert: Alben mit mehreren CDs liegen in einem Ordner und sind mit 101, 102, 201 nummeriert.

## 0.1.0 (24.12.2026)

- Erste Version: CDs automatisch erkennen und als FLAC und MP3 mit Tags und Cover speichern, Suche nach Künstler und Album, Neu taggen ohne CD.
