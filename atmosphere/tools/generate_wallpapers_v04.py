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


# ---------------------------------------------------------------- Biblioteca antiga
def biblioteca():
    rng = np.random.default_rng(909)
    img = vgrad([(0, "#140d08"), (1, "#22160d")])
    c = Image.new("RGB", (W, H), "#140d08"); d = ImageDraw.Draw(c)
    spines = ["#5a2d1a", "#3d2516", "#6b3a1e", "#2a3a2c", "#4a1f1a", "#7a5530", "#33261a", "#5c4428"]
    # estantes altas em arco, com escada
    for col_x in range(0, W, 640):
        d.rectangle([col_x, 0, col_x + 30, H], fill="#2a1a0e")
        for row in range(7):
            y0 = 60 + row * 200; x = col_x + 40
            while x < col_x + 610:
                w = int(rng.integers(18, 44)); h = int(rng.integers(110, 175))
                d.rectangle([x, y0 + 185 - h, x + w, y0 + 185], fill=spines[rng.integers(len(spines))])
                if rng.random() < 0.5: d.rectangle([x + 2, y0 + 185 - h + 14, x + w - 2, y0 + 185 - h + 18], fill="#a8843e")
                x += w + 2
            d.rectangle([col_x, y0 + 185, col_x + 640, y0 + 200], fill="#3a2414")
    d.line([(1500, 60), (1300, H)], fill="#4a2e18", width=22); d.line([(1640, 60), (1440, H)], fill="#4a2e18", width=22)
    for k in range(14):
        y = 120 + k * 95; t = (y - 60) / (H - 60)
        d.line([(1500 - 200 * t, y), (1640 - 200 * t, y)], fill="#4a2e18", width=14)
    img = to_np(c.filter(ImageFilter.GaussianBlur(3))) * 0.5
    # janela alta com luz entrando e poeira
    img = radial(2200, 300, 1500, "#f5c77a", 0.45, img)
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    d.polygon([(2050, 0), (2350, 0), (1500, H), (700, H)], fill=70)
    img = add_layer(img, blur_layer(c, 60), "#ffd896", 0.5)
    dust = rng.random((H, W)) > 0.9993
    img[dust] = np.maximum(img[dust], 200)
    # mesa com vela e livro aberto
    img = fill_below(img, np.full(W, 1240.0), "#2a170b")
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    d.polygon([(860, 1230), (1180, 1200), (1500, 1230), (1180, 1260)], fill="#e8dcc0")
    d.line([(1180, 1200), (1180, 1260)], fill="#9a8a6a", width=3)
    d.rectangle([600, 1100, 640, 1230], fill="#efe6d0")
    d.ellipse([608, 1060, 632, 1100], fill="#ffcf6a")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    img = radial(620, 1080, 600, "#ff9a3c", 0.45, img)
    img = vignette(img, 0.75)
    save(grain(img, rng, 4), "biblioteca-antiga")


