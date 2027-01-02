#!/usr/bin/env python3
"""Baut die Webseite in allen Sprachen.

    python3 Webseite/bauen.py AUSGABE VERSION [--entwurf]

Der Anbieter steht als JSON in der Umgebungsvariable WEB_ANBIETER, bei GitHub ein Secret, damit er nicht im Quellcode landet: {"name": "…", "anschrift": ["…", "…"], "mail": "…"}.
Fehlt sie, bricht der Bau ab, damit die Seite nie ohne Impressum online geht. --entwurf baut sie trotzdem.
"""
import base64, hashlib, html, json, os, pathlib, re, secrets, shutil, sys

HIER = pathlib.Path(__file__).parent
# Die einzige Stelle mit der Hauptadresse. Andere Domains, die auf denselben Ordner zeigen, leiten dorthin weiter.
ADRESSE = "https://phonocrate.com/"
GIT = "https://github.com/spoa-app/phonocrate"
SPRACHEN = ["en", "de", "fr", "es", "it", "pt", "mt"]


def fassung(muster, l):
    """Datei des Programms in dieser Sprache. Gibt es sie noch nicht, die englische."""
    return muster.format(l) if (HIER.parent / muster.format(l)).exists() else muster.format("en")


ANLEITUNG = {l: "LIESMICH.md" if l == "de" else fassung("Anleitung/{}.md", l) for l in SPRACHEN}
SEITEN = {"start": "", "datenschutz": "privacy/", "impressum": "legal/"}
e = html.escape


def link(ziel, text): return f'<a href="{e(ziel)}">{text}</a>'


def anbieter():
    """Liest WEB_ANBIETER. Die Meldungen nennen nie den Inhalt, denn die Protokolle bei GitHub sind öffentlich."""
    roh = os.environ.get("WEB_ANBIETER", "").strip()
    if not roh: return None
    try: a = json.loads(roh)
    except ValueError: sys.exit('WEB_ANBIETER ist kein gültiges JSON. Erwartet wird {"name": "…", "anschrift": ["…", "…"], "mail": "…"}.')
    text = lambda x: isinstance(x, str) and x.strip() and "…" not in x
    if not isinstance(a, dict): sys.exit("WEB_ANBIETER muss mit { beginnen und mit } enden.")
    if not text(a.get("name")): sys.exit("WEB_ANBIETER: name fehlt.")
    if not isinstance(a.get("anschrift"), list) or len(a["anschrift"]) < 2 or not all(map(text, a["anschrift"])): sys.exit("WEB_ANBIETER: anschrift muss eine Liste aus Straße und Ort sein.")
    if not text(a.get("mail")) or not re.fullmatch(r"[^@\s]+@[^@\s]+\.[^@\s]+", a["mail"]): sys.exit("WEB_ANBIETER: mail ist keine E-Mail-Adresse.")
    return a


def geschuetzt(zeilen, mail=False):
    """Absatz, den Menschen normal lesen, einfache Sammelprogramme aber nicht: Im Quelltext steht er nur verschlüsselt, das Skript auf der Seite setzt ihn ein.
    Ohne JavaScript erscheint er aus einzelnen Zeichen, zwischen denen unsichtbare falsche stehen."""
    schluessel = secrets.token_bytes(16)
    daten = base64.b64encode(schluessel + bytes(b ^ schluessel[i % 16] for i, b in enumerate("\n".join(zeilen).encode()))).decode()
    falsch = lambda: "".join(secrets.choice("abcdefghiklmnoprstu0123456789@.") for _ in range(1 + secrets.randbelow(3)))
    zeichen = lambda z: "".join(f'&#{ord(c)};<i class="z" aria-hidden="true">{falsch()}</i>' for c in z)
    return f'<p data-a="{daten}"{" data-m" if mail else ""}></p><noscript><p>{"<br>".join(map(zeichen, zeilen))}</p></noscript>'


