#!/bin/sh
# Stellt aus einem veröffentlichten Stand das ZIP und das Setup-Programm zusammen.
# Aufruf aus dem Projektordner: Setup/paket.sh <Version> <Ordner mit PhonoCrate.exe> <Zielordner>
set -e
ziel=$(mkdir -p "$3" && cd "$3" && pwd)
p="$ziel/paket/PhonoCrate"
rm -rf "$ziel/paket"
mkdir -p "$p"
cp "$2/PhonoCrate.exe" "$p/"
cp LIESMICH.md "$p/Anleitung.md"
for f in Anleitung/*.md; do cp "$f" "$p/Anleitung-$(basename "$f")"; done
cp CHANGELOG.md "$p/Changelog.md"
cp LICENSE.txt "$p/"
cp -r Lizenzen Datenschutz "$p/"
# Das Programm nimmt mitgelieferte Sprachdateien nur, wenn sie zu seiner Version gehören.
mkdir -p "$p/Sprachen"
for f in src/PhonoCrate.Core/Sprachen/*.json; do sed "1s/{/{\n  \"@Version\": \"$1\",/" "$f" > "$p/Sprachen/$(basename "$f")"; done
# Das Setup zeigt den Datenschutzhinweis als reinen Text und erkennt UTF-8 nur mit Kennung am Dateianfang.
t="$ziel/paket/datenschutz"
mkdir -p "$t"
for f in Datenschutz/*.md; do { printf '\357\273\277'; sed '1,2d;s/^- /• /;s/$/\r/' "$f"; } > "$t/$(basename "$f" .md).txt"; done
rm -f "$ziel/PhonoCrate-$1-win-x64.zip"
(cd "$ziel/paket" && zip -qr "$ziel/PhonoCrate-$1-win-x64.zip" PhonoCrate)
makensis -V2 -WX "-DVERSION=$1" "-DPAKET=$p" "-DDATENSCHUTZORDNER=$t" "-DAUSGABE=$ziel/PhonoCrate-$1-Setup.exe" Setup/PhonoCrate.nsi
