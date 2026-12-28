#!/bin/sh
# Baut zwei Windows-Pakete (MSIX): eins zum Ausprobieren ohne Store und eins für die Einreichung im Partner Center.
# Aufruf aus dem Projektordner: Store/paket.sh <Version> <Zielordner>
# MAKEAPPX und MAKEPRI nennen die Aufrufe von makeappx.exe und makepri.exe aus dem Windows SDK.
set -e
# Git Bash unter Windows nennt mit -W den Pfad so, wie ihn auch dotnet versteht.
ziel=$(mkdir -p "$2" && cd "$2" && { pwd -W 2>/dev/null || pwd; })
p="$ziel/inhalt"
rm -rf "$p"
dotnet publish src/PhonoCrate.App -r win-x64 -c Release -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -p:DebugType=none -o "$p"
cp -r Store/Bilder LICENSE.txt Lizenzen Datenschutz "$p/"
# Das Verzeichnis resources.pri sagt Windows, welches Bild für welche Größe gilt. Eigener Ordner, damit nur die Bilder hineinkommen.
rm -rf "$ziel/nurbilder"
mkdir "$ziel/nurbilder"
cp -r Store/Bilder "$ziel/nurbilder/"
(cd "$ziel" && eval "${MAKEPRI:-makepri.exe}" createconfig /o /cf pri.xml /dq de)
# Ohne diesen Abschnitt bleiben alle Größen in einer Datei, statt auf Zusatzpakete verteilt zu werden.
sed -i '/<packaging>/,/<\/packaging>/d' "$ziel/pri.xml"
# Der Store nimmt keine Versionen an, die mit 0 beginnen. Deshalb ist die erste Stelle dort um eins höher: 0.17.0 wird 1.17.0.0.
paketversion="$((${1%%.*} + 1)).${1#*.}.0"

# packen <Dateiname> <Paketname> <Anzeigename> <Herausgeber> <Anzeigename des Herausgebers>
packen() {
  sed -e "s/@VERSION@/$paketversion/;s/@NAME@/$2/;s/@ANZEIGE@/$3/;s/@HERAUSGEBER@/$4/;s/@ANZEIGEHERAUSGEBER@/$5/" Store/AppxManifest.xml > "$p/AppxManifest.xml"
  (cd "$ziel" && eval "${MAKEPRI:-makepri.exe}" new /o /pr nurbilder /cf pri.xml /mn 'inhalt\\AppxManifest.xml' /of 'inhalt\\resources.pri')
  (cd "$ziel" && eval "${MAKEAPPX:-makeappx.exe}" pack /o /d inhalt /p "$1")
}
# Ohne diese Kennung im Herausgeber nimmt Windows kein unsigniertes Paket an.
packen "PhonoCrate-$1-Test.msix" PhonoCrate.Test "PhonoCrate Test" "CN=PhonoCrate, OID.2.25.311729368913984317654407730594956997722=1" PhonoCrate
# Angaben aus dem Partner Center, Seite „Produktidentität“. Signiert wird erst durch den Store.
packen "PhonoCrate-$1-Store.msix" ABeGe.PhonoCrate PhonoCrate "CN=28FBE391-5B6F-4BBA-9E20-6BD108DFD6C7" ABeGe
