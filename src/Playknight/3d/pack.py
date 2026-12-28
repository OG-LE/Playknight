# pack.py <composited frames> <film.bin> [quality]
import sys, io, glob, struct
from PIL import Image
fs = sorted(glob.glob(sys.argv[1] + '/*.png')); q = int(sys.argv[3]) if len(sys.argv) > 3 else 90
with open(sys.argv[2], 'wb') as f:
    f.write(struct.pack('<ii', len(fs), 60))
    for p in fs: b = io.BytesIO(); Image.open(p).save(b, 'JPEG', quality=q, subsampling=0); f.write(struct.pack('<i', b.tell()) + b.getvalue())
print(len(fs), 'frames')
