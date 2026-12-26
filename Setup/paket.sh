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
for l in en fr es mt; do cp "Anleitung/$l.md" "$p/Anleitung-$l.md"; done
cp CHANGELOG.md "$p/Changelog.md"
cp LICENSE.txt "$p/"
cp -r Lizenzen "$p/"
rm -f "$ziel/PhonoCrate-$1-win-x64.zip"
(cd "$ziel/paket" && zip -qr "$ziel/PhonoCrate-$1-win-x64.zip" PhonoCrate)
makensis -V2 -WX "-DVERSION=$1" "-DPAKET=$p" "-DAUSGABE=$ziel/PhonoCrate-$1-Setup.exe" Setup/PhonoCrate.nsi
