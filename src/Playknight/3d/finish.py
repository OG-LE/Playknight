# Adds the glow of the eyes and the gem. finish.py <in.png> <out.png> [strength] [flat background hex]     expects <in>-glow.png beside it
import sys, os, numpy as np
from PIL import Image, ImageFilter
def load(p): return np.asarray(Image.open(p).convert('RGBA'), dtype='float32') / 255
def bloom(path, k=1.0):
    g = load(path); src = Image.fromarray((np.clip(g[..., :3] * g[..., 3:], 0, 1) * 255).astype('uint8')); w = src.width; out = np.zeros(g.shape[:2] + (3,), 'float32')
    for r, s, tint in ((.004, .5, (1, .8, .5)), (.012, .75, (1, .62, .3)), (.035, .85, (1, .42, .14)), (.09, .8, (1, .28, .10))): out += np.asarray(src.filter(ImageFilter.GaussianBlur(r * w)), dtype='float32') / 255 * s * k * np.array(tint, 'float32')
    return np.clip(out, 0, 1), np.asarray(src, dtype='float32') / 255
def finish(path, k=1.0):
    "Returns premultiplied color and alpha."
    im = load(path); a = im[..., 3]; pm = im[..., :3] * im[..., 3:]; g, core = bloom(path[:-4] + '-glow.png', k); hot = np.clip(core.max(2) - .5, 0, 1)[..., None] * k; pm = np.clip(pm + hot * np.array([.1, .28, .10]), 0, 1); pm = 1 - (1 - pm) * (1 - g); return pm, np.maximum(a, pm.max(2))
if __name__ == '__main__':
    pm, a = finish(sys.argv[1], float(sys.argv[3]) if len(sys.argv) > 3 else 1.0)
    if len(sys.argv) > 4: c = np.array([int(sys.argv[4][i:i + 2], 16) / 255 for i in (0, 2, 4)]); Image.fromarray((np.clip(pm + c * (1 - a[..., None]), 0, 1) * 255).astype('uint8')).save(sys.argv[2])
    else: Image.fromarray((np.dstack([np.where(a[..., None] > 0, pm / np.maximum(a[..., None], 1e-4), 0), a]).clip(0, 1) * 255 + .5).astype('uint8')).save(sys.argv[2])
