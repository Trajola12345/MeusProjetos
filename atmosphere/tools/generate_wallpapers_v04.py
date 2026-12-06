"""
Papéis de parede procedurais dos temas da v0.4 (mesmas regras do generate_wallpapers.py:
imagens originais geradas por código, sem direitos de terceiros).
Uso:  python tools/generate_wallpapers_v04.py [pasta_themes] [nome_do_tema ...]
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(__file__))
import generate_wallpapers as g
from generate_wallpapers import W, H, hexrgb, vgrad, radial, vignette, grain, ridge, fill_below, mist, to_np

if len(sys.argv) > 1:
    g.OUT = sys.argv[1]


def save(img, theme):
    g.save(img, theme)


def blur_layer(canvas, r):
    return np.asarray(canvas.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255


def add_layer(img, layer, color, strength=1.0):
    return img * (1 - layer[..., None] * strength) + hexrgb(color) * layer[..., None] * strength


def sun(img, cx, cy, r, color, glow_color, glow=3.0):
    img = radial(cx, cy, r * glow * 2, glow_color, 0.55, img)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    disk = np.clip((r - np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)) / 3, 0, 1)
    return add_layer(img, disk, color)


def stars(img, rng, density=0.0006, below=None):
    s = rng.random((H, W)) > 1 - density
    if below is not None:
        s &= (np.arange(H)[:, None] < below)
    img[s] = np.maximum(img[s], 255 * rng.uniform(0.4, 1, s.sum())[:, None])
    return img


# ---------------------------------------------------------------- Praia ao entardecer
def praia():
    rng = np.random.default_rng(101)
    hz = 860
    img = vgrad([(0, "#2b2d5c"), (0.3, "#8a4f7d"), (0.5, "#f08a5d"), (0.6, "#ffc78a"), (0.62, "#5a6a8a"), (1, "#1f2a44")])
    img = sun(img, 1500, hz - 40, 120, "#fff1c9", "#ff9d5c", 3.2)
    # mar: reflexo + linhas de onda
    sea = np.arange(H) >= hz
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    refl = np.exp(-((xx - 1500) / np.maximum(90 + (yy - hz) * 0.9, 1)) ** 2) * sea[:, None]
    shimmer = (np.sin(yy * 0.9 + np.sin(xx * 0.01) * 3) > 0.6) * refl
    img += shimmer[..., None] * hexrgb("#ffd59a") * 0.55
    img += refl[..., None] * hexrgb("#ff9d5c") * 0.18
    waves = Image.new("L", (W, H), 0); d = ImageDraw.Draw(waves)
    for k in range(70):
        y = hz + (H - hz) * (k / 70) ** 1.6
        for _ in range(6):
            x = rng.uniform(-200, W); ln = rng.uniform(80, 400) * (1 + k / 30)
            d.line([(x, y), (x + ln, y)], fill=int(30 + k), width=max(1, k // 25))
    img = add_layer(img, blur_layer(waves, 1.5), "#ffe2b8", 0.35)
    # areia e espuma
    shore = 1250 + np.sin(np.arange(W) / 260) * 30 + np.sin(np.arange(W) / 70) * 8
    img = fill_below(img, shore, "#3a2a2e")
    foam = np.exp(-((np.arange(H)[:, None] - shore[None, :]) / 6) ** 2)
    img = add_layer(img, foam, "#f3d6c0", 0.5)
    # coqueiro em silhueta
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    base_x, base_y = 360, H
    pts = [(base_x + math.sin(t / 10) * 60 + t * 2.2, base_y - t * 11) for t in range(0, 80)]
    d.line(pts, fill=255, width=38)
    tx, ty = pts[-1]
    for a in range(0, 360, 36):
        ang = math.radians(a)
        leaf = [(tx + math.cos(ang) * r + 0, ty + math.sin(ang) * r * 0.55 + (r / 380) ** 2 * 160) for r in range(0, 420, 20)]
        d.line(leaf, fill=255, width=22)
    img = add_layer(img, blur_layer(c, 1.2), "#1a1220")
    img = vignette(img, 0.45)
    save(grain(img, rng, 3), "praia-entardecer")


# ---------------------------------------------------------------- Montanha nevada
def montanha():
    rng = np.random.default_rng(202)
    img = vgrad([(0, "#7fa3c9"), (0.45, "#cfe0ee"), (1, "#eef3f7")])
    img = radial(600, 300, 900, "#ffffff", 0.5, img)
    layers = [(520, 420, "#b9cadb", "#f5f8fb"), (700, 300, "#8fa6bd", "#e8eef4"), (900, 180, "#5e7690", "#dde6ee"), (1080, 90, "#3b4f63", None)]
    for i, (base, rough, col, snow) in enumerate(layers):
        line = ridge(rng, base, rough)
        img = fill_below(img, line, col)
        if snow:
            yy = np.arange(H)[:, None]
            cap = ((yy >= line[None, :]) & (yy < line[None, :] + 70 + rng.uniform(0, 40))).astype(np.float32)
            img = add_layer(img, cap, snow, 0.85)
        img = mist(img, base + 120, 80, "#e9f0f6", 0.45)
    # pinheiros nevados
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    x = -40
    while x < W + 40:
        h = rng.uniform(160, 340); w = h * 0.38; yb = 1300 + rng.uniform(-30, 40)
        for t in range(4):
            yt = yb - h + t * h * 0.22
            d.polygon([(x, yt), (x - w / 2 * (0.5 + t * 0.2), yt + h * 0.32), (x + w / 2 * (0.5 + t * 0.2), yt + h * 0.32)], fill=255)
        x += w * rng.uniform(0.5, 1.1)
    trees = blur_layer(c, 1)
    img = add_layer(img, trees, "#22323f")
    img = fill_below(img, np.full(W, 1350.0), "#eef3f7")
    # neve caindo
    snow = Image.new("L", (W, H), 0); d = ImageDraw.Draw(snow)
    for _ in range(1800):
        x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(1.5, 5)
        d.ellipse([x - r, y - r, x + r, y + r], fill=int(rng.uniform(120, 255)))
    img = add_layer(img, blur_layer(snow, 1.2), "#ffffff", 0.8)
    img = vignette(img, 0.3)
    save(grain(img, rng, 2), "montanha-nevada")


# ---------------------------------------------------------------- Fundo do mar
def fundo_mar():
    rng = np.random.default_rng(303)
    img = vgrad([(0, "#1d8fb0"), (0.35, "#0d5c80"), (0.75, "#06304a"), (1, "#031a2a")])
    # raios de luz
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for _ in range(14):
        x = rng.uniform(200, W - 200); w = rng.uniform(40, 160); sk = rng.uniform(-500, 500)
        d.polygon([(x, -10), (x + w, -10), (x + w + sk + 200, H), (x + sk - 100, H)], fill=int(rng.uniform(40, 90)))
    rays = blur_layer(c, 40) * np.linspace(1, 0.1, H)[:, None]
    img = add_layer(img, rays, "#9fe6ff", 0.5)
    # cáusticas na superfície
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    caus = (np.sin(xx / 37 + np.sin(yy / 23) * 2) * np.sin(yy / 29 + np.sin(xx / 41) * 2)) > 0.75
    img += (caus * np.exp(-yy / 220))[..., None] * hexrgb("#bff3ff") * 0.25
    # fundo de areia e corais
    floor = ridge(rng, 1220, 60)
    img = fill_below(img, floor, "#0b2a33")
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    cols = ["#e0607e", "#f2a65a", "#7b5cd6", "#3fb7a0", "#ff8aa8"]
    for _ in range(26):
        x = rng.uniform(0, W); yb = floor[int(min(W - 1, max(0, x)))] + 20; col = cols[rng.integers(len(cols))]
        for _ in range(int(rng.integers(3, 7))):
            ang = rng.uniform(-1.1, 1.1); ln = rng.uniform(60, 190)
            d.line([(x, yb), (x + math.sin(ang) * ln, yb - math.cos(ang) * ln)], fill=col, width=int(rng.integers(8, 16)))
        d.ellipse([x - 40, yb - 30, x + 40, yb + 10], fill=col)
    coral = to_np(c.filter(ImageFilter.GaussianBlur(2)))
    mask = (coral.sum(-1) > 10).astype(np.float32)
    img = img * (1 - mask[..., None] * 0.85) + coral * 0.85 * mask[..., None] * 0.7
    # peixinhos e bolhas
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for _ in range(40):
        x, y, s = rng.uniform(200, W - 200), rng.uniform(250, 1000), rng.uniform(10, 26)
        d.ellipse([x - s * 1.6, y - s * 0.6, x + s * 1.6, y + s * 0.6], fill=200)
        d.polygon([(x + s * 1.4, y), (x + s * 2.4, y - s * 0.7), (x + s * 2.4, y + s * 0.7)], fill=200)
    img = add_layer(img, blur_layer(c, 1), "#ffd07a", 0.75)
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for _ in range(160):
        x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(3, 12)
        d.ellipse([x - r, y - r, x + r, y + r], outline=200, width=2)
    img = add_layer(img, blur_layer(c, 0.8), "#d8f6ff", 0.5)
    img = vignette(img, 0.55)
    save(grain(img, rng, 3), "fundo-do-mar")


# ---------------------------------------------------------------- Cyberpunk neon
def cyberpunk():
    rng = np.random.default_rng(404)
    img = vgrad([(0, "#0a0418"), (0.5, "#2a0a3a"), (0.7, "#5a1450"), (1, "#0a0614")])
    img = radial(1280, 820, 1400, "#ff2e88", 0.25, img)
    for layer, (dark, lit, hmin, hmax, wmin, wmax) in enumerate([
            ("#1a0e2e", "#4a2a7a", 300, 800, 120, 260), ("#120820", "#7a2a9a", 450, 1100, 160, 320), ("#08040f", "#ff3ea5", 600, 1300, 200, 420)]):
        c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
        m = Image.new("L", (W, H), 0); md = ImageDraw.Draw(m)
        x = -50
        while x < W:
            w = rng.uniform(wmin, wmax); h = rng.uniform(hmin, hmax)
            d.rectangle([x, H - h, x + w, H], fill=dark); md.rectangle([x, H - h, x + w, H], fill=255)
            for wy in range(int(H - h + 20), H, 26):
                for wx in range(int(x + 10), int(x + w - 10), 18):
                    if rng.random() < 0.3:
                        d.rectangle([wx, wy, wx + 8, wy + 12], fill=lit if rng.random() < 0.7 else "#33e1ff")
            x += w + rng.uniform(5, 40)
        b = to_np(c); mk = np.asarray(m).astype(np.float32)[..., None] / 255
        img = img * (1 - mk) + b * mk
        img = mist(img, H - 250 - layer * 120, 90, "#ff2e88", 0.18)
    # letreiros neon
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    for _ in range(12):
        x, y = rng.uniform(100, W - 300), rng.uniform(500, 1200)
        col = ["#ff2e88", "#33e1ff", "#b84dff", "#ffe14d"][rng.integers(4)]
        if rng.random() < 0.5:
            d.rectangle([x, y, x + rng.uniform(120, 260), y + 34], outline=col, width=5)
        else:
            d.rectangle([x, y, x + 30, y + rng.uniform(140, 300)], outline=col, width=5)
    neon = to_np(c)
    img += to_np(c.filter(ImageFilter.GaussianBlur(18))) * 1.4 + neon * 0.9
    # chuva fina
    rain = Image.new("L", (W, H), 0); d = ImageDraw.Draw(rain)
    for _ in range(2200):
        x, y, ln = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(20, 60)
        d.line([(x, y), (x - 6, y + ln)], fill=int(rng.uniform(30, 90)))
    img = add_layer(img, blur_layer(rain, 0.5), "#c9a8ff", 0.5)
    img = vignette(img, 0.5)
    save(grain(img, rng, 4), "cyberpunk-neon")


# ---------------------------------------------------------------- Chuva na janela (cidade à noite)
def chuva_janela():
    rng = np.random.default_rng(505)
    img = vgrad([(0, "#0b1424"), (0.6, "#1a2a44"), (1, "#0d1220")])
    # luzes da cidade desfocadas (bokeh)
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    cols = ["#ffb35c", "#ffd88a", "#ff6b6b", "#6bc7ff", "#ffffff", "#ff9e45"]
    for _ in range(260):
        x, y, r = rng.uniform(0, W), rng.uniform(H * 0.35, H), rng.uniform(14, 70)
        d.ellipse([x - r, y - r, x + r, y + r], fill=cols[rng.integers(len(cols))])
    bokeh = to_np(c.filter(ImageFilter.GaussianBlur(26)))
    img += bokeh * 0.55
    img = radial(W / 2, H * 0.75, 1400, "#ff9e45", 0.15, img)
    # gotas no vidro
    drops = Image.new("L", (W, H), 0); d = ImageDraw.Draw(drops)
    hl = Image.new("L", (W, H), 0); dh = ImageDraw.Draw(hl)
    for _ in range(900):
        x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(3, 16)
        d.ellipse([x - r, y - r * 1.15, x + r, y + r * 1.15], fill=255)
        dh.ellipse([x - r * 0.45, y - r * 0.8, x - r * 0.05, y - r * 0.3], fill=255)
        if r > 10 and rng.random() < 0.4:  # escorrendo
            ln = rng.uniform(80, 400)
            pts = [(x + math.sin(t / 9) * 4, y + t) for t in range(0, int(ln), 6)]
            d.line(pts, fill=200, width=max(2, int(r * 0.5)))
    drop = blur_layer(drops, 1.2)
    sharp = to_np(c.filter(ImageFilter.GaussianBlur(6))) * 0.5 + img * 0.4
    img = img * (1 - drop[..., None] * 0.8) + sharp * drop[..., None] * 0.8
    img = add_layer(img, blur_layer(hl, 1), "#ffffff", 0.35)
    # moldura da janela
    img = add_layer(img, np.pad(np.ones((H, 40)), ((0, 0), (W // 2 - 20, W - W // 2 - 20)))[:, :W], "#0a0d14", 0.9)
    img = vignette(img, 0.6)
    save(grain(img, rng, 4), "chuva-na-janela")


# ---------------------------------------------------------------- Estação espacial
def estacao():
    rng = np.random.default_rng(606)
    img = vgrad([(0, "#02030a"), (1, "#060a18")])
    img = stars(img, rng, 0.0008)
    # Terra vista de cima (curva no canto inferior)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, r = 1600, 3300, 2300
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    planet = np.clip((r - dist) / 4, 0, 1)
    noise = rng.normal(0, 1, (H // 24, W // 24)).astype(np.float32)
    noise = np.asarray(Image.fromarray(((noise - noise.min()) / np.ptp(noise) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(30))).astype(np.float32) / 255
    earth = hexrgb("#1c4f8a") * (1 - noise[..., None]) + hexrgb("#2f6e4a") * noise[..., None] * (noise[..., None] > 0.55)
    n2 = rng.normal(0, 1, (H // 10, W // 10)).astype(np.float32)
    n2 = np.asarray(Image.fromarray(((n2 - n2.min()) / np.ptp(n2) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(14))).astype(np.float32) / 255
    clouds = np.clip((n2 - 0.52) * 5, 0, 1)[..., None]
    earth = earth * (1 - clouds * 0.6) + 230 * clouds * 0.6
    shade = np.clip((xx - 600) / 2200, 0.15, 1)[..., None]
    img = img * (1 - planet[..., None]) + earth * shade * planet[..., None]
    atm = np.exp(-np.abs(dist - r) / 30)
    img += atm[..., None] * hexrgb("#6fc3ff") * 0.8 * shade
    # módulo da estação (silhueta com painéis)
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    ox, oy = 700, 420
    d.rectangle([ox, oy, ox + 900, oy + 70], fill="#8a93a3")
    for k in range(4):
        px = ox + 60 + k * 220
        d.rectangle([px, oy - 260, px + 140, oy - 10], fill="#1b2c5c", outline="#c9a64a", width=4)
        d.rectangle([px, oy + 80, px + 140, oy + 330], fill="#1b2c5c", outline="#c9a64a", width=4)
        for g_ in range(1, 6):
            d.line([(px, oy - 260 + g_ * 42), (px + 140, oy - 260 + g_ * 42)], fill="#3a5aa0", width=2)
            d.line([(px, oy + 80 + g_ * 42), (px + 140, oy + 80 + g_ * 42)], fill="#3a5aa0", width=2)
    d.ellipse([ox + 380, oy - 50, ox + 520, oy + 120], fill="#b9c0cc")
    st = to_np(c); mk = (st.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + st * mk * 0.9
    img = radial(0, 0, 1600, "#ffffff", 0.08, img)
    img = vignette(img, 0.4)
    save(grain(img, rng, 2), "estacao-espacial")


# ---------------------------------------------------------------- Templo zen
def templo():
    rng = np.random.default_rng(707)
    img = vgrad([(0, "#e9d9c4"), (0.55, "#f3e6d3"), (1, "#c9b59a")])
    img = sun(img, 1800, 420, 150, "#d9483b", "#f2b9a0", 2.0)
    for i, (base, rough, col) in enumerate([(620, 220, "#c9b8a6"), (760, 150, "#a8978a")]):
        img = fill_below(img, ridge(rng, base, rough), col)
        img = mist(img, base + 80, 60, "#efe3d2", 0.6)
    # torii em silhueta
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    tx, ty = 900, 1250
    d.rectangle([tx - 260, ty - 560, tx - 215, ty], fill=255)
    d.rectangle([tx + 215, ty - 560, tx + 260, ty], fill=255)
    d.polygon([(tx - 380, ty - 600), (tx + 380, ty - 600), (tx + 420, ty - 650), (tx - 420, ty - 650)], fill=255)
    d.rectangle([tx - 310, ty - 520, tx + 310, ty - 485], fill=255)
    torii = blur_layer(c, 1)
    img = add_layer(img, torii, "#a8322b")
    # chão de areia rastelada
    img = fill_below(img, np.full(W, 1250.0), "#d8c8b0")
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    rake = ((np.sin((yy - 1250) / 7 + np.sin(xx / 300) * 2) > 0.7) & (yy > 1250)).astype(np.float32)
    img = add_layer(img, rake, "#bfae94", 0.6)
    # galho de cerejeira
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    d.line([(W, 80), (2200, 180), (1950, 160), (1750, 260)], fill=255, width=18)
    d.line([(2200, 180), (2100, 330)], fill=255, width=10)
    branch = blur_layer(c, 1)
    img = add_layer(img, branch, "#3a2a24")
    p = Image.new("L", (W, H), 0); d = ImageDraw.Draw(p)
    for _ in range(260):
        x, y, r = rng.uniform(1700, W), rng.uniform(60, 400), rng.uniform(5, 13)
        d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    for _ in range(40):
        x, y, r = rng.uniform(800, W), rng.uniform(300, 1300), rng.uniform(4, 8)
        d.ellipse([x - r, y - r * 0.6, x + r, y + r * 0.6], fill=220)
    img = add_layer(img, blur_layer(p, 0.8), "#f2a8b8", 0.85)
    img = vignette(img, 0.3)
    save(grain(img, rng, 3), "templo-zen")


# ---------------------------------------------------------------- Fazenda ao amanhecer
def fazenda():
    rng = np.random.default_rng(808)
    img = vgrad([(0, "#7fa8d6"), (0.35, "#f5c9a0"), (0.5, "#ffe0a8"), (1, "#a8c47a")])
    img = sun(img, 700, 720, 110, "#fff4d2", "#ffc27a", 3.0)
    for base, rough, col in [(700, 80, "#9fb88a"), (790, 70, "#7fa060"), (900, 60, "#5e8a44")]:
        img = fill_below(img, ridge(rng, base, rough), col)
        img = mist(img, base + 30, 50, "#f8e2c0", 0.4)
    # plantação em perspectiva
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    field = yy > 1000
    rows = (np.sin((xx - W / 2) / np.maximum(yy - 880, 1) * 60) > 0.3) & field
    img = add_layer(img, rows.astype(np.float32), "#4a7a34", 0.6)
    img = add_layer(img, field.astype(np.float32) * 0.0 + (field & ~rows).astype(np.float32), "#8a6a3a", 0.35)
    # celeiro, cerca e árvore
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    bx, by = 1650, 960
    d.rectangle([bx, by - 200, bx + 320, by], fill="#a83a2e")
    d.polygon([(bx - 30, by - 200), (bx + 160, by - 330), (bx + 350, by - 200)], fill="#7a2a22")
    d.rectangle([bx + 120, by - 130, bx + 200, by], fill="#f2e6d0")
    d.line([(bx + 120, by - 130), (bx + 200, by)], fill="#a83a2e", width=6)
    d.line([(bx + 200, by - 130), (bx + 120, by)], fill="#a83a2e", width=6)
    d.rectangle([bx + 360, by - 300, bx + 430, by], fill="#d9d2c4")
    d.ellipse([bx + 360, by - 330, bx + 430, by - 270], fill="#b9b2a4")
    for x in range(0, W, 140):
        d.rectangle([x, 1100, x + 14, 1190], fill="#6a4a2a")
    d.rectangle([0, 1120, W, 1130], fill="#6a4a2a"); d.rectangle([0, 1155, W, 1165], fill="#6a4a2a")
    d.rectangle([380, 700, 420, 1000], fill="#3a2a1a")
    d.ellipse([230, 520, 570, 800], fill="#3f6a2e")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    img = mist(img, 980, 60, "#fbe6c8", 0.35)
    img = vignette(img, 0.3)
    save(grain(img, rng, 3), "fazenda-amanhecer")


ALL = {"praia-entardecer": praia, "montanha-nevada": montanha, "fundo-do-mar": fundo_mar, "cyberpunk-neon": cyberpunk,
       "chuva-na-janela": chuva_janela, "estacao-espacial": estacao, "templo-zen": templo, "fazenda-amanhecer": fazenda}

if __name__ == "__main__":
    names = sys.argv[2:] or list(ALL)
    for n in names:
        ALL[n]()
