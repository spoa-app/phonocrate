![PhonoCrate: your CDs as FLAC and MP3, checked track by track](Bilder/titel.png)

**English** · [Deutsch](README.de.md)

[![Latest version](https://img.shields.io/github/v/release/spoa-app/phonocrate?label=version)](../../releases/latest) [![Tests](https://github.com/spoa-app/phonocrate/actions/workflows/version.yml/badge.svg?branch=main)](../../actions/workflows/version.yml) [![Licence: EUPL 1.2](https://img.shields.io/badge/licence-EUPL%201.2-blue)](LICENSE.txt)

PhonoCrate is a free Windows program for turning a shelf of audio CDs into a tidy music collection. It recognises the CD, fetches titles and cover, reads every track twice, compares the result with other people's copies and saves FLAC, MP3 or both.

**[Download for Windows 10 and 11 (64-bit)](../../releases/latest)** · [Website](https://phonocrate.com/) · [Manual](Anleitung/en.md)

## From CD to file

![Main window with four finished tracks, confirmed by at least 12 other copies](Bilder/cd-en.png)

1. **Recognise:** MusicBrainz and, if you wish, GnuDB supply the track data, the Cover Art Archive the cover. If the match is uncertain, PhonoCrate asks instead of guessing.
2. **Read:** Every track is read twice. If the passes differ, that part is read again.
3. **Compare:** The checksum is compared with the CUETools database, and you see how many other copies contain the same data.
4. **Save:** Tags, cover and file names follow your pattern. Then the CD is ejected.

For moving boxes full of CDs there is **batch mode**: insert one after the other without being asked anything. Unclear CDs go to a list that you complete later, mostly without needing the CD again.

## Your collection

![Collection window with search, filters and six sample albums](Bilder/sammlung-en.png)

- **Search and tidy up:** find parts of words in title, artist, album, genre and year, and see at a glance where a cover, year or genre is missing
- **Edit tags and covers** for one or many albums, with a preview of every change; search online for a missing cover right at the album
- **Albums with several CDs** appear as one album, with shared or separate folders; a CD saved in parts can be merged
- **Unify artist names:** find different spellings such as AC-DC and ACDC and make them the same
- **Import old music folders:** files are copied, renamed and checked for duplicates. The originals stay, unless you have them deleted after a verified copy
- **Sort out duplicates:** see versions side by side with their quality and decide what stays; one version is always kept, and deleting asks first, also on network drives
- **Classical, film music, audiobooks, nature sounds and sound effects** are recognised and can have folders of their own; you can add areas yourself, with keywords for recognition
- **Listen to your music:** play albums, tracks and playlists, with a queue, crossfade and even volume, without changing the files; the Auto-DJ picks the track with the best matching tempo and mixes on the beat, and two decks with crossfader, waveforms and beat matching let you mix yourself
- **Lists and playlists:** export the collection as PDF or Excel table, build playlists by hand or by rules
- **Back up to another drive,** by hand or on a schedule, and every copy is read back
- **Transfer to a player** with its own storage, such as the Bluesound Vault

The interface is available in 48 languages, including all 24 official languages of the EU, the manual in English, German, French, Spanish, Italian, Portuguese and Maltese. The screenshots show the demo mode with invented albums.

## Install

1. Download `PhonoCrate-…-Setup.exe` from [Releases](../../releases/latest) and start it. Administrator rights are not needed. To run without installing, extract the ZIP file and start `PhonoCrate.exe`.
2. If Windows warns about an unknown app, click “More info”, then “Run anyway”. The program is not signed yet. The SHA-256 checksum is listed with every release.

No CD at hand? `PhonoCrate.exe --demo` simulates one.

## Good to know

- **DVDs:** Unprotected DVDs can be backed up as MP4 or ISO. Copy protection is detected and reported, not bypassed. This part is new and has had little testing so far.
- **AccurateRip** is not built in, because it requires permission from its operators.
- **Privacy:** There is no telemetry. The [privacy policy](Datenschutz/en.md) lists which data is sent where. See also the [code signing policy](CODE_SIGNING_POLICY.md).

Something not working, or an idea? [Open an issue](../../issues), in English or German.

## Development

You need the .NET 10 SDK, and ffmpeg for the tests.

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet test tests/DvdSicherung.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe
    Setup/paket.sh 0.58.0 ausgabe fertig    # ZIP and setup, on Linux with nsis and zip

A new version number in `src/PhonoCrate.App/PhonoCrate.App.csproj` and `src/PhonoCrate.Core/Online.cs` on `main` is enough: GitHub tests, builds and publishes the release. The [changelog](CHANGELOG.md) is in German.

**Texts and languages:** In the source code every text is written in German as `T("…")`, in XAML as `{d:T '…'}`. The translations are in `src/PhonoCrate.Core/Sprachen/*.json`, keyed by the German text. If one is missing, the test `JedeSpracheIstVollständig` names it. Another language needs a new file there, an entry in `Texts.BuiltIn`, and a file for the setup in `Setup/Sprachen` with a line in `Setup/PhonoCrate.nsi`. Corrections by native speakers are very welcome.

## Licence

Copyright © 2026 SPoA.app

PhonoCrate is open source under the EUPL 1.2. You may freely use, modify and share it under the terms of that licence. You use it at your own risk. There is no warranty, and liability is excluded to the extent permitted by law.

Licensed under the EUPL, version 1.2 ([LICENSE.txt](LICENSE.txt), [all EU languages](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). The folder [`Lizenzen`](Lizenzen) lists all bundled components.
