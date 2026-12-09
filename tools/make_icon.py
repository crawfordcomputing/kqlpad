"""Generate KqlPad/app.ico: a dark rounded tile with an orange prompt chevron and cyan query lines."""
import sys
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1]
SS = 4  # supersampling

BG_TOP = (14, 30, 62)
BG_BOT = (4, 10, 22)
BORDER = (61, 123, 255)
ORANGE = (255, 138, 61)
CYAN = (92, 200, 255)
DIM = (143, 195, 255)


def tile(size, simple):
    S = size * SS
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # gradient background clipped to a rounded square
    grad = Image.new("RGBA", (S, S))
    gd = ImageDraw.Draw(grad)
    for y in range(S):
        t = y / (S - 1)
        c = tuple(round(BG_TOP[i] * (1 - t) + BG_BOT[i] * t) for i in range(3))
        gd.line([(0, y), (S, y)], fill=c + (255,))
    pad = round(S * (0.03 if simple else 0.06))
    r = round(S * 0.2)
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([pad, pad, S - pad - 1, S - pad - 1], r, fill=255)
    img.paste(grad, (0, 0), mask)

    d = ImageDraw.Draw(img)
    bw = max(SS, round(S * 0.028))
    d.rounded_rectangle([pad, pad, S - pad - 1, S - pad - 1], r, outline=BORDER + (255,), width=bw)

    # glow layer for the foreground marks
    fg = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    f = ImageDraw.Draw(fg)
    u = S / 32.0  # design units: 32x32 grid
    lw = round(u * (3.2 if simple else 2.6))

    # chevron ">"
    cx, cy = 7.5, 10.5
    pts = [(cx * u, (cy - 4.2) * u), ((cx + 4.6) * u, cy * u), (cx * u, (cy + 4.2) * u)]
    f.line(pts, fill=ORANGE + (255,), width=lw, joint="curve")
    for p in (pts[0], pts[2]):
        f.ellipse([p[0] - lw / 2, p[1] - lw / 2, p[0] + lw / 2, p[1] + lw / 2], fill=ORANGE + (255,))

    def bar(x0, x1, y, col, w=lw):
        f.rounded_rectangle([x0 * u, y * u - w / 2, x1 * u, y * u + w / 2], w / 2, fill=col + (255,))

    if simple:
        bar(15.5, 24.5, 10.5, CYAN)          # cursor line next to prompt
        bar(7.5, 24.5, 21.0, DIM)            # one query line
    else:
        bar(15.5, 24.5, 10.5, CYAN)          # first line beside the prompt
        # piped lines: "|" then a bar
        for y, x1 in ((18.5, 24.5), (24.0, 21.0)):
            f.rounded_rectangle([11.0 * u - lw / 2, (y - 1.8) * u, 11.0 * u + lw / 2, (y + 1.8) * u], lw / 2,
                                fill=ORANGE + (255,))
            bar(14.5, x1, y, DIM)

    if not simple:
        glow = fg.filter(ImageFilter.GaussianBlur(S * 0.03))
        img.alpha_composite(glow)
    img.alpha_composite(fg)
    return img.resize((size, size), Image.LANCZOS)


sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
imgs = [tile(s, s <= 24) for s in sizes]
imgs[-1].save(OUT, format="ICO", sizes=[(s, s) for s in sizes], append_images=imgs[:-1])
# optional preview sheet: pass a .png path as the second argument
if len(sys.argv) > 2:
    sheet = Image.new("RGBA", (sum(sizes) + 10 * len(sizes) + 10, 276), (32, 32, 32, 255))
    x = 10
    for s, im in zip(sizes, imgs):
        sheet.alpha_composite(im, (x, 10))
        x += s + 10
    sheet.save(sys.argv[2])
