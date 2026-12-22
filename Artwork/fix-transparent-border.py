import sys, numpy as np
from PIL import Image
from scipy import ndimage as ndi
src, out = sys.argv[1], sys.argv[2]
a = np.asarray(Image.open(src).convert('RGBA')).astype(np.float64)
rgb, al = a[..., :3], a[..., 3] / 255.0
h, w = al.shape

# 1) Undo the premultiplication where the alpha is reliable enough.
straight = rgb / np.maximum(al, 1e-3)[..., None]
reliable = al > 0.35

# 2) Background model: smooth, built only from reliable plain-background pixels (dark, grey),
#    spread outwards with normalised convolution so it continues into the transparent border.
lum = straight.mean(axis=2); sat = straight.max(axis=2) - straight.min(axis=2)
bgmask = reliable & (lum < 70) & (sat < 18)
bgmask = ndi.binary_erosion(bgmask, iterations=3)
sigma = 60
num = np.stack([ndi.gaussian_filter(np.where(bgmask, straight[..., c], 0), sigma) for c in range(3)], -1)
den = ndi.gaussian_filter(bgmask.astype(float), sigma)[..., None]
bg = num / np.maximum(den, 1e-6)
# where even the wide filter sees nothing, take the overall background colour
mean_bg = straight[bgmask].mean(axis=0)
weight = np.clip(den / 0.05, 0, 1)
bg = bg * weight + mean_bg * (1 - weight)
bg = np.stack([ndi.gaussian_filter(bg[..., c], 25) for c in range(3)], -1)

# 3) Blend: keep the real picture where it is (mostly) opaque, fade into the background where it was transparent.
#    Objects (bright or coloured) are kept down to a lower alpha than plain background.
obj = (lum > 80) | (sat > 35)
t_lo = np.where(obj, 0.20, 0.55); t_hi = np.where(obj, 0.45, 0.92)
k = np.clip((al - t_lo) / (t_hi - t_lo), 0, 1)
k = ndi.gaussian_filter(k, 2.0)
k = k * k * (3 - 2 * k)
res = straight * k[..., None] + bg * (1 - k[..., None])
res = np.clip(res, 0, 255).astype(np.uint8)
Image.fromarray(res, 'RGB').save(out)
print('background colour', mean_bg.round(1), 'object px at alpha<0.5:', int((obj & (al < 0.5)).sum()))
for name, m in [('kept fully', k > 0.99), ('replaced fully', k < 0.01)]:
    print(name, f'{m.mean()*100:.1f}%')
