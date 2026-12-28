#!/usr/bin/env python3
"""Zeichnet das Icon von PhonoCrate: eine CD in der Kiste.

    python3 Bilder/icon/zeichnen.py AUSGABE        (braucht Pillow)

Schreibt icon.svg, icon-klein.svg, icon-1024.png und phonocrate.ico nach AUSGABE.
Bis 24 Pixel gilt die kleine Fassung: weniger Lichtstreifen, größeres Loch und größerer Griff.
Entworfen am 2026-12-28 für PhonoCrate mit Unterstützung einer KI (Claude von Anthropic), ohne fremde Vorlage.
"""
import io, math, pathlib, struct, sys
from PIL import Image, ImageDraw

# Farbverläufe von oben nach unten.
GRUND, KISTE, CD = ("#1a66cc", "#082f80"), ("#ffa51f", "#ff6400"), ("#ffffff", "#d5e9fb")
RAND, LOCH, GRIFF = "#ffd04d", "#1250a8", "#702300"
# Lichtstreifen auf der CD: von, bis (Grad), Farbe.
STREIFEN = [(205, 222, "#ffe14a"), (222, 239, "#ff5ea8"), (239, 258, "#22c8ff"), (322, 346, "#95e6ff")]
GROESSEN = [16, 20, 24, 32, 40, 48, 64, 128, 256]
# Alle Maße auf einer Fläche von 256 x 256.
GROSS = dict(ecke=56, cd=(128, 100, 76), ring=28, loch=19, streifen=STREIFEN, kiste=(32, 126, 224, 222, 12, 12), rand=15, griff=(92, 156, 164, 178))
KLEIN = dict(ecke=48, cd=(128, 100, 82), ring=0, loch=26, streifen=[(205, 239, "#ff5ea8"), (239, 270, "#22c8ff")], kiste=(24, 128, 232, 232, 12, 12), rand=16, griff=(88, 164, 168, 192))


def kiste(k):
    """Ecken der Kiste: oben breit, unten um `schraeg` schmaler und mit `rund` abgerundet. Je Rundung Anfang, Ecke, Ende."""
    l, o, r, u, schraeg, rund = k
    f = rund * schraeg / (u - o)
    return (l, o), (r, o), ((r - schraeg + f, u - rund), (r - schraeg, u), (r - schraeg - rund, u)), ((l + schraeg + rund, u), (l + schraeg, u), (l + schraeg - f, u - rund))


def rand(m):
    """Heller Streifen am oberen Rand der Kiste."""
    l, o, r, u, schraeg, _ = m["kiste"]
    f = m["rand"] * schraeg / (u - o)
    return [(l, o), (r, o), (r - f, o + m["rand"]), (l + f, o + m["rand"])]


def svg(m):
    x, y, r = m["cd"]
    punkt = lambda w: f"{x + r * math.cos(math.radians(w)):.2f} {y + r * math.sin(math.radians(w)):.2f}"
    verlauf = lambda n, f: f'<linearGradient id="{n}" x2="0" y2="1"><stop stop-color="{f[0]}"/><stop offset="1" stop-color="{f[1]}"/></linearGradient>'
    streifen = "".join(f'<path d="M{x} {y}L{punkt(v)}A{r} {r} 0 0 1 {punkt(b)}Z" fill="{f}"/>\n' for v, b, f in m["streifen"])
    ring = f'<circle cx="{x}" cy="{y}" r="{m["ring"]}" fill="#fff"/>\n' if m["ring"] else ""
    a, b, c, d = kiste(m["kiste"])
    bogen = lambda e: "L{:g} {:g}Q{:g} {:g} {:g} {:g}".format(*e[0], *e[1], *e[2])
    gl, go, gr, gu = m["griff"]
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">
<defs>{verlauf("g", GRUND)}{verlauf("k", KISTE)}{verlauf("c", CD)}</defs>
<rect width="256" height="256" rx="{m["ecke"]}" fill="url(#g)"/>
<circle cx="{x}" cy="{y}" r="{r}" fill="url(#c)"/>
{streifen}{ring}<circle cx="{x}" cy="{y}" r="{m["loch"]}" fill="{LOCH}"/>
<path d="M{a[0]} {a[1]}H{b[0]}{bogen(c)}{bogen(d)}Z" fill="url(#k)"/>
<path d="M{"L".join(f"{px:g} {py:g}" for px, py in rand(m))}Z" fill="{RAND}"/>
<rect x="{gl}" y="{go}" width="{gr - gl}" height="{gu - go}" rx="{(gu - go) / 2:g}" fill="{GRIFF}"/>
</svg>
'''


def bild(m, n):
    """Zeichnet mehrfach größer und verkleinert dann, das glättet die Kanten."""
    s = (max(8 * n, 2048) if n <= 256 else 4 * n) // n * n
    f = s / 256
    k = lambda *w: [v * f for v in w]
    def verlauf(farben, oben, unten):
        """Streifen über die volle Breite, von `oben` bis `unten`."""
        h = round((unten - oben) * f)
        mische = Image.linear_gradient("L").resize((1, h), Image.Resampling.BICUBIC).resize((s, h))
        return Image.composite(Image.new("RGB", (s, h), farben[1]), Image.new("RGB", (s, h), farben[0]), mische)
    def fuelle(form, farben, oben, unten):
        maske = Image.new("L", (s, s))
        form(ImageDraw.Draw(maske))
        y0 = round(oben * f)
        streifen = verlauf(farben, oben, unten)
        i.paste(streifen, (0, y0), maske.crop((0, y0, s, y0 + streifen.height)))
    i = verlauf(GRUND, 0, 256)
    x, y, r = m["cd"]
    kreis = lambda r: k(x - r, y - r, x + r, y + r)
    fuelle(lambda z: z.ellipse(kreis(r), fill=255), CD, y - r, y + r)
    z = ImageDraw.Draw(i)
    for v, b, farbe in m["streifen"]: z.pieslice(kreis(r), v, b, fill=farbe)
    if m["ring"]: z.ellipse(kreis(m["ring"]), fill="#ffffff")
    z.ellipse(kreis(m["loch"]), fill=LOCH)
    a, b, *ecken = kiste(m["kiste"])
    punkte = [a, b]
    for p, q, e in ecken:
        punkte += [tuple((1 - t) ** 2 * p[j] + 2 * t * (1 - t) * q[j] + t * t * e[j] for j in (0, 1)) for t in (h / 24 for h in range(25))]
    gross = lambda liste: [(px * f, py * f) for px, py in liste]
    fuelle(lambda z: z.polygon(gross(punkte), fill=255), KISTE, m["kiste"][1], m["kiste"][3])
    z.polygon(gross(rand(m)), fill=RAND)
    gl, go, gr, gu = m["griff"]
    z.rounded_rectangle(k(gl, go, gr, gu), (gu - go) / 2 * f, fill=GRIFF)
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
