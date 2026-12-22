# Replaces the mail logo on the white van with the word MAIL in the logo's blue, following the panel's perspective.
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi
src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert('RGB'); a = np.asarray(im).astype(np.float64)
H, W, _ = a.shape

# 1) Logo mask: blue pixels inside the logo's box (the blue stripe below starts lower, at y 605 on the left, and stays).
x0, y0, x1, y1 = 276, 551, 308, 605
box = np.zeros((H, W), bool); box[y0:y1, x0:x1] = True
blue = (a[..., 2] - a[..., 0] > 30) & box
mask = ndi.binary_dilation(blue, iterations=2) & box
mask |= ndi.binary_closing(mask, iterations=3) & box

# 2) Fill the hole by diffusion from the surrounding white panel (keeps its shading), then add the panel's grain.
#    Only a small window around the logo is computed.
wy0, wy1, wx0, wx1 = y0 - 10, y1 + 10, x0 - 10, x1 + 10
win = a[wy0:wy1, wx0:wx1].copy(); m = mask[wy0:wy1, wx0:wx1]
win[m] = 0; known = ~m
for _ in range(3000):
    filled = np.where(known[..., None], win, 0)
    avg = np.stack([ndi.uniform_filter(filled[..., c], 3) for c in range(3)], -1)
    wgt = ndi.uniform_filter(known.astype(float), 3)[..., None]
    upd = avg / np.maximum(wgt, 1e-6)
    newly = m & (wgt[..., 0] > 0)
    win[m & newly] = upd[m & newly]
    known = known | newly
rng = np.random.default_rng(3)
win[m] += rng.normal(0, 1.5, (m.sum(), 1))
res = a.copy(); res[wy0:wy1, wx0:wx1] = win

# 3) MAIL in the logo blue, sheared like the logo's top and bottom edges.
blue_rgb = np.array([16, 52, 109], float)
S = 8                                           # supersampling
font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 12 * S)
pw, ph = (x1 - x0 + 32) * S, (y1 - y0 + 32) * S
patch = Image.new('L', (pw, ph), 0)
d = ImageDraw.Draw(patch)
tb = d.textbbox((0, 0), 'MAIL', font=font)
tw, th = tb[2] - tb[0], tb[3] - tb[1]
target_w = 34 * S
scale = target_w / tw
txt = Image.new('L', (tw, th), 0); ImageDraw.Draw(txt).text((-tb[0], -tb[1]), 'MAIL', font=font, fill=255)
txt = txt.resize((int(tw * scale), int(th * scale * 1.2)), Image.LANCZOS)
cx, cy = (291 - x0 + 16) * S, (578 - y0 + 16) * S   # centre of the old logo inside the patch
patch.paste(txt, (cx - txt.width // 2, cy - txt.height // 2))
slope = 0.36                                     # y grows by this per x, like the logo edges and stripes
patch = patch.transform(patch.size, Image.AFFINE, (1, 0, 0, -slope, 1, slope * cx), Image.BICUBIC)
patch = patch.resize((pw // S, ph // S), Image.LANCZOS)
alpha = np.asarray(patch).astype(float) / 255.0
px, py = x0 - 16, y0 - 16
region = res[py:py + alpha.shape[0], px:px + alpha.shape[1]]
region[:] = region * (1 - alpha[..., None]) + blue_rgb * alpha[..., None]
Image.fromarray(np.clip(res, 0, 255).astype(np.uint8), 'RGB').save(out)
print('logo pixels replaced:', int(mask.sum()))
