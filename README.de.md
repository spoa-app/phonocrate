![PhonoCrate](Bilder/titel.png)

[English](README.md) · **Deutsch**

PhonoCrate ist ein kostenloses Windows-Programm, das aus einem Regal voller Audio-CDs eine aufgeräumte Musiksammlung macht. Es erkennt die CD, lädt Titel und Cover, liest jeden Titel zweimal, vergleicht das Ergebnis mit den Kopien anderer Leute und speichert FLAC, MP3 oder beides.

**[Für Windows 10 und 11 (64 Bit) laden](../../releases/latest)** · [Webseite](https://phonocrate.com/de/) · [Anleitung](LIESMICH.md)

## Von der CD zur Datei

![Hauptfenster mit vier fertigen Titeln, von mindestens 12 anderen Kopien bestätigt](Bilder/cd-de.png)

1. **Erkennen:** MusicBrainz und auf Wunsch GnuDB liefern die Titeldaten, das Cover Art Archive das Cover. Ist das Ergebnis unsicher, fragt PhonoCrate nach, statt zu raten.
2. **Lesen:** Jeder Titel wird zweimal gelesen. Weichen die Durchgänge ab, wird die Stelle erneut gelesen.
3. **Vergleichen:** Die Prüfsumme wird mit der CUETools-Datenbank abgeglichen. Du siehst, wie viele andere Kopien dieselben Daten enthalten.
4. **Speichern:** Tags, Cover und Dateinamen folgen deinem Muster. Danach kommt die CD heraus.

Für ganze Umzugskartons gibt es den **Stapelbetrieb**: CD um CD einlegen, ohne Rückfragen. Unklares landet auf einer Liste, die du später ergänzt, meist ohne die CD noch einmal zu brauchen.

## Deine Sammlung

![Fenster Sammlung mit Suche, Filtern und sechs Beispielalben](Bilder/sammlung-de.png)

- **Suchen und aufräumen:** Wortteile in Titel, Künstler, Album, Genre und Jahr finden und auf einen Blick sehen, wo Cover, Jahr oder Genre fehlen
- **Tags und Cover bearbeiten,** für ein Album oder viele, mit Vorschau jeder Änderung; ein fehlendes Cover suchst du direkt am Album im Internet
- **Alben mit mehreren CDs** stehen als ein Album in der Sammlung, mit gemeinsamem Ordner oder einem je CD; eine in Teilen gespeicherte CD lässt sich zusammenführen
- **Künstlernamen angleichen:** verschiedene Schreibweisen wie AC-DC und ACDC finden und vereinheitlichen
- **Alte Musikordner übernehmen:** Dateien werden kopiert, benannt und auf Doppelte geprüft. Die Originale bleiben, außer du lässt sie nach geprüftem Kopieren löschen
- **Doppelte aufräumen:** Fassungen mit ihrer Qualität nebeneinander sehen und entscheiden, was bleibt; eine bleibt immer, und vor dem Löschen fragt das Programm nach, auch auf Netzlaufwerken
- **Klassik, Filmmusik, Hörbücher, Naturgeräusche und Effekte** werden erkannt und bekommen auf Wunsch eigene Ordner; eigene Bereiche legst du mit Stichwörtern für die Erkennung selbst an
- **Musik hören:** Alben, Titel und Wiedergabelisten abspielen, mit Warteschlange, Überblenden und gleicher Lautstärke, ohne die Dateien zu ändern; der Auto-DJ wählt das Stück mit dem passenden Tempo und mischt im Takt, und zum Selbermischen gibt es zwei Decks mit Überblendregler, Wellenform und Taktangleich
- **Listen und Wiedergabelisten:** Sammlung als PDF oder Excel-Tabelle speichern, Wiedergabelisten von Hand oder nach Regeln zusammenstellen
- **Auf eine andere Festplatte sichern,** von Hand oder nach Plan, und jede Kopie wird nachgelesen
- **Auf einen Player übertragen,** der eigenen Speicher hat, etwa den Bluesound Vault

Die Oberfläche gibt es in 48 Sprachen, darunter alle 24 Amtssprachen der EU, die Anleitung auf Deutsch, Englisch, Französisch, Spanisch, Italienisch, Portugiesisch und Maltesisch. Die Bilder zeigen den Demomodus mit erfundenen Alben.

## Installieren

1. Unter [Releases](../../releases/latest) die Datei `PhonoCrate-…-Setup.exe` herunterladen und starten. Administratorrechte sind nicht nötig. Ohne Installation: ZIP entpacken und `PhonoCrate.exe` starten.
2. Warnt Windows vor einer unbekannten App: „Weitere Informationen“, dann „Trotzdem ausführen“. Das Programm ist noch nicht signiert. Die Prüfsumme (SHA-256) steht bei jedem Release.

Keine CD zur Hand? `PhonoCrate.exe --demo` simuliert eine.

## Gut zu wissen

- **DVDs:** Ungeschützte DVDs lassen sich als MP4 oder ISO sichern. Kopierschutz wird erkannt und gemeldet, nicht umgangen. Dieser Teil ist neu und noch wenig erprobt.
- **AccurateRip** ist nicht eingebaut, weil es eine Genehmigung der Betreiber verlangt.
- **Datenschutz:** PhonoCrate sammelt keine Nutzungsdaten. Welche Daten wohin gehen, steht im [Datenschutzhinweis](Datenschutz/de.md). Dazu die [Code signing policy](CODE_SIGNING_POLICY.md) (englisch).

Etwas klappt nicht, oder du hast eine Idee? [Schreib ein Issue](../../issues), auf Deutsch oder Englisch.

Hinweise zum Bauen und Übersetzen stehen im [englischen README](README.md#development). Neues in jeder Version: [Änderungen](CHANGELOG.md).

## Lizenz

Copyright © 2026 SPoA.app

PhonoCrate ist Open Source unter der EUPL 1.2. Du darfst es im Rahmen dieser Lizenz frei nutzen, verändern und weitergeben. Die Nutzung geschieht auf eigene Gefahr. Es gibt keine Garantie, und die Haftung ist ausgeschlossen, soweit das Gesetz es erlaubt.

PhonoCrate steht unter der EUPL 1.2 ([LICENSE.txt](LICENSE.txt), [alle EU-Sprachen](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). Der Ordner [`Lizenzen`](Lizenzen) nennt alle mitgelieferten Bausteine.
