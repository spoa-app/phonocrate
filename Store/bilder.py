"""Zeichnet die Bilder des Store-Pakets mit Bilder/icon/zeichnen.py. Nach einem neuen Symbol erneut ausführen: python3 Store/bilder.py (braucht Pillow)."""
import sys
from pathlib import Path
from PIL import Image

wurzel = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(wurzel / "Bilder/icon"))
from zeichnen import bild, fassung

ziel = wurzel / "Store/Bilder"
for name, kante, motiv in (("StoreLogo", 50, 50), ("Square44x44Logo", 44, 44), ("Square150x150Logo", 150, 100)):
    for faktor, zusatz in ((1, ""), (2, ".scale-200")):
        flaeche = Image.new("RGBA", (kante * faktor,) * 2)
        symbol = bild(fassung(motiv * faktor), motiv * faktor)
        flaeche.paste(symbol, ((kante - motiv) * faktor // 2,) * 2)
        flaeche.save(ziel / f"{name}{zusatz}.png")
# Ohne diese Fassungen legt Windows in der Taskleiste eine farbige Platte unter das Symbol.
for n in (16, 20, 24, 32, 40, 48, 64, 256):
    for thema in ("unplated", "lightunplated"):
        bild(fassung(n), n).save(ziel / f"Square44x44Logo.targetsize-{n}_altform-{thema}.png")
