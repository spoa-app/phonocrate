"""Erzeugt die Bilder des Store-Pakets aus dem Programmsymbol. Nach einem neuen Symbol erneut ausführen: python3 Store/bilder.py (braucht Pillow)."""
from pathlib import Path
from PIL import Image

wurzel = Path(__file__).resolve().parent.parent
symbol = Image.open(wurzel / "src/PhonoCrate.App/Assets/cd.ico")
symbol.size = max(symbol.info["sizes"])
symbol = symbol.convert("RGBA")
for name, kante, motiv in (("StoreLogo", 50, 50), ("Square44x44Logo", 44, 44), ("Square150x150Logo", 150, 100)):
    bild = Image.new("RGBA", (kante, kante))
    klein = symbol.resize((motiv, motiv), Image.LANCZOS)
    bild.paste(klein, ((kante - motiv) // 2,) * 2, klein)
    bild.save(wurzel / "Store/Bilder" / f"{name}.png")
