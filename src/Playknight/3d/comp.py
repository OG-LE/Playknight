# Puts the 3D frames on the dark stage with rays, shockwave, sparks and glow. comp.py <frames folder> <out folder> [sheet.png columns]
import sys, os, glob, math, numpy as np
from PIL import Image, ImageFilter, ImageDraw
from concurrent.futures import ThreadPoolExecutor
FPS, BITE = 60, 1.55; cl = lambda v: max(0.0, min(1.0, v)); at = lambda t, a, b: cl((t - a) / (b - a)); out = lambda x: 1 - (1 - x) ** 3; smooth = lambda x: x * x * (3 - 2 * x)
def noise(i): v = math.sin(i * 127.1 + 31.7) * 43758.5453; return v - math.floor(v)
def load(p): return np.asarray(Image.open(p).convert('RGBA'), dtype='float32') / 255
c = lambda h: np.array([(h >> 16) & 255, (h >> 8) & 255, h & 255], 'float32') / 255
def blur(a, r): return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype('uint8')).filter(ImageFilter.GaussianBlur(r)), dtype='float32') / 255
screen = lambda a, b: 1 - (1 - a) * (1 - np.clip(b, 0, 1))
def frame(path, f):
    im = load(path + 'c%04d.png' % f); gl = load(path + 'g%04d.png' % f); h, w = im.shape[:2]; k = w / 720; t = f / FPS; Y, X = np.mgrid[0:h, 0:w].astype('float32') / k; cx, cy = 360, 200
    lit = smooth(at(t, BITE, BITE + .34)); after = t - BITE; hit = math.exp(-after * 9) if after > 0 else 0; dark = smooth(at(t, .1, .36))
    u = np.clip((X / 720 + Y / 480) / 2, 0, 1)[..., None]; bg = c(0x0B1022) * (1 - u) + c(0x1E2A52) * u; r = np.sqrt((X - cx) ** 2 + ((Y - cy - 20) * 1.2) ** 2); bg = bg * (1 - .86 * dark * (1 - .55 * lit)); bg = screen(bg, np.exp(-(r / 210) ** 2)[..., None] * (c(0xFF4A1A) * (.20 * lit + .5 * hit) + c(0x2A50A0) * .10 * dark * (1 - lit)))
    if 0 < after < 1.0:
        fade = 1 - after; a = np.arctan2(Y - cy, X - cx); ray = np.zeros_like(r)
        for i in range(16): d = np.abs((a - (i * math.pi / 8 + after * .3) + math.pi) % (2 * math.pi) - math.pi); ray += np.exp(-(d / (.035 + .05 * noise(i))) ** 2) * (.5 + .5 * noise(i + 9))
        bg = screen(bg, (ray * np.exp(-r / (120 + 330 * out(cl(after / .8)))) * .85 * fade ** 2)[..., None] * c(0xFF6A2A))
    col = im[..., :3] * im[..., 3:] + bg * (1 - im[..., 3:]); src = gl[..., :3] * gl[..., 3:]; g = sum(blur(src, q * w) * s * np.array(q3, 'float32') for q, s, q3 in ((.004, .5, (1, .8, .5)), (.011, .75, (1, .6, .28)), (.03, .85, (1, .4, .13)), (.08, .8, (1, .27, .09))))
    hot = np.clip(src.max(2) - .5, 0, 1)[..., None]; col = screen(np.clip(col + hot * np.array([.1, .26, .1], 'float32'), 0, 1), g)
    if 0 < after < .55: p = out(after / .55); R = 120 + 560 * p; d = np.sqrt((X - cx) ** 2 + (Y - cy - 50) ** 2) - R; col = screen(col, ((np.exp(-(d / 7) ** 2) + .5 * np.exp(-np.clip(-d, 0, None) / 45) * (d < 0)) * (1 - p) * 1.1)[..., None] * c(0xFFA050))
    if 0 < after < .95:
        ov = Image.new('RGB', (w, h)); dr = ImageDraw.Draw(ov)
        for i in range(90):
            life = .35 + .55 * noise(i + 40); p = after / life
            if p >= 1: continue
            def pos(p): wd = noise(i) * 2 * math.pi; q = 50 + (170 + 400 * noise(i + 20)) * out(p) * life * 1.6; return ((cx + math.cos(wd) * q) * k, (cy + 85 + math.sin(wd) * q * .78 + 130 * p * p) * k)
            cc = [(255, 224, 150), (255, 130, 50), (255, 70, 70)][i % 3]; dr.line([pos(max(0, p - .05)), pos(p)], fill=tuple(int(v * (1 - p)) for v in cc), width=max(1, int(k * (1 + 2.4 * noise(i + 60)) * (1 - p * .6))))
        sp = np.asarray(ov, dtype='float32') / 255; col = screen(screen(col, sp), blur(sp, 5 * k) * 1.4)
    if hit > .3: col = screen(col, np.full_like(col, .22 * (hit - .3)) * c(0xFFC090))
    vg = 1 - .32 * np.clip((np.sqrt(((X - 360) / 420) ** 2 + ((Y - 240) / 290) ** 2) - .55), 0, 1)[..., None]; return Image.fromarray((np.clip(col * vg, 0, 1) * 255 + .5).astype('uint8'))
if __name__ == '__main__':
    p, o = sys.argv[1].rstrip('/') + '/', sys.argv[2]; os.makedirs(o, exist_ok=True); fs = sorted(int(os.path.basename(x)[1:5]) for x in glob.glob(p + 'g*.png'))
    def one(f): i = frame(p, f); i.save(o + '/%04d.png' % f, compress_level=1); return i
    with ThreadPoolExecutor(6) as e: ims = list(e.map(one, fs))
    if len(sys.argv) > 3:
        n = int(sys.argv[4]); w, h = ims[0].size; sh = Image.new('RGB', (n * (w + 6), ((len(ims) + n - 1) // n) * (h + 6)), (90, 90, 90))
        for i, (f, im) in enumerate(zip(fs, ims)): ImageDraw.Draw(im).text((8, 6), '%.2f' % (f / FPS), fill=(150, 150, 150)); sh.paste(im, ((i % n) * (w + 6), (i // n) * (h + 6)))
        sh.save(sys.argv[3])
