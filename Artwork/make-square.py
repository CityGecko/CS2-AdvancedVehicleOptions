# Puts the 3:2 preview on a square canvas without cutting anything off.
# Top and bottom are filled with a background that continues the image edge (its vignette) and darkens slightly outwards.
import sys, numpy as np
from PIL import Image
from scipy import ndimage as ndi
src, out = sys.argv[1], sys.argv[2]
a = np.asarray(Image.open(src).convert('RGB')).astype(np.float64)
h, w, _ = a.shape
pad = (w - h) // 2
rng = np.random.default_rng(1)

def band(edge_rows, flip):
    edge = edge_rows.mean(axis=0)                       # colour along the edge, per column
    edge = np.stack([ndi.gaussian_filter1d(edge[:, c], 40, mode='nearest') for c in range(3)], -1)
    d = (np.arange(pad) + 0.5) / pad                    # 0 at the image edge, 1 at the outer border
    fade = 1 - 0.30 * d ** 1.6                          # gentle vignette outwards
    b = edge[None, :, :] * fade[:, None, None]
    b += rng.normal(0, 0.8, b.shape)                    # light grain against banding
    return b if flip else b[::-1]

top = band(a[:6], flip=False)        # row 0 of the band is the outer border
bottom = band(a[-6:], flip=True)     # row 0 of the band touches the image
canvas = np.concatenate([top, a, bottom], axis=0)
Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8), 'RGB').save(out)
print(canvas.shape)