ZEIGEN = """<script>for(const p of document.querySelectorAll('[data-a]')){const b=Uint8Array.from(atob(p.dataset.a),c=>c.charCodeAt(0)),t=new TextDecoder().decode(b.slice(16).map((x,i)=>x^b[i%16]));let z=p;if('m'in p.dataset){z=document.createElement('a');z.href='mail'+'to:'+t;p.append(z)}t.split('\\n').forEach((x,i)=>{if(i)z.append(document.createElement('br'));z.append(x)})}</script>"""

# Wer sich so meldet, bekommt das Impressum nicht. Cubot ist ein Hersteller von Handys.
BOTS = r"^-?$|(?<!cu)bot|crawl|spider|slurp|scrap|archive|headless|curl|wget|python|httpx|aiohttp|okhttp|go-http|libwww|perl|php|ruby|java/|axios|node-fetch|undici|gpt|openai|claude|anthropic|perplexity|bytedance|facebookexternal|meta-external"


def bauen(aus, version, entwurf):
    T = {l: json.loads((HIER / "texte" / f"{l}.json").read_text("utf-8")) for l in SPRACHEN}
    for l in SPRACHEN:
        if T[l].keys() != T["de"].keys(): sys.exit(f"{l}.json: andere Schlüssel als de.json: {T[l].keys() ^ T['de'].keys()}")
    betreiber = anbieter()
    if not betreiber and not entwurf: sys.exit("WEB_ANBIETER fehlt: Ohne Impressum wird nicht gebaut.")
    shutil.copytree(HIER / "statisch", aus, dirs_exist_ok=True)
    shutil.copy(HIER.parent / "Bilder/icon/icon.svg", aus / "icon.svg")
    # Browser merken sich lange, dass ein Icon fehlte oder wie es aussah. Eine neue Adresse je Fassung umgeht das.
    marke = hashlib.sha256((aus / "favicon.ico").read_bytes() + (aus / "icon.svg").read_bytes()).hexdigest()[:8]
    # Die Vorschau hat keinen Server, der Ordnern ihre index.html zuordnet.
    index = "index.html" if entwurf else ""
    pfad = lambda l, s: ("" if l == "en" else l + "/") + SEITEN[s]
    kiste = (HIER / "kiste.svg").read_text("utf-8")
    for l in SPRACHEN:
        t = T[l]
        for s in SEITEN:
            hoch = "../" * pfad(l, s).count("/")
            zu = lambda sprache, seite: (hoch + pfad(sprache, seite) + index) or "./"
            datei = fassung("Datenschutz/{}.md", l)
            programm = f"{GIT}/blob/main/{datei}"
            # Zusatz „(englisch)“, solange es im Programm diese Sprache nicht gibt.
            zusatz = lambda datei: "" if l == "en" or "en." not in datei else t["englisch"]
            wahl = "".join(f'<li><a href="{zu(x, s)}" lang="{x}" hreflang="{x}"{" aria-current=page" if x == l else ""}>{T[x]["name"]}</a></li>' for x in SPRACHEN)
            oben = f'<div class="oben"><a class="marke" href="{zu(l, "start")}"><img src="{hoch}icon.png" alt="" width="34" height="34">PhonoCrate</a><nav aria-label="{e(t["sprachwahl"])}"><ul class="sprachen">{wahl}</ul></nav></div>'
            if s == "start": titel, inhalt = t["titel"], start(t, l, version, hoch, oben, kiste, programm, zusatz(datei), zu(l, "impressum"))
            elif s == "datenschutz":
                titel = t["ds"][0]
                ersatz = {"github": link("https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement", e(t["github"])),
                          "impressum": link(zu(l, "impressum"), e(t["impressum"])), "programm": link(programm, e(t["programmdatenschutz"] + zusatz(datei))),
                          "hoster": link("https://all-inkl.com/datenschutzinformationen/", "ALL-INKL.COM – Neue Medien Münnich") + ", Hauptstraße 68, 02742 Friedersdorf"}
                inhalt = "".join((f"<h2>{e(h)}</h2>" if h else "") + f"<p>{e(p).format(**ersatz)}</p>" for h, p in t["ds"][1])
            else:
                titel = t["imp"][0]
                _, gesetz, kontakt, melden, mehr = t["imp"]
                wer = (geschuetzt([betreiber["name"], *betreiber["anschrift"]]), geschuetzt([betreiber["mail"]], mail=True)) if betreiber else (f'<p class="hinweis">{e(t["fehlt"])}</p>', "")
                inhalt = (f"<h2>{e(gesetz)}</h2>{wer[0]}<h2>{e(kontakt)}</h2>{wer[1]}<p>{e(melden).format(github=link(GIT + '/issues', 'GitHub'))}</p>"
                          + "".join(f"<h2>{e(h)}</h2><p>{e(p)}</p>" for h, p in mehr) + (ZEIGEN if betreiber else ""))
            if s != "start": inhalt = f'<header class="band kopf">{oben}<h1 id="inhalt" tabindex="-1">{e(titel)}</h1></header><main class="band text">{inhalt}</main>'
            fuss = [(zu(l, x), t[x]) for x in SEITEN if x != s] + [(f"{GIT}/blob/main/{ANLEITUNG[l]}", t["anleitung"] + zusatz(ANLEITUNG[l])), (f"{GIT}/blob/main/CHANGELOG.md", t["aenderungen"]), (f"{GIT}/issues", t["fehler"]), (GIT, "GitHub")]
            inhalt += f'<footer class="band fuss"><ul>{"".join(f"<li>{link(z, e(x))}</li>" for z, x in fuss)}</ul><p>{e(t["lizenz"])}</p></footer>'
            andere = "".join(f'<link rel="alternate" hreflang="{x}" href="{ADRESSE}{pfad(x, s)}">' for x in SPRACHEN) + f'<link rel="alternate" hreflang="x-default" href="{ADRESSE}{pfad("en", s)}">'
            suche = '<meta name="robots" content="noindex,noarchive,nosnippet">' if s == "impressum" or entwurf else ""
            # Nur auf der englischen Startseite und nur, wenn jemand von außen kommt: sonst ließe sich Englisch nicht wählen.
            weiter = f"<script>{{const l=(navigator.language||'').slice(0,2);if(!document.referrer.startsWith(location.origin+'/')&&{json.dumps([x for x in SPRACHEN if x != 'en'])}.includes(l))location.replace(l+'/')}}</script>" if s == "start" and l == "en" and not entwurf else ""
            seite = f'''<!DOCTYPE html>
<html lang="{l}">
<head>
<meta charset="utf-8">{weiter}
<title>{e(titel if s == "start" else titel + " – PhonoCrate")}</title>
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="description" content="{e(t["beschreibung"])}">{suche}
<link rel="canonical" href="{ADRESSE}{pfad(l, s)}">{andere}
<meta property="og:title" content="{e(titel)}"><meta property="og:description" content="{e(t["beschreibung"])}"><meta property="og:type" content="website"><meta property="og:url" content="{ADRESSE}{pfad(l, s)}"><meta property="og:image" content="{ADRESSE}vorschau.png">
<link rel="icon" href="{hoch}favicon.ico?{marke}" sizes="32x32"><link rel="icon" href="{hoch}icon.svg?{marke}" type="image/svg+xml"><link rel="apple-touch-icon" href="{hoch}icon.png?{marke}"><link rel="stylesheet" href="{hoch}seite.css">
</head>
<body>
<a class="sprung" href="#inhalt">{e(t["sprung"])}</a>
{inhalt}
</body>
</html>
'''
            ordner = aus / pfad(l, s)
            ordner.mkdir(parents=True, exist_ok=True)
            (ordner / "index.html").write_text(seite, "utf-8")
    if not entwurf:
        name = ADRESSE.split("/")[2]
        # Ausgenommen ist der Ordner, über den Let's Encrypt die Zertifikate der anderen Domains erneuert.
        (aus / ".htaccess").write_text(f"""RewriteEngine On
RewriteCond %{{REQUEST_URI}} !^/\\.well-known/
RewriteCond %{{HTTP_HOST}} !^{re.escape(name)}$ [NC,OR]
RewriteCond %{{HTTPS}} !=on
RewriteRule ^(.*)$ {ADRESSE}$1 [R=301,L,NE]
RewriteCond %{{HTTP_USER_AGENT}} "{BOTS}" [NC]
RewriteRule ^([a-z][a-z]/)?legal(/|$) - [F]
""", "utf-8")
        (aus / "sitemap.xml").write_text('<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">'
            + "".join(f"<url><loc>{ADRESSE}{pfad(l, s)}</loc></url>" for l in SPRACHEN for s in ("start", "datenschutz")) + "</urlset>\n", "utf-8")


