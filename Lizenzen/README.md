# Lizenzen der mitgelieferten Bausteine / Licences of the bundled components

`PhonoCrate.exe` enthält diese Bausteine / contains these components:

| Baustein | Lizenz | Copyright | Quelle |
|---|---|---|---|
| TagLibSharp 2.3.0 | LGPL 2.1 (`LGPL-2.1.txt`) | 2006-2007 Brian Nickel, 2009-2020 weitere / others | https://github.com/mono/taglib-sharp |
| libsndfile, mit/with LAME, mpg123, FLAC, Ogg, Vorbis, Opus | LGPL 2.1 (`LGPL-2.1.txt`), BSD | siehe/see `libsndfile-Hinweise.md` | https://github.com/libsndfile/libsndfile |
| Avalonia 12.2.2 | MIT | 2013-2026 The AvaloniaUI Project | https://github.com/AvaloniaUI/Avalonia |
| MicroCom.Runtime 0.11.7 | MIT | 2021 Nikita Tsukanov | https://github.com/kekekeks/MicroCom |
| Tmds.DBus.Protocol 0.94.1 | MIT | Tom Deseyn | https://github.com/tmds/Tmds.DBus |
| SkiaSharp 3.119.4, HarfBuzzSharp 8.3.1.3 | MIT | Microsoft Corporation, Xamarin Inc. (`SkiaSharp-HarfBuzzSharp-Drittanbieter.txt`) | https://github.com/mono/SkiaSharp |
| ANGLE | BSD (`ANGLE.txt`) | The ANGLE Project Authors | https://github.com/google/angle |
| .NET 10, Microsoft.Data.Sqlite | MIT | .NET Foundation and Contributors (`NET-Drittanbieter.txt`) | https://github.com/dotnet |
| SQLitePCLRaw 2.1.14 | Apache 2.0 (`Apache-2.0.txt`) | 2014-2024 SourceGear, LLC | https://github.com/ericsink/SQLitePCL.raw |
| ZXing.Net 0.16.11 | Apache 2.0 (`Apache-2.0.txt`) | Michael Jahn, ZXing authors | https://github.com/micjahn/ZXing.Net |
| FlashCap 1.14.0 | Apache 2.0 (`Apache-2.0.txt`) | Kouji Matsui | https://github.com/kekyo/FlashCap |
| Chromaprint, Verfahren für Klangabdrücke, nach C# übertragen / algorithm ported to C# | MIT | 2010-2016 Lukas Lalinsky | https://github.com/acoustid/chromaprint |
| SQLite | gemeinfrei / public domain | | https://sqlite.org |

ffmpeg gehört nicht dazu. Es ist ein eigenständiges Programm (GPL 3), das PhonoCrate nur auf Wunsch herunterlädt.

PhonoCrate selbst steht unter der EUPL 1.2 (`LICENSE.txt`). / PhonoCrate itself is licensed under the EUPL 1.2 (`LICENSE.txt`).

TagLibSharp und libsndfile werden unverändert benutzt und dürfen durch eigene Fassungen ersetzt werden: Bibliothek austauschen und das Programm aus dem Quellcode neu bauen. Rückentwicklung zur Fehlersuche bei solchen Änderungen ist erlaubt. Den Quellcode beider Bibliotheken gibt es unter den genannten Adressen. Mindestens drei Jahre nach jeder Version schickt ihn SPoA.app auf Anfrage auch selbst, höchstens zum Selbstkostenpreis; dafür genügt ein Eintrag unter https://github.com/spoa-app/phonocrate/issues.

TagLibSharp and libsndfile are used unmodified and may be replaced with your own versions: swap the library and rebuild the program from source. Reverse engineering for debugging such modifications is permitted. The source code of both libraries is available at the addresses above. For at least three years after each release, SPoA.app will also provide it on request, for no more than the cost of distribution; open an issue at https://github.com/spoa-app/phonocrate/issues.

## MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
