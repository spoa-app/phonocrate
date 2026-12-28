#!/bin/bash
# Lädt die gebaute Webseite auf den Webserver: Webseite/hochladen.sh AUSGABE
# Ohne AUSGABE wird nur die Verbindung geprüft.
#
# Aus der Umgebung: WEB_SERVER, WEB_BENUTZER, WEB_PASSWORT, WEB_ORDNER,
# WEB_PROTOKOLL (sftp oder ftps, das ist FTP mit Pflicht zur Verschlüsselung), WEB_PORT (leer: der übliche),
# WEB_SERVERSCHLUESSEL (nur sftp: öffentlicher Schlüssel des Servers, zum Beispiel "ssh-ed25519 AAAA…").
#
# Löscht nie etwas auf dem Server.
set -euo pipefail
ausgabe=${1:-}
fehlt=
for n in WEB_SERVER WEB_BENUTZER WEB_PASSWORT WEB_ORDNER; do [ -n "${!n:-}" ] || fehlt="$fehlt $n"; done
[ -z "$fehlt" ] || { echo "Es fehlt:$fehlt" >&2; exit 1; }
# Diese Werte landen in Befehlen von lftp.
[[ $WEB_SERVER =~ ^[A-Za-z0-9.-]+$ ]] || { echo "WEB_SERVER darf nur der Name des Servers sein, ohne sftp:// und ohne Ordner." >&2; exit 1; }
[[ ${WEB_PORT:-} =~ ^[0-9]*$ ]] || { echo "WEB_PORT ist keine Zahl." >&2; exit 1; }
for w in "$WEB_BENUTZER" "$WEB_ORDNER" "$ausgabe"; do
  [[ $w != *[\"\\]* && $w != *$'\n'* ]] || { echo "Benutzer und Ordner dürfen weder Anführungszeichen noch \\ enthalten." >&2; exit 1; }
done

tmp=$(mktemp -d)
trap 'rm -r -- "$tmp"' EXIT
case ${WEB_PROTOKOLL:-} in
  sftp)
    port=${WEB_PORT:-22}
    if [ -z "${WEB_SERVERSCHLUESSEL:-}" ]; then
      echo "WEB_SERVERSCHLUESSEL fehlt. Der Server meldet diese Schlüssel, bitte mit den Angaben des Hosters vergleichen:" >&2
      ssh-keyscan -p "$port" "$WEB_SERVER" 2>/dev/null | cut -d' ' -f2- | tee "$tmp/schluessel" >&2
      ssh-keygen -lf "$tmp/schluessel" >&2 || true
      exit 1
    fi
    name=$WEB_SERVER; [ "$port" = 22 ] || name="[$WEB_SERVER]:$port"
    while read -r zeile; do [ -z "$zeile" ] || echo "$name $zeile"; done <<< "$WEB_SERVERSCHLUESSEL" > "$tmp/bekannt"
    adresse=sftp://$WEB_SERVER:$port
    regeln="set sftp:auto-confirm no; set sftp:connect-program \"ssh -a -x -o StrictHostKeyChecking=yes -o GlobalKnownHostsFile=/dev/null -o UserKnownHostsFile=$tmp/bekannt\"" ;;
  ftps)
    adresse=ftp://$WEB_SERVER:${WEB_PORT:-21}
    # Leere Ordner sind kein Fehler: Sonst fragt lftp mit NLST nach, und darauf meldet ALL-INKL dann 450.
    regeln="set ftp:list-empty-ok yes; set ftp:ssl-force yes; set ftp:ssl-protect-data yes; set ftp:ssl-protect-list yes; set ssl:verify-certificate yes; set ssl:check-hostname yes" ;;
  *) echo "WEB_PROTOKOLL muss sftp oder ftps sein." >&2; exit 1 ;;
esac

if [ -z "$ausgabe" ]; then
  # ls statt cls: Bei einem leeren Ordner melden manche Server auf cls einen Fehler.
  aufgabe='ls > /dev/null; echo "Verbindung und Zielordner in Ordnung."'
else
  [ -f "$ausgabe/index.html" ] || { echo "In $ausgabe liegt keine gebaute Webseite." >&2; exit 1; }
  # Die Seiten zuletzt, damit sie nie auf Bilder zeigen, die noch fehlen.
  aufgabe="mirror -R --transfer-all --no-perms --exclude-glob *.html \"$ausgabe\" .; mirror -R --transfer-all --no-perms --include '([.]html|/)\$' \"$ausgabe\" .; echo Hochgeladen."
fi
LFTP_PASSWORD=$WEB_PASSWORT lftp --norc -c "set cmd:fail-exit yes; set net:max-retries 3; set net:timeout 20; $regeln; open --env-password -u \"$WEB_BENUTZER\" \"$adresse\"; cd \"$WEB_ORDNER\"; $aufgabe"
