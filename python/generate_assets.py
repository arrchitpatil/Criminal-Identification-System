"""Generates the application's background images, logo, icon and avatar placeholder (original artwork, no stock photos).
Run: python generate_assets.py"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import config

W, H = 1920, 1080
OUT_BG = config.ROOT / "assets" / "backgrounds"
OUT_BR = config.ROOT / "assets" / "branding"


def gradient(c1, c2, angle=35):
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    a = math.radians(angle)
    t = (x * math.cos(a) + y * math.sin(a))
    t = (t - t.min()) / (t.max() - t.min())
    c1, c2 = np.array(c1, np.float32), np.array(c2, np.float32)
    return (c1 + (c2 - c1) * t[..., None])


def glow(base, cx, cy, r, color, strength=.55):
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / r
    k = np.clip(1 - d, 0, 1) ** 2 * strength
    return base + (np.array(color, np.float32) - base) * k[..., None]


def finish(arr, name, vignette=.35, grain=2.5, seed=1):
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    v = np.sqrt(((x - W / 2) / (W / 2)) ** 2 + ((y - H / 2) / (H / 2)) ** 2)
    arr = arr * (1 - vignette * np.clip(v - .35, 0, 1) ** 1.5)[..., None]
    arr = arr + rng.normal(0, grain, arr.shape[:2])[..., None]
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    return img


def overlay(img, draw_fn, blur=0):
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer, "RGBA"))
    if blur:
        layer = layer.filter(ImageFilter.GaussianBlur(blur))
    return Image.alpha_composite(img.convert("RGBA"), layer).convert("RGB")


def network(seed, color, n=70, link=230, alpha=60):
    rng = np.random.default_rng(seed)
    pts = rng.uniform([0, 0], [W, H], (n, 2))

    def fn(d):
        for i in range(n):
            for j in range(i + 1, n):
                dist = np.hypot(*(pts[i] - pts[j]))
                if dist < link:
                    d.line([tuple(pts[i]), tuple(pts[j])], fill=(*color, int(alpha * (1 - dist / link))), width=1)
        for p in pts:
            r = rng.uniform(2, 4.5)
            d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=(*color, 170))
    return fn


def rings(cx, cy, color, count=9, step=95, alpha=46):
    def fn(d):
        for i in range(1, count + 1):
            r = i * step
            d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(*color, max(alpha - i * 3, 8)), width=2)
        for a in range(0, 360, 15):
            r1, r2 = 60, count * step
            x1, y1 = cx + r1 * math.cos(math.radians(a)), cy + r1 * math.sin(math.radians(a))
            x2, y2 = cx + r2 * math.cos(math.radians(a)), cy + r2 * math.sin(math.radians(a))
            d.line([x1, y1, x2, y2], fill=(*color, 14), width=1)
    return fn


def dotgrid(color, step=42, alpha=34):
    def fn(d):
        for x in range(step // 2, W, step):
            for y in range(step // 2, H, step):
                d.ellipse([x - 1.4, y - 1.4, x + 1.4, y + 1.4], fill=(*color, alpha))
    return fn


def hexgrid(color, size=62, alpha=30):
    def fn(d):
        h = math.sqrt(3) * size
        for row in range(-1, int(H / h) + 2):
            for col in range(-1, int(W / (1.5 * size)) + 2):
                cx = col * 1.5 * size
                cy = row * h + (h / 2 if col % 2 else 0)
                pts = [(cx + size * math.cos(math.radians(60 * k)), cy + size * math.sin(math.radians(60 * k))) for k in range(6)]
                d.polygon(pts, outline=(*color, alpha))
    return fn


def face_scan(cx, cy, s, color, alpha=70):
    """Abstract face-scan reticle: corner brackets + wireframe oval + landmark dots."""
    def fn(d):
        w = s
        L = s * .28
        for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            x, y = cx + sx * w, cy + sy * w * 1.15
            d.line([x, y, x - sx * L, y], fill=(*color, alpha + 60), width=4)
            d.line([x, y, x, y - sy * L], fill=(*color, alpha + 60), width=4)
        d.ellipse([cx - w * .62, cy - w * .85, cx + w * .62, cy + w * .85], outline=(*color, alpha), width=2)
        for k in range(1, 6):
            yy = cy - w * .85 + k * (w * 1.7 / 6)
            half = w * .62 * math.sqrt(max(1 - ((yy - cy) / (w * .85)) ** 2, 0))
            d.line([cx - half, yy, cx + half, yy], fill=(*color, alpha // 3), width=1)
        for dx, dy in ((-.28, -.2), (.28, -.2), (0, .05), (-.2, .38), (.2, .38), (0, .52)):
            d.ellipse([cx + dx * w - 5, cy + dy * w - 5, cx + dx * w + 5, cy + dy * w + 5], fill=(*color, 200))
    return fn


def bars(color, seed, alpha=40):
    rng = np.random.default_rng(seed)

    def fn(d):
        n, bw = 26, 46
        x0 = W - n * (bw + 14) - 60
        for i in range(n):
            h = int(rng.uniform(.12, .5) * H * (0.5 + i / n))
            d.rounded_rectangle([x0 + i * (bw + 14), H - 60 - h, x0 + i * (bw + 14) + bw, H - 60], 8, fill=(*color, alpha))
    return fn


def make_backgrounds():
    OUT_BG.mkdir(parents=True, exist_ok=True)
    # 1 login: deep navy -> indigo, network + face-scan
    a = gradient((6, 12, 28), (24, 22, 70), 30)
    a = glow(a, 1500, 300, 700, (52, 90, 230), .55); a = glow(a, 300, 900, 650, (20, 160, 170), .35)
    img = finish(a, "login", seed=1)
    img = overlay(img, network(3, (120, 170, 255)))
    img = overlay(img, face_scan(1380, 520, 260, (110, 200, 255)))
    img.save(OUT_BG / "login_bg.jpg", quality=90)
    # 2 dashboard: slate, dot grid, soft teal glow
    a = gradient((10, 16, 28), (17, 29, 48), 60)
    a = glow(a, 1700, 120, 650, (30, 120, 200), .35); a = glow(a, 200, 1000, 600, (25, 130, 120), .28)
    img = overlay(finish(a, "dash", seed=2), dotgrid((150, 180, 230)))
    img.save(OUT_BG / "dashboard_bg.jpg", quality=90)
    # 3 records: graphite + hex grid, amber accent
    a = gradient((14, 15, 24), (30, 24, 40), 20)
    a = glow(a, 1650, 900, 700, (190, 110, 40), .30); a = glow(a, 250, 150, 600, (70, 80, 200), .28)
    img = overlay(finish(a, "rec", seed=3), hexgrid((170, 160, 220)))
    img.save(OUT_BG / "records_bg.jpg", quality=90)
    # 4 identify: dark teal, radar rings + scan frame
    a = gradient((5, 20, 28), (8, 38, 52), 45)
    a = glow(a, 1300, 540, 800, (20, 170, 160), .38)
    img = overlay(finish(a, "id", seed=4), rings(1300, 540, (80, 230, 210)))
    img = overlay(img, face_scan(1300, 540, 230, (120, 255, 235), 90))
    img.save(OUT_BG / "identify_bg.jpg", quality=90)
    # 5 analytics: violet/blue, translucent bars
    a = gradient((12, 10, 32), (28, 22, 66), 70)
    a = glow(a, 400, 200, 700, (120, 70, 230), .38); a = glow(a, 1600, 900, 700, (40, 110, 220), .3)
    img = overlay(finish(a, "an", seed=5), bars((150, 130, 255), 7))
    img = overlay(img, dotgrid((170, 160, 255), alpha=22))
    img.save(OUT_BG / "analytics_bg.jpg", quality=90)


def make_branding():
    OUT_BR.mkdir(parents=True, exist_ok=True)
    S = 1024
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # shield
    shield = [(S / 2, 60), (900, 190), (900, 520), (S / 2, 960), (124, 520), (124, 190)]
    grad = Image.new("RGBA", (S, S))
    gp = np.zeros((S, S, 4), np.uint8)
    t = np.linspace(0, 1, S)[:, None]
    gp[..., 0] = (50 + 20 * t); gp[..., 1] = (110 - 20 * t) + 0 * t; gp[..., 2] = (240 - 30 * t); gp[..., 3] = 255
    grad = Image.fromarray(gp.astype(np.uint8))
    mask = Image.new("L", (S, S), 0); ImageDraw.Draw(mask).polygon(shield, fill=255)
    im.paste(grad, (0, 0), mask)
    d.polygon(shield, outline=(255, 255, 255, 230), width=14)
    # face-scan glyph
    cx, cy = S / 2, 500
    d.ellipse([cx - 175, cy - 235, cx + 175, cy + 235], outline=(255, 255, 255, 255), width=18)
    d.ellipse([cx - 95, cy - 100, cx - 55, cy - 60], fill="white"); d.ellipse([cx + 55, cy - 100, cx + 95, cy - 60], fill="white")
    d.line([cx, cy - 40, cx - 18, cy + 55, cx + 22, cy + 55], fill="white", width=14, joint="curve")
    d.line([cx - 70, cy + 130, cx + 70, cy + 130], fill=(255, 255, 255, 200), width=12)
    for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        x, y = cx + sx * 255, cy + sy * 290
        d.line([x, y, x - sx * 80, y], fill=(120, 240, 215, 255), width=18)
        d.line([x, y, x, y - sy * 80], fill=(120, 240, 215, 255), width=18)
    im.save(OUT_BR / "logo.png")
    im.resize((256, 256), Image.LANCZOS).save(OUT_BR / "logo_256.png")
    im.save(OUT_BR / "app.ico", sizes=[(16, 16), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    # avatar placeholder (no photo enrolled)
    A = 400
    av = Image.new("RGB", (A, A), (28, 40, 62)); ad = ImageDraw.Draw(av)
    ad.ellipse([A / 2 - 70, 90, A / 2 + 70, 230], fill=(86, 108, 148))
    ad.pieslice([A / 2 - 140, 250, A / 2 + 140, 530], 180, 360, fill=(86, 108, 148))
    av.save(OUT_BR / "avatar_placeholder.png")


if __name__ == "__main__":
    make_backgrounds(); make_branding()
    print("assets written to", config.ROOT / "assets")