def start(t, l, version, hoch, oben, kiste, programm, zusatz, impressum):
    f = f"{GIT}/releases/download/v{version}/PhonoCrate-{version}-"
    v = lambda x: e(x).replace("{v}", version)
    punkte = lambda a, aussen: "".join(f"<{aussen}><h3>{e(x)}</h3><p>{e(y)}</p></{aussen}>" for x, y in a)
    bildsprache = l if (HIER / f"statisch/cd-{l}.webp").exists() else "en"
    bild = lambda n, w, h, extra="": f'<figure class="bild"><img src="{hoch}{n}-{bildsprache}.webp" width="{w}" height="{h}" alt="{e(t["bild_" + n])}"{extra}><figcaption>{e(t["demo"])}</figcaption></figure>'
    return f'''<header class="band kopf">{oben}
<div class="held"><div><h1 id="inhalt" tabindex="-1">{e(t["h1"])}</h1><p>{e(t["unter"])}</p>
<div class="knoepfe"><a class="knopf" href="{f}Setup.exe">{e(t["laden"])}</a><a class="knopf leer" href="{GIT}">{e(t["quelle"])}</a></div>
<p class="klein">{v(t["version"])}</p>
<p class="wunsch">{e(t["wunsch"]).format(melden=link(GIT + "/issues", e(t["fehler"])), mail=link(impressum, e(t["wunsch_mail"])))}</p></div>{kiste}</div></header>
<main>
<section class="band"><div class="ablauf"><div><h2>{e(t["ablauf_h"])}</h2><ol>{punkte(t["ablauf"], "li")}</ol></div>{bild("cd", 1440, 1125)}</div></section>
<section class="band warm"><h2>{e(t["mehr_h"])}</h2><div class="liste">{punkte(t["mehr"], "div")}</div></section>
<section class="band"><div class="ablauf sammlung">{bild("sammlung", 1440, 969, ' loading="lazy"')}<div><h2>{e(t["sammlung_h"])}</h2>{"".join(f"<p>{e(x)}</p>" for x in t["sammlung"])}</div></div></section>
<section class="band"><div class="ehrlich"><h2>{e(t["ehrlich_h"])}</h2><dl>{"".join(f"<div><dt>{e(x)}</dt><dd>{e(y).replace('{programmdatenschutz}', link(programm, e(t['programmdatenschutz'] + zusatz)))}</dd></div>" for x, y in t["ehrlich"])}</dl></div></section>
<section class="band laden"><h2>{e(t["laden_h"])}</h2><ol>{"".join(f"<li>{v(x)}</li>" for x in t["schritte"])}</ol>
<div class="knoepfe"><a class="knopf" href="{f}Setup.exe">{e(t["laden"])}</a><a class="knopf leer" href="{f}win-x64.zip">{e(t["zip"])}</a></div></section>
</main>'''


if __name__ == "__main__":
    if len(sys.argv) < 3 or not re.fullmatch(r"\d+\.\d+\.\d+", sys.argv[2]): sys.exit(__doc__)
    bauen(pathlib.Path(sys.argv[1]), sys.argv[2], "--entwurf" in sys.argv)
