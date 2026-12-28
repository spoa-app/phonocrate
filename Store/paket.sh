#!/bin/sh
# Baut das Windows-Paket (MSIX) zum Ausprobieren, noch ohne Store-Konto und ohne Signatur.
# Aufruf aus dem Projektordner: Store/paket.sh <Version> <Zielordner>
# MAKEAPPX nennt den Aufruf von makeappx.exe aus dem Windows SDK, unter Linux zum Beispiel "wine /pfad/makeappx.exe".
set -e
# Git Bash unter Windows nennt mit -W den Pfad so, wie ihn auch dotnet versteht.
ziel=$(mkdir -p "$2" && cd "$2" && { pwd -W 2>/dev/null || pwd; })
p="$ziel/inhalt"
rm -rf "$p"
dotnet publish src/PhonoCrate.App -r win-x64 -c Release -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -o "$p"
cp -r Store/Bilder LICENSE.txt Lizenzen Datenschutz "$p/"
# Ohne diese Kennung im Herausgeber nimmt Windows kein unsigniertes Paket an. Im Store gelten die Werte aus dem Partner Center.
sed -e "s/@VERSION@/$1/;s/@NAME@/PhonoCrate.Test/;s/@ANZEIGE@/PhonoCrate Test/;s/@ANZEIGEHERAUSGEBER@/PhonoCrate/" \
  -e "s/@HERAUSGEBER@/CN=PhonoCrate, OID.2.25.311729368913984317654407730594956997722=1/" Store/AppxManifest.xml > "$p/AppxManifest.xml"
(cd "$ziel" && eval "${MAKEAPPX:-makeappx.exe}" pack /o /d inhalt /p "PhonoCrate-$1-Test.msix")
