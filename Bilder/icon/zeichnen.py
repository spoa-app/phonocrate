#!/usr/bin/env python3
"""Zeichnet das Icon von PhonoCrate: eine CD in der Kiste.

    python3 Bilder/icon/zeichnen.py AUSGABE        (braucht Pillow)

Schreibt icon.svg, icon-klein.svg, icon-1024.png und phonocrate.ico nach AUSGABE.
Bis 24 Pixel gilt die kleine Fassung: ohne Lichtstreifen, mit größerem Loch und Griff.
Entworfen am 2026-12-28 für PhonoCrate mit Unterstützung einer KI (Claude von Anthropic), ohne fremde Vorlage.
"""
import io, math, pathlib, struct, sys
from PIL import Image, ImageDraw

PETROL, ORANGE, HELL, BLAU = "#12405a", "#f4a259", "#eef4f6", "#8fd0f0"
GROESSEN = [16, 20, 24, 32, 40, 48, 64, 128, 256]
# Alle Maße auf einer Fläche von 256 x 256.
GROSS = dict(ecke=56, cd=(128, 100, 76), loch=19, streifen=(225, 255), kiste=(32, 126, 224, 222, 12, 12), griff=(92, 150, 164, 172))
KLEIN = dict(ecke=48, cd=(128, 100, 82), loch=26, streifen=None, kiste=(24, 128, 232, 232, 12, 12), griff=(88, 160, 168, 192))


def kiste(k):
    """Ecken der Kiste: oben breit, unten um `schraeg` schmaler und mit `rund` abgerundet. Je Rundung Anfang, Ecke, Ende."""
    l, o, r, u, schraeg, rund = k
    f = rund * schraeg / (u - o)
    return (l, o), (r, o), ((r - schraeg + f, u - rund), (r - schraeg, u), (r - schraeg - rund, u)), ((l + schraeg + rund, u), (l + schraeg, u), (l + schraeg - f, u - rund))


def svg(m):
    x, y, r = m["cd"]
    punkt = lambda w: f"{x + r * math.cos(math.radians(w)):.2f} {y + r * math.sin(math.radians(w)):.2f}"
    streifen = f'<path d="M{x} {y}L{punkt(m["streifen"][0])}A{r} {r} 0 0 1 {punkt(m["streifen"][1])}Z" fill="{BLAU}"/>\n' if m["streifen"] else ""
    a, b, c, d = kiste(m["kiste"])
    bogen = lambda e: "L{:g} {:g}Q{:g} {:g} {:g} {:g}".format(*e[0], *e[1], *e[2])
    gl, go, gr, gu = m["griff"]
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">
<rect width="256" height="256" rx="{m["ecke"]}" fill="{PETROL}"/>
<circle cx="{x}" cy="{y}" r="{r}" fill="{HELL}"/>
{streifen}<circle cx="{x}" cy="{y}" r="{m["loch"]}" fill="{PETROL}"/>
<path d="M{a[0]} {a[1]}H{b[0]}{bogen(c)}{bogen(d)}Z" fill="{ORANGE}"/>
<rect x="{gl}" y="{go}" width="{gr - gl}" height="{gu - go}" rx="{(gu - go) / 2:g}" fill="{PETROL}"/>
</svg>
'''


def bild(m, n):
    """Zeichnet achtfach größer und verkleinert dann, das glättet die Kanten."""
    s = max(8 * n, 2048) if n <= 256 else 4 * n
    s = s // n * n
    f = s / 256
    k = lambda *w: [v * f for v in w]
    i = Image.new("RGB", (s, s), PETROL)
    z = ImageDraw.Draw(i)
    x, y, r = m["cd"]
    kreis = lambda r: k(x - r, y - r, x + r, y + r)
    z.ellipse(kreis(r), fill=HELL)
    if m["streifen"]: z.pieslice(kreis(r), *m["streifen"], fill=BLAU)
    z.ellipse(kreis(m["loch"]), fill=PETROL)
    a, b, *ecken = kiste(m["kiste"])
    punkte = [a, b]
    for p, q, e in ecken:
        punkte += [tuple((1 - t) ** 2 * p[j] + 2 * t * (1 - t) * q[j] + t * t * e[j] for j in (0, 1)) for t in (h / 24 for h in range(25))]
    z.polygon([(px * f, py * f) for px, py in punkte], fill=ORANGE)
    gl, go, gr, gu = m["griff"]
    z.rounded_rectangle(k(gl, go, gr, gu), (gu - go) / 2 * f, fill=PETROL)
    maske = Image.new("L", (s, s))
    ImageDraw.Draw(maske).rounded_rectangle((0, 0, s - 1, s - 1), m["ecke"] * f, fill=255)
    i = i.resize((n, n), Image.Resampling.BOX)
    i.putalpha(maske.resize((n, n), Image.Resampling.BOX))
    return i


def fassung(n): return KLEIN if n <= 24 else GROSS


def ico(ziel, groessen):
    """Bis 128 Pixel als Bitmap, weil das Setup (NSIS) dort kein PNG versteht, 256 als PNG."""
    teile = []
    for n in groessen:
        i = bild(fassung(n), n)
        if n == 256:
            puffer = io.BytesIO()
            i.save(puffer, "PNG")
            teile.append(puffer.getvalue())
        else:
            farben = i.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes("raw", "BGRA")
            breite = (n + 31) // 32 * 4
            alpha = i.getchannel("A").transpose(Image.Transpose.FLIP_TOP_BOTTOM).load()
            maske = b"".join(sum(1 << (breite * 8 - 1 - x) for x in range(n) if alpha[x, y] == 0).to_bytes(breite, "big") for y in range(n))
            teile.append(struct.pack("<IiiHHIIiiII", 40, n, 2 * n, 1, 32, 0, len(farben) + len(maske), 0, 0, 0, 0) + farben + maske)
    kopf, ort = struct.pack("<HHH", 0, 1, len(teile)), 6 + 16 * len(teile)
    for n, t in zip(groessen, teile):
        kopf += struct.pack("<BBBBHHII", n % 256, n % 256, 0, 0, 1, 32, len(t), ort)
        ort += len(t)
    ziel.write_bytes(kopf + b"".join(teile))


if __name__ == "__main__":
    if len(sys.argv) != 2: sys.exit(__doc__)
    aus = pathlib.Path(sys.argv[1])
    aus.mkdir(parents=True, exist_ok=True)
    (aus / "icon.svg").write_text(svg(GROSS), "utf-8")
    (aus / "icon-klein.svg").write_text(svg(KLEIN), "utf-8")
    bild(GROSS, 1024).save(aus / "icon-1024.png")
    ico(aus / "phonocrate.ico", GROESSEN)
