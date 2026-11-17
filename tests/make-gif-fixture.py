from PIL import Image, ImageDraw
import sys

out = sys.argv[1]
# Explicit palette keeps background and transparency unambiguous across decoders.
palette = [0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255] + [0] * (768 - 12)
def frame(fill):
    image = Image.new("P", (12, 10), fill)
    image.putpalette(palette)
    return image
base = frame(1)
local = base.copy()
ImageDraw.Draw(local).rectangle((5, 3, 8, 6), fill=2)
after_disposal = frame(0)
ImageDraw.Draw(after_disposal).rectangle((10, 8, 11, 9), fill=3)
restored = frame(0)
ImageDraw.Draw(restored).rectangle((0, 0, 1, 1), fill=2)
frames = [base, local, after_disposal, restored]
frames[0].save(out, save_all=True, append_images=frames[1:], duration=[100, 250, 100, 100], loop=0, disposal=[1, 2, 3, 1], transparency=0, background=0, optimize=False)
# Pillow independently composites the saved stream; retain decoded BGRA expectations.
with Image.open(out) as decoded:
    for index in range(decoded.n_frames):
        decoded.seek(index)
        with open(f"{out}.{index}.bgra", "wb") as expected:
            expected.write(decoded.convert("RGBA").tobytes("raw", "BGRA"))
