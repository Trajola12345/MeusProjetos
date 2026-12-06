"""
Gera os papéis de parede procedurais dos 4 temas iniciais do Atmosphere.
Uso:  python tools/generate_wallpapers.py [pasta_themes]   (requer Pillow e numpy)
As imagens são originais (geradas por código), sem direitos de terceiros.
Para usar uma foto sua, basta trocar o arquivo wallpaper.jpg da pasta do tema.
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 2560, 1440
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "themes")


def hexrgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def vgrad(stops):
    """Gradiente vertical: stops = [(pos 0..1, '#hex'), ...]"""
    ys = np.linspace(0, 1, H)
    out = np.zeros((H, 3), np.float32)
    for c in range(3):
        out[:, c] = np.interp(ys, [s[0] for s in stops], [hexrgb(s[1])[c] for s in stops])
    return np.repeat(out[:, None, :], W, axis=1)


def radial(cx, cy, r, color, strength, img):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / r
    a = np.clip(1 - d, 0, 1) ** 2 * strength
    return img * (1 - a[..., None]) + hexrgb(color) * a[..., None]


def vignette(img, amount=0.55):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2) / math.sqrt(2)
    return img * (1 - amount * d[..., None] ** 2)


def grain(img, rng, amount=5):
    return img + rng.normal(0, amount, img.shape[:2])[..., None]


def ridge(rng, base, rough, seg=9):
    """Linha de montanha por deslocamento de ponto médio."""
    n = 2 ** seg + 1
    pts = np.zeros(n)
    pts[0], pts[-1] = rng.uniform(-1, 1, 2) * rough
    step, scale = n - 1, rough
    while step > 1:
        half = step // 2
        for i in range(half, n - 1, step):
            pts[i] = (pts[i - half] + pts[i + half]) / 2 + rng.uniform(-1, 1) * scale
        scale *= 0.55
        step = half
    xs = np.linspace(0, W, n)
    return base + np.interp(np.arange(W), xs, pts)


def fill_below(img, line, color, alpha=1.0):
    yy = np.arange(H)[:, None]
    mask = (yy >= line[None, :]).astype(np.float32) * alpha
    return img * (1 - mask[..., None]) + hexrgb(color) * mask[..., None]


def mist(img, y, height, color, strength):
    ys = np.arange(H, dtype=np.float32)
    a = np.exp(-((ys - y) / height) ** 2) * strength
    return img * (1 - a[:, None, None]) + hexrgb(color) * a[:, None, None]


def save(img, theme):
    img = np.clip(img, 0, 255).astype(np.uint8)
    path = os.path.join(OUT, theme, "wallpaper.jpg")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(img).save(path, quality=90, optimize=True, progressive=True)
    print("ok", path)


def to_np(pil):
    return np.asarray(pil).astype(np.float32)


# ---------------------------------------------------------------- Dark Academia
def dark_academia():
    rng = np.random.default_rng(11)
    canvas = Image.new("RGB", (W, H), "#1a120c")
    d = ImageDraw.Draw(canvas)
    spines = ["#4a2c1d", "#5c3a24", "#3b2a1e", "#2f4a3a", "#26392d", "#6b2d2a", "#4d2320",
              "#7a5a35", "#8c6a3f", "#3a3026", "#5a4630", "#2b2218"]
    shelf_h, top = 250, 70
    for row in range(6):
        y0 = top + row * shelf_h
        x = 40
        while x < W - 40:
            w = int(rng.integers(26, 64))
            h = int(rng.integers(150, 225))
            if rng.random() < 0.06:
                x += int(rng.integers(30, 120)); continue
            col = spines[rng.integers(len(spines))]
            yb = y0 + shelf_h - 24
            if rng.random() < 0.08:  # livro inclinado
                d.polygon([(x, yb), (x + w, yb), (x + w + 40, yb - h), (x + 40, yb - h)], fill=col)
                x += w + 46; continue
            d.rectangle([x, yb - h, x + w, yb], fill=col)
            for k in range(int(rng.integers(1, 3))):  # frisos dourados
                fy = yb - h + 18 + k * 26
                d.rectangle([x + 3, fy, x + w - 3, fy + 4], fill="#b08d48")
            d.rectangle([x, yb - h, x + 2, yb], fill="#1a120c")
            x += w + int(rng.integers(1, 4))
        d.rectangle([0, y0 + shelf_h - 24, W, y0 + shelf_h], fill="#3a2516")
        d.rectangle([0, y0 + shelf_h - 24, W, y0 + shelf_h - 20], fill="#5a3a22")
    canvas = canvas.filter(ImageFilter.GaussianBlur(5))
    img = to_np(canvas)
    img *= 0.55
    img = radial(560, 380, 1500, "#e8a24a", 0.55, img)   # luz quente de luminária
    img = radial(560, 380, 380, "#ffd28a", 0.35, img)
    img = radial(2150, 1250, 900, "#2f4a3a", 0.35, img)  # sombra esverdeada
    img = vignette(img, 0.75)
    img = grain(img, rng, 4)
    save(img, "dark-academia")


# ---------------------------------------------------------------- Nature Zen
def nature_zen():
    rng = np.random.default_rng(7)
    img = vgrad([(0, "#c9d3d1"), (0.45, "#e7ebe6"), (0.62, "#dfe5df"), (1, "#b9c4bf")])
    img = radial(1700, 420, 900, "#fbf8ee", 0.6, img)
    horizon = 900
    layers = [(430, 320, "#a7b6b0"), (540, 300, "#8a9d95"), (650, 260, "#6a8076"),
              (760, 190, "#4b6056"), (850, 110, "#30413a")]
    for i, (base, rough, col) in enumerate(layers):
        line = ridge(rng, base, rough)
        img = fill_below(img, line, col)
        img = mist(img, base + 70, 60, "#e4e9e4", 0.55 - i * 0.07)
    # lago com reflexo
    top = img[:horizon][::-1][: H - horizon]
    lake = top * 0.55 + hexrgb("#9aaba5") * 0.45
    ripple = np.sin(np.arange(H - horizon) / 2.0)[:, None, None] * 2
    img[horizon:] = lake + ripple
    img = mist(img, horizon, 40, "#e9ede8", 0.7)
    img = vignette(img, 0.35)
    img = grain(img, rng, 3)
    save(img, "nature-zen")


# ---------------------------------------------------------------- Sci-Fi
def scifi():
    rng = np.random.default_rng(42)
    img = vgrad([(0, "#03040a"), (0.55, "#070b1d"), (0.75, "#0d0f2e"), (1, "#05050c")])
    neb = rng.normal(0, 1, (H // 16, W // 16)).astype(np.float32)
    neb = np.asarray(Image.fromarray(((neb - neb.min()) / np.ptp(neb) * 255).astype(np.uint8))
                     .resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(60))).astype(np.float32) / 255
    img += (neb[..., None] ** 2.2) * (hexrgb("#5b2a9e") * 0.55)
    img = radial(700, 300, 1100, "#1d3c8f", 0.25, img)
    stars = rng.random((H, W)) > 0.9994
    img[stars] = 255 * rng.uniform(0.5, 1, stars.sum())[:, None]
    # planeta com borda iluminada
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    hz = 1080
    sky = yy < hz
    cx, cy, r = 1850, 1500, 900
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    planet = (dist < r) & sky
    img[planet] = img[planet] * 0.1 + hexrgb("#07081a") * 0.9
    rim = np.exp(-((dist - r) / 22) ** 2) * sky
    img += rim[..., None] * hexrgb("#5fb4ff") * 0.9
    glow = np.exp(-np.clip(dist - r, 0, None) / 160) * (dist >= r) * sky
    img = mist(img, hz, 30, "#3d6bff", 0.25)
    img += glow[..., None] * hexrgb("#6a3cff") * 0.35
    # grade em perspectiva
    canvas = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(canvas)
    vx = W // 2 - 500
    for i in range(-30, 31):
        d.line([(vx, hz), (vx + i * 260, H + 400)], fill=90, width=2)
    for k in range(1, 18):
        y = hz + (H - hz) * (k / 17) ** 2.2
        d.line([(0, y), (W, y)], fill=int(40 + 60 * k / 17), width=2)
    grid = np.asarray(canvas.filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
    grid *= (np.arange(H)[:, None] > hz)
    img += grid[..., None] * hexrgb("#3d8bff") * 0.8
    img = vignette(img, 0.5)
    img = grain(img, rng, 3)
    save(img, "scifi-futurista")


# ---------------------------------------------------------------- Cozy
def cozy():
    rng = np.random.default_rng(5)
    img = vgrad([(0, "#2c3a44"), (0.35, "#6b5a52"), (0.55, "#c07a44"), (0.7, "#7a4a2c"), (1, "#1e1610")])
    img = radial(1300, 820, 900, "#ffb168", 0.35, img)
    for i, (base, rough, col) in enumerate([(700, 110, "#4a3a34"), (780, 90, "#3a2c24")]):
        img = fill_below(img, ridge(rng, base, rough), col)
        img = mist(img, base + 60, 50, "#a8806a", 0.35)
    canvas = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(canvas)
    # árvores de outono e pinheiros em camadas
    for layer, (ybase, scale, cols) in enumerate([(930, 0.8, ["#5a3320", "#6b3a1f", "#3e4a2c"]),
                                                  (1060, 1.1, ["#3a2416", "#2a3320", "#4a2a18"])]):
        x = -60
        while x < W + 60:
            h = rng.uniform(220, 420) * scale
            w = h * rng.uniform(0.32, 0.45)
            col = cols[rng.integers(len(cols))]
            if rng.random() < 0.5:
                for t in range(4):
                    yt = ybase - h + t * h * 0.22
                    d.polygon([(x, yt), (x - w / 2 * (0.5 + t * 0.2), yt + h * 0.35), (x + w / 2 * (0.5 + t * 0.2), yt + h * 0.35)], fill=col)
            else:
                d.ellipse([x - w / 2, ybase - h, x + w / 2, ybase - h * 0.25], fill=col)
                d.rectangle([x - 6, ybase - h * 0.3, x + 6, ybase], fill="#24180f")
            x += w * rng.uniform(0.45, 0.8)
    d.rectangle([0, 1050, W, H], fill="#1c140d")
    # cabana
    cx, gy = 1250, 1140
    d.rectangle([cx - 260, gy - 230, cx + 260, gy], fill="#24170f")
    d.polygon([(cx - 320, gy - 220), (cx, gy - 430), (cx + 320, gy - 220)], fill="#1a110b")
    d.rectangle([cx + 140, gy - 470, cx + 190, gy - 320], fill="#1a110b")
    for wx in (cx - 190, cx + 70):
        d.rectangle([wx, gy - 170, wx + 110, gy - 80], fill="#ffc06a")
        d.rectangle([wx + 52, gy - 170, wx + 58, gy - 80], fill="#3a2414")
        d.rectangle([wx, gy - 128, wx + 110, gy - 122], fill="#3a2414")
    d.rectangle([cx - 40, gy - 150, cx + 30, gy], fill="#3a2414")
    img = to_np(canvas)
    for wx in (cx - 135, cx + 125):
        img = radial(wx, gy - 125, 420, "#ff9e45", 0.45, img)
    img = mist(img, 1150, 70, "#6a4a38", 0.35)
    # chuva
    rain = Image.new("L", (W, H), 0)
    rd = ImageDraw.Draw(rain)
    for _ in range(2600):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        ln = rng.uniform(25, 70)
        rd.line([(x, y), (x - ln * 0.18, y + ln)], fill=int(rng.uniform(40, 110)), width=1)
    rain = np.asarray(rain.filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) / 255
    img += rain[..., None] * 120
    img = vignette(img, 0.6)
    img = grain(img, rng, 4)
    save(img, "cozy-cabana")


if __name__ == "__main__":
    dark_academia(); nature_zen(); scifi(); cozy()
