# Icons and logos from the 3D render. icons.py <render with alpha.png> <vector art folder> <out folder>     32 px and below use the simplified drawing
import sys, io, struct
from PIL import Image, ImageFilter, ImageEnhance, ImageDraw
src = Image.open(sys.argv[1]).convert('RGBA'); vec, out = sys.argv[2], sys.argv[3]; a = src.getchannel('A').point(lambda v: 255 if v > 150 else 0); x0, y0, x1, y1 = a.getbbox(); s = max(x1 - x0, y1 - y0) * 1.03; cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; sq = src.crop((int(cx - s / 2), int(cy - s / 2), int(cx + s / 2), int(cy + s / 2)))
def at(n, lift=None):
    im = sq.resize((n, n), Image.LANCZOS)
    if n <= 128 or lift: up = lift or (.68 if n <= 64 else .82); r, g, b, al = im.split(); c = ImageEnhance.Contrast(ImageEnhance.Brightness(Image.merge('RGB', (r, g, b)).point(lambda v: int(255 * (v / 255) ** up))).enhance(1.08)).enhance(1.12).filter(ImageFilter.UnsharpMask(.8, 90, 0)); im = Image.merge('RGBA', (*c.split(), al.point(lambda v: 0 if v < 60 else v)))
    return im
def pick(n): return Image.open(vec + '/small-%d.png' % n).convert('RGBA') if n <= 32 else at(n)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]; data = []
for n in sizes: b = io.BytesIO(); pick(n).save(b, 'PNG'); data.append(b.getvalue())
with open(out + '/applogo.ico', 'wb') as f:
    f.write(struct.pack('<HHH', 0, 1, len(sizes))); p = 6 + 16 * len(sizes)
    for n, d in zip(sizes, data): f.write(struct.pack('<BBHHHHII'.replace('HHHH', 'BBHH')[0:0] + '<BBBBHHII', n & 255, n & 255, 0, 0, 1, 32, len(d), p)); p += len(d)
    for d in data: f.write(d)
at(256, .72).save(out + '/applogo.png'); sq.resize((1024, 1024), Image.LANCZOS).save(out + '/logo-1024.png'); at(256).save(out + '/icon.png')
W = 1100; sh = Image.new('RGB', (W, 420), (15, 20, 34)); ImageDraw.Draw(sh).rectangle((0, 210, W, 420), fill=(243, 243, 243))
for y in (20, 230):
    x = 16
    for n in sizes[:-1]: im = pick(n); sh.paste(im, (x, y), im); x += n + 18
    for n in (16, 24, 32, 48): im = pick(n); im = im.resize((160, 160), Image.NEAREST); sh.paste(im, (x, y), im); x += 168
sh.save(out + '/icons-sheet.png')
