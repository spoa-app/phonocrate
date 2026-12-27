# PhonoCrate

**[Deutsch](#deutsch) · [English](#english)**

## Deutsch

PhonoCrate ist ein Windows-Programm, das Audio-CDs als FLAC, MP3 oder beides speichert, mit Tags, Cover und wählbaren Dateinamen. Dazu verwaltet es die Sammlung und sichert ungeschützte DVDs.

![Hauptfenster](Bilder/cd-de.png)

- Erkennt CDs über MusicBrainz und GnuDB, Cover vom Cover Art Archive
- Liest jeden Titel zweimal und vergleicht die Prüfsumme mit der CUETools-Datenbank
- Stapelbetrieb für viele CDs hintereinander
- Tags und Cover bearbeiten, auch für mehrere Alben auf einmal, mit Vorschau
- Durchsuchbare Sammlung, Übernahme alter Musikordner, geprüfte Sicherung auf eine andere Festplatte
- Oberfläche auf Deutsch, Englisch, Französisch, Spanisch und Maltesisch

![Sammlung](Bilder/sammlung-de.png)

### Installieren

1. Unter [Releases](../../releases/latest) die Datei `PhonoCrate-…-Setup.exe` herunterladen.
2. Setup starten. Administratorrechte sind nicht nötig. Ohne Installation geht es auch: ZIP entpacken und `PhonoCrate.exe` starten. Voraussetzung ist Windows 10 oder 11 mit 64 Bit.
3. Warnt Windows vor einer unbekannten App: „Weitere Informationen“, dann „Trotzdem ausführen“. Das Programm ist nicht signiert.

Die [Anleitung](LIESMICH.md) liegt auch in der ZIP-Datei. Die Prüfsumme (SHA-256) der Datei steht bei jedem Release.

### Datenschutz und Signatur

PhonoCrate sammelt keine Nutzungsdaten. Welche Daten für Titel, Cover und Updates wohin gehen, steht im [Datenschutzhinweis](Datenschutz/de.md). Regeln für signierte Versionen: [Code signing policy](CODE_SIGNING_POLICY.md) (englisch).

## English

PhonoCrate is a Windows program that saves audio CDs as FLAC, MP3 or both, with tags, covers and file names of your choice. It also manages your collection and backs up unprotected DVDs.

![Main window](Bilder/cd-en.png)

- Recognises CDs through MusicBrainz and GnuDB, covers from the Cover Art Archive
- Reads every track twice and compares its checksum with the CUETools database
- Batch mode for many CDs in a row
- Edits tags and covers, also for several albums at once, with preview
- Searchable collection, import of old music folders, verified backup to another drive
- Interface in English, German, French, Spanish and Maltese

![Collection](Bilder/sammlung-en.png)

### Install

1. Download `PhonoCrate-…-Setup.exe` from [Releases](../../releases/latest).
2. Start it. Administrator rights are not needed. To run without installing, extract the ZIP file and start `PhonoCrate.exe`. It requires 64-bit Windows 10 or 11.
3. If Windows warns about an unknown app, click “More info”, then “Run anyway”. The program is not signed.

The [manual](Anleitung/en.md) is also in the ZIP file, as well as in [French](Anleitung/fr.md), [Spanish](Anleitung/es.md) and [Maltese](Anleitung/mt.md). The SHA-256 checksum is listed with every release.

### Privacy and code signing policy

PhonoCrate has no telemetry. The [privacy policy](Datenschutz/en.md) lists which data is sent where for track data, covers and updates. Rules for signed releases: [Code signing policy](CODE_SIGNING_POLICY.md).

## Entwicklung

Voraussetzung ist das .NET-10-SDK, für die Tests auch ffmpeg.

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/DvdSicherung.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe
    Setup/paket.sh 0.15.4 ausgabe fertig    # ZIP und Setup, unter Linux mit nsis und zip

Anleitung: [Deutsch](LIESMICH.md) · [English](Anleitung/en.md) · [Français](Anleitung/fr.md) · [Español](Anleitung/es.md) · [Malti](Anleitung/mt.md) · [Änderungen](CHANGELOG.md)

Eine neue Versionsnummer in `src/PhonoCrate.App/PhonoCrate.App.csproj` und `src/PhonoCrate.Core/Online.cs` auf `main` genügt: GitHub testet, baut und stellt die Version bereit.

### Texte und Sprachen

Im Quellcode steht jeder Text auf Deutsch in `T("…")`, im XAML in `{d:T '…'}`. Die Übersetzungen liegen in `src/PhonoCrate.Core/Sprachen/*.json`, Schlüssel ist der deutsche Text. Fehlt eine Übersetzung, nennt der Test `JedeSpracheIstVollständig` sie. Eine weitere Sprache braucht eine neue Datei dort und einen Eintrag in `Texts.Languages`.

## Lizenz / Licence

Copyright © 2026 SPoA.app

Licensed under the EUPL, version 1.2 ([LICENSE.txt](LICENSE.txt), [alle EU-Sprachen / all EU languages](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)).

Der Ordner [`Lizenzen`](Lizenzen) nennt alle mitgelieferten Bausteine. / The folder [`Lizenzen`](Lizenzen) lists all bundled components.
