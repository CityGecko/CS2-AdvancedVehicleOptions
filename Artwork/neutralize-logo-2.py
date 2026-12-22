# Second preview image: replaces the mail logo on the white van with the word MAIL and removes the emblem on the
# police car's grille (no real company's logo in the preview).
# Usage: python -I neutralize-logo-2.py AVO.png avo-evo-preview-2.png
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

src, out = sys.argv[1], sys.argv[2]
im = Image.open(src).convert('RGB')
assert im.size == (1254, 1254), 'positions below are for the 1254 x 1254 original'
a = np.asarray(im).astype(float)
rng = np.random.default_rng(3)


def shape(draw):
    m = Image.new('L', im.size, 0)
    draw(ImageDraw.Draw(m))
    return np.asarray(m) > 0


def fill(mask, grain):
    """Smooth surface between the pixels around the mask (Laplace), plus a little grain."""
    ys, xs = np.nonzero(mask)
    w = np.s_[ys.min() - 3:ys.max() + 4, xs.min() - 3:xs.max() + 4]
    part, m = a[w].copy(), mask[w]
    part[m] = part[~m].mean(0)
    kernel = np.array([[0, 1, 0], [1, 0, 1], [0, 1, 0]]) / 4
    for _ in range(4000):
        for c in range(3):
            part[..., c][m] = ndi.convolve(part[..., c], kernel)[m]
    part[m] += rng.normal(0, grain, (m.sum(), 1))
    a[w] = part


# 1) The logo is a slanted rectangle; two pixels more for its light edge.
logo = shape(lambda d: d.polygon([(242, 571), (263, 579), (260, 611), (241, 603)], fill=255))
fill(ndi.binary_dilation(logo, iterations=2), 1.0)

# 2) The emblem on the grille: covered with the grille left of it (12 pixels to the left, 2 higher), soft edge.
cover = ndi.gaussian_filter(shape(lambda d: d.ellipse([666, 662, 678, 672], fill=255)).astype(float), 0.7)[..., None]
a = a * (1 - cover) + np.roll(a, (2, 12), (0, 1)) * cover

# 3) MAIL in the blue of the van's stripe, slanted like the old logo and the stripes.
S, width, height, centre, slope = 16, 25, 8.5, (252.5, 590), 0.41
font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 400)
box = font.getbbox('MAIL')
word = Image.new('L', (box[2] - box[0], box[3] - box[1]), 0)
ImageDraw.Draw(word).text((-box[0], -box[1]), 'MAIL', font=font, fill=255)
word = word.resize((int(width * S), int(height * S)), Image.LANCZOS)
n = 48                                          # patch of n x n pixels around the centre
patch = Image.new('L', (n * S, n * S), 0)
patch.paste(word, ((n * S - word.width) // 2, (n * S - word.height) // 2))
patch = patch.transform(patch.size, Image.AFFINE, (1, 0, 0, -slope, 1, slope * n * S / 2), Image.BICUBIC)
alpha = np.asarray(patch.resize((n, n), Image.BOX)).astype(float)[..., None] / 255
x, y = int(centre[0] - n / 2), int(centre[1] - n / 2)
a[y:y + n, x:x + n] = a[y:y + n, x:x + n] * (1 - alpha) + np.array([12, 62, 140.]) * alpha

Image.fromarray(np.clip(a.round(), 0, 255).astype(np.uint8), 'RGB').save(out)