# ---------------------------------------------------------------- Café parisiense
def cafe_paris():
    rng = np.random.default_rng(1010)
    img = vgrad([(0, "#f3d9b8"), (0.5, "#e8b98a"), (1, "#7a4a30")])
    # rua lá fora (pela vitrine), prédios claros com sacadas
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    x = 0
    while x < W:
        w = rng.uniform(300, 520); top = rng.uniform(80, 260)
        d.rectangle([x, top, x + w - 10, 980], fill=["#efe2cc", "#e6d2b4", "#f2e8d8"][rng.integers(3)])
        d.polygon([(x - 10, top), (x + w, top), (x + w - 40, top - 70), (x + 30, top - 70)], fill="#6a7a8a")
        for wy in range(int(top + 60), 940, 150):
            for wx in range(int(x + 40), int(x + w - 80), 110):
                d.rectangle([wx, wy, wx + 60, wy + 100], fill="#5a6a7a")
                d.rectangle([wx - 8, wy + 90, wx + 68, wy + 100], fill="#2a2a2a")
        x += w
    out = to_np(c.filter(ImageFilter.GaussianBlur(7)))
    mk = (out.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk * 0.85) + out * mk * 0.85
    img = radial(1700, 300, 1600, "#fff0d0", 0.35, img)
    # moldura da vitrine e toldo listrado
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    for i in range(0, W, 120):
        d.rectangle([i, 0, i + 60, 110], fill="#b23a3a"); d.rectangle([i + 60, 0, i + 120, 110], fill="#f3ead8")
    for i in range(0, W + 1, 120):
        d.pieslice([i - 60, 70, i + 60, 150], 0, 180, fill="#b23a3a" if (i // 120) % 2 == 0 else "#f3ead8")
    for xx in (0, 853, 1706, W - 40):
        d.rectangle([xx, 110, xx + 40, 1000], fill="#2c3a2e")
    d.rectangle([0, 980, W, 1020], fill="#2c3a2e")
    # mesa de mármore, xícara e croissant
    d.ellipse([700, 1080, 1900, 1380], fill="#ece7e0")
    d.rectangle([1260, 1230, 1340, H], fill="#3a3a3a")
    d.ellipse([1050, 1150, 1330, 1240], fill="#ffffff")
    d.rectangle([1120, 1060, 1260, 1190], fill="#ffffff"); d.ellipse([1120, 1040, 1260, 1080], fill="#5a3420")
    d.arc([1240, 1090, 1310, 1160], 270, 90, fill="#ffffff", width=14)
    d.chord([1450, 1130, 1700, 1250], 180, 360, fill="#d9953a"); d.chord([1450, 1170, 1700, 1230], 0, 180, fill="#b8742a")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    st = Image.new("L", (W, H), 0); d = ImageDraw.Draw(st)
    for k in range(3):
        pts = [(1170 + k * 30 + math.sin(t / 18 + k) * 18, 1030 - t) for t in range(0, 260, 6)]
        d.line(pts, fill=120, width=6)
    img = add_layer(img, blur_layer(st, 8), "#ffffff", 0.5)
    img = vignette(img, 0.4)
    save(grain(img, rng, 3), "cafe-parisiense")


# ---------------------------------------------------------------- Tempestade na cabana
def tempestade():
    rng = np.random.default_rng(1111)
    img = vgrad([(0, "#0e1218"), (0.5, "#1e2632"), (1, "#0a0c10")])
    noise = rng.normal(0, 1, (H // 20, W // 20)).astype(np.float32)
    noise = np.asarray(Image.fromarray(((noise - noise.min()) / np.ptp(noise) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(40))).astype(np.float32) / 255
    img += (noise[..., None] * np.linspace(1, 0.2, H)[:, None, None]) * hexrgb("#3a4656") * 0.8
    # relâmpago
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    x, y = 1900, 0; pts = [(x, y)]
    while y < 820:
        x += rng.uniform(-70, 70); y += rng.uniform(30, 70); pts.append((x, y))
        if rng.random() < 0.15:
            bx, by = x, y
            br = [(bx, by)]
            for _ in range(5): bx += rng.uniform(-90, 40); by += rng.uniform(30, 60); br.append((bx, by))
            d.line(br, fill=160, width=3)
    d.line(pts, fill=255, width=6)
    img = add_layer(img, blur_layer(c, 2), "#e8f0ff")
    img += blur_layer(c, 60)[..., None] * hexrgb("#9fb8ff") * 0.6
    img = radial(1900, 300, 1400, "#6a7fa8", 0.25, img)
    for base, rough, col in [(820, 120, "#141a20"), (960, 80, "#0c1014")]:
        img = fill_below(img, ridge(rng, base, rough), col)
    # pinheiros curvados pelo vento + cabana iluminada
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    x = -50
    while x < W + 50:
        h = rng.uniform(260, 480); w = h * 0.35; yb = 1150 + rng.uniform(-20, 30); lean = 40
        for t in range(4):
            yt = yb - h + t * h * 0.22
            d.polygon([(x + lean * (1 - t / 4), yt), (x - w / 2 * (0.5 + t * 0.2), yt + h * 0.32), (x + w / 2 * (0.5 + t * 0.2), yt + h * 0.32)], fill="#080b0e")
        x += w * rng.uniform(0.5, 1.0)
        if 820 < x < 1500: x = 1500
    cx, gy = 1150, 1200
    d.rectangle([cx - 230, gy - 210, cx + 230, gy], fill="#1a120c")
    d.polygon([(cx - 290, gy - 200), (cx, gy - 390), (cx + 290, gy - 200)], fill="#120c08")
    for wx in (cx - 160, cx + 60):
        d.rectangle([wx, gy - 160, wx + 100, gy - 80], fill="#ffb24a")
    d.rectangle([0, gy, W, H], fill="#07090b")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    for wx in (cx - 110, cx + 110):
        img = radial(wx, gy - 120, 380, "#ff8a2a", 0.45, img)
    rain = Image.new("L", (W, H), 0); d = ImageDraw.Draw(rain)
    for _ in range(5000):
        x, y, ln = rng.uniform(0, W + 300), rng.uniform(0, H), rng.uniform(40, 110)
        d.line([(x, y), (x - ln * 0.35, y + ln)], fill=int(rng.uniform(40, 120)))
    img += blur_layer(rain, 0.6)[..., None] * 120
    img = vignette(img, 0.6)
    save(grain(img, rng, 4), "tempestade-na-cabana")


# ---------------------------------------------------------------- Floresta japonesa (bambuzal)
def floresta_jp():
    rng = np.random.default_rng(1212)
    img = vgrad([(0, "#cfe3c0"), (0.5, "#a9cc94"), (1, "#3e6a3a")])
    img = radial(1300, 200, 1500, "#f6ffe8", 0.55, img)
    for layer, (n, wmin, wmax, col, blur) in enumerate([(70, 14, 26, "#8fb87a", 6), (45, 24, 40, "#5f9a52", 3), (22, 40, 70, "#2f5e2c", 1)]):
        c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
        for _ in range(n):
            x = rng.uniform(-50, W + 50); w = rng.uniform(wmin, wmax); tilt = rng.uniform(-60, 60)
            d.polygon([(x, H), (x + w, H), (x + w + tilt, 0), (x + tilt, 0)], fill=255)
            for ny in range(int(rng.uniform(80, 200)), H, int(rng.uniform(160, 260))):
                t = 1 - ny / H
                d.rectangle([x + tilt * t - 3, ny, x + w + tilt * t + 3, ny + 5], fill=0)
            for _ in range(4):  # folhas
                ly = rng.uniform(50, 700); lx = x + tilt * (1 - ly / H)
                for k in range(3):
                    ang = rng.uniform(-0.8, 0.8) + (math.pi if rng.random() < 0.5 else 0)
                    d.polygon([(lx, ly), (lx + math.cos(ang) * 120, ly + math.sin(ang) * 40 + 20), (lx + math.cos(ang) * 60, ly + 18)], fill=255)
        img = add_layer(img, blur_layer(c, blur), col)
        img = mist(img, 900 - layer * 100, 200, "#e6f2d8", 0.25)
    # trilha de pedras e lanterna
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    for k in range(9):
        t = k / 8; y = 1180 + t * 240; x = 1280 + math.sin(t * 3) * 120; s = 60 + t * 120
        d.ellipse([x - s, y - s * 0.3, x + s, y + s * 0.3], fill="#b9b8a8")
    lx = 1750
    d.rectangle([lx - 20, 960, lx + 20, 1220], fill="#8a8a80"); d.rectangle([lx - 80, 900, lx + 80, 960], fill="#9a9a90")
    d.polygon([(lx - 130, 900), (lx + 130, 900), (lx, 820)], fill="#7a7a70"); d.rectangle([lx - 40, 915, lx + 40, 950], fill="#ffd27a")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    img = vignette(img, 0.45)
    save(grain(img, rng, 3), "floresta-japonesa")


# ---------------------------------------------------------------- Lo-fi aconchegante
def lofi():
    rng = np.random.default_rng(1313)
    img = vgrad([(0, "#2a2140"), (1, "#3a2a48")])
    # janela com céu de fim de tarde roxo e cidade
    wx0, wy0, wx1, wy1 = 1300, 160, 2350, 900
    sky = vgrad([(0, "#5a3a8a"), (0.3, "#c46a8a"), (0.55, "#f2a679"), (1, "#f2a679")])
    win = np.zeros((H, W), np.float32); win[wy0:wy1, wx0:wx1] = 1
    img = img * (1 - win[..., None]) + sky * win[..., None]
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    x = wx0
    while x < wx1:
        w = rng.uniform(50, 130); h = rng.uniform(120, 380)
        d.rectangle([x, wy1 - h, x + w, wy1], fill=255); x += w + 4
    img = add_layer(img, np.asarray(c).astype(np.float32) / 255 * win, "#3a2a58")
    lights = (rng.random((H, W)) > 0.9985) & (np.asarray(c) > 0) & (win > 0)
    img[lights] = hexrgb("#ffd27a")
    # quarto: escrivaninha, luminária, plantas, fones
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    d.rectangle([wx0 - 30, wy0 - 30, wx1 + 30, wy0], fill="#1c1428"); d.rectangle([wx0 - 30, wy1, wx1 + 30, wy1 + 30], fill="#1c1428")
    d.rectangle([wx0 - 30, wy0, wx0, wy1], fill="#1c1428"); d.rectangle([wx1, wy0, wx1 + 30, wy1], fill="#1c1428")
    d.rectangle([(wx0 + wx1) // 2 - 12, wy0, (wx0 + wx1) // 2 + 12, wy1], fill="#1c1428")
    d.rectangle([0, 1080, W, 1140], fill="#5a3a3a"); d.rectangle([0, 1140, W, H], fill="#1a1222")
    d.rectangle([500, 820, 1100, 1080], fill="#2a2236"); d.rectangle([520, 840, 1080, 1060], fill="#3a5a8a")
    d.rectangle([760, 1060, 840, 1080], fill="#2a2236")
    d.line([(380, 1080), (330, 760), (450, 660)], fill="#2a2236", width=14); d.polygon([(400, 640), (520, 640), (560, 740), (360, 740)], fill="#2a2236")
    d.rectangle([2450, 940, 2560, 1080], fill="#a8644a")
    for k in range(9):
        ang = -math.pi / 2 + rng.uniform(-1.2, 1.2)
        d.ellipse([2505 + math.cos(ang) * 120 - 30, 940 + math.sin(ang) * 140 - 15, 2505 + math.cos(ang) * 120 + 30, 940 + math.sin(ang) * 140 + 15], fill="#3f7a4a")
    d.rectangle([1200, 1040, 1420, 1080], fill="#e6d6c0"); d.rectangle([1200, 1020, 1400, 1040], fill="#c94f5a")
    d.ellipse([1500, 1010, 1580, 1080], fill="#f2e6d6")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    img = radial(460, 760, 900, "#ffbf6a", 0.45, img)
    img = radial(800, 950, 500, "#6a9aff", 0.15, img)
    img = vignette(img, 0.5)
    save(grain(img, rng, 6), "lofi-aconchegante")


# ---------------------------------------------------------------- Trem noturno
def trem_noturno():
    rng = np.random.default_rng(1414)
    img = vgrad([(0, "#060a18"), (0.6, "#14203a"), (1, "#0a0f1c")])
    img = stars(img, rng, 0.0006, below=700)
    img = sun(img, 600, 260, 70, "#f2f0e0", "#3a4a7a", 4.0)  # lua
    for base, rough, col in [(720, 140, "#101830"), (820, 90, "#0a1022")]:
        img = fill_below(img, ridge(rng, base, rough), col)
    img = mist(img, 830, 50, "#2a3a5a", 0.4)
    # ponte e trem com janelas acesas, reflexo no lago
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    d.rectangle([0, 900, W, 925], fill="#05070d")
    for px in range(0, W, 260):
        d.rectangle([px, 925, px + 30, 1060], fill="#05070d")
        d.arc([px + 30, 925, px + 260, 1150], 180, 360, fill="#05070d", width=16)
    x = 300
    for car in range(6):
        w = 330
        d.rounded_rectangle([x, 760, x + w, 900], radius=18, fill="#0b0f18")
        for k in range(6):
            d.rectangle([x + 22 + k * 50, 790, x + 56 + k * 50, 840], fill="#ffcf7a")
        x += w + 14
    d.polygon([(x, 900), (x, 760), (x + 120, 790), (x + 170, 900)], fill="#0b0f18")
    d.ellipse([x + 120, 820, x + 160, 850], fill="#fff2c0")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    glow = (f[..., 0] > 200).astype(np.float32)
    img += np.asarray(Image.fromarray((glow * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(25))).astype(np.float32)[..., None] / 255 * hexrgb("#ffb84a") * 0.9
    top = img[1060 - (H - 1060):1060][::-1]
    yy = np.arange(H - 1060)[:, None, None]
    img[1060:] = top * 0.45 + hexrgb("#0a1022") * 0.55 + np.sin(yy / 2.5) * 3
    img = vignette(img, 0.55)
    save(grain(img, rng, 3), "trem-noturno")


# ---------------------------------------------------------------- Minimalista monocromático
def minimalista():
    rng = np.random.default_rng(1515)
    img = vgrad([(0, "#eeeeec"), (1, "#dcdcda")])
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # sombra suave de uma janela e um círculo central
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for k in range(4):
        d.polygon([(200 + k * 260, 0), (400 + k * 260, 0), (900 + k * 260, H), (700 + k * 260, H)], fill=255)
    img = add_layer(img, blur_layer(c, 50), "#c9c9c7", 0.35)
    circ = np.clip((420 - np.sqrt((xx - 1700) ** 2 + (yy - 640) ** 2)) / 2, 0, 1)
    img = add_layer(img, circ, "#1e1e1e")
    line = ((np.abs(yy - 1100) < 2) & (xx > 400) & (xx < 2160)).astype(np.float32)
    img = add_layer(img, line, "#1e1e1e")
    img = vignette(img, 0.12)
    save(grain(img, rng, 2.5), "minimalista-monocromatico")


# ---------------------------------------------------------------- Rosa (sonho cor-de-rosa)
def rosa():
    rng = np.random.default_rng(1616)
    img = vgrad([(0, "#ffb3d1"), (0.45, "#ffd6e7"), (0.7, "#ffe9f2"), (1, "#f7a6c8")])
    img = sun(img, 1280, 560, 160, "#fff6fb", "#ffc2dc", 3.0)
    # nuvens de algodão-doce
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for _ in range(26):
        cx, cy = rng.uniform(-100, W + 100), rng.uniform(150, 900)
        for _ in range(9):
            r = rng.uniform(60, 150); ox, oy = rng.uniform(-200, 200), rng.uniform(-40, 40)
            d.ellipse([cx + ox - r, cy + oy - r * 0.7, cx + ox + r, cy + oy + r * 0.7], fill=255)
    clouds = blur_layer(c, 14)
    img = add_layer(img, clouds, "#fff0f6", 0.85)
    img = add_layer(img, np.roll(clouds, 18, axis=0) - clouds > 0.2, "#f7a6c8", 0.0)
    # colinas com flores
    for base, rough, col in [(980, 60, "#f59ac0"), (1100, 50, "#e8789f")]:
        img = fill_below(img, ridge(rng, base, rough), col)
    c = Image.new("RGB", (W, H), (0, 0, 0)); d = ImageDraw.Draw(c)
    for _ in range(420):
        x, y = rng.uniform(0, W), rng.uniform(1120, H); s = rng.uniform(6, 16) * (0.6 + (y - 1120) / 400)
        col = ["#ffffff", "#ffe066", "#ff5c9a", "#c77dff"][rng.integers(4)]
        for k in range(5):
            a = k * 2 * math.pi / 5
            d.ellipse([x + math.cos(a) * s - s * 0.6, y + math.sin(a) * s - s * 0.6, x + math.cos(a) * s + s * 0.6, y + math.sin(a) * s + s * 0.6], fill=col)
        d.ellipse([x - s * 0.4, y - s * 0.4, x + s * 0.4, y + s * 0.4], fill="#ffd23f")
    f = to_np(c); mk = (f.sum(-1) > 5).astype(np.float32)[..., None]
    img = img * (1 - mk) + f * mk
    # brilhos e coraçõezinhos
    c = Image.new("L", (W, H), 0); d = ImageDraw.Draw(c)
    for _ in range(70):
        x, y, s = rng.uniform(0, W), rng.uniform(0, 1000), rng.uniform(6, 18)
        d.polygon([(x, y - s), (x + s * 0.25, y - s * 0.25), (x + s, y), (x + s * 0.25, y + s * 0.25), (x, y + s), (x - s * 0.25, y + s * 0.25), (x - s, y), (x - s * 0.25, y - s * 0.25)], fill=255)
    for _ in range(18):
        x, y, s = rng.uniform(100, W - 100), rng.uniform(100, 900), rng.uniform(14, 30)
        d.ellipse([x - s, y - s, x, y]); d.ellipse([x - s, y - s, x, y], fill=255); d.ellipse([x, y - s, x + s, y], fill=255)
        d.polygon([(x - s, y - s * 0.45), (x + s, y - s * 0.45), (x, y + s)], fill=255)
    img = add_layer(img, blur_layer(c, 1), "#ffffff", 0.9)
    img = vignette(img, 0.18)
    save(grain(img, rng, 2), "rosa-encantado")


ALL = {"praia-entardecer": praia, "montanha-nevada": montanha, "fundo-do-mar": fundo_mar, "cyberpunk-neon": cyberpunk,
       "chuva-na-janela": chuva_janela, "estacao-espacial": estacao, "templo-zen": templo, "fazenda-amanhecer": fazenda,
       "biblioteca-antiga": biblioteca, "cafe-parisiense": cafe_paris, "tempestade-na-cabana": tempestade, "floresta-japonesa": floresta_jp,
       "lofi-aconchegante": lofi, "trem-noturno": trem_noturno, "minimalista-monocromatico": minimalista, "rosa-encantado": rosa}

if __name__ == "__main__":
    names = sys.argv[2:] or list(ALL)
    for n in names:
        ALL[n]()
