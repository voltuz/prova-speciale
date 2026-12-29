"""Paints the small textures used by the stages. Needs Pillow:  python tools/paint_stage.py [names of the only ones to save]"""
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "game", "textures")
def font(n, px): return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", n), px)
def clamp(v): return max(0, min(255, int(v)))
def mix(a, b, t): return tuple(clamp(a[i] + (b[i] - a[i]) * t) for i in range(3))
def save(im, name):
    if len(sys.argv) < 2 or name in sys.argv[1:]: im.save(os.path.join(OUT, name + ".png")); print(name, im.size)

def blotch(n, cells, rng):
    """Tileable soft noise, 0 to 1."""
    g = [[rng.random() for _ in range(cells)] for _ in range(cells)]
    def at(x, y):
        fx, fy = x * cells / n, y * cells / n; ix, iy = int(fx), int(fy); tx, ty = fx - ix, fy - iy; tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
        a = g[iy % cells][ix % cells] * (1 - tx) + g[iy % cells][(ix + 1) % cells] * tx; b = g[(iy + 1) % cells][ix % cells] * (1 - tx) + g[(iy + 1) % cells][(ix + 1) % cells] * tx
        return a * (1 - ty) + b * ty
    return at

def ground(name, colours, seed, n=128, grain=.16, cells=(6, 15), fleck=None):
    rng = random.Random(seed); im = Image.new("RGB", (n, n)); big, small = blotch(n, cells[0], rng), blotch(n, cells[1], rng)
    for y in range(n):
        for x in range(n):
            t = .55 * big(x, y) + .3 * small(x, y) + .15 * rng.random(); c = mix(colours[0], colours[1], min(1, t * 1.15)); k = 1 + (rng.random() - .5) * grain * 2; c = tuple(clamp(v * k) for v in c)
            if fleck and rng.random() < fleck[1]: c = mix(c, fleck[0], .6)
            im.putpixel((x, y), c)
    save(im, name)

def asphalt(name, base, seed, paint, wear, n=128):
    """One tile is the full road width across and 16 m along."""
    L = n * 2; rng = random.Random(seed); im = Image.new("RGB", (n, L)); big, small = blotch(L, 9, rng), blotch(L, 31, rng); px = im.load()
    tone = []
    for _ in range(int(2.2 * wear) + 1):       # long strips relaid in newer or older asphalt, one lane wide
        y0, h = rng.randrange(0, L - 90), rng.randrange(40, 90); left = rng.random() < .5; tone.append((0 if left else n // 2, y0, n // 2, h, rng.uniform(-13, 9)))
    for _ in range(int(2.5 * wear)):           # small square repairs
        w, h = rng.randrange(14, 34), rng.randrange(10, 26); tone.append((rng.randrange(10, n - w - 8), rng.randrange(0, L - h), w, h, rng.uniform(-22, -9)))
    for y in range(L):
        for x in range(n):
            u = x / n; track = math.exp(-((u - .27) / .075) ** 2) + math.exp(-((u - .73) / .075) ** 2)   # polished wheel tracks
            v = base + 22 * (big(x, y) - .5) * wear + 13 * (small(x, y) - .5) + 9 * track + rng.uniform(-9, 9) - 14 * max(0, abs(u - .5) - .44) / .06
            for tx, ty, w, h, k in tone:
                if tx <= x < tx + w and ty <= y < ty + h: v += k - (9 if x in (tx, tx + w - 1) or y in (ty, ty + h - 1) else 0)
            px[x, y] = (clamp(v), clamp(v), clamp(v + 4))
    for _ in range(int(9 * wear)):             # hairline cracks, a few sealed with tar
        x, y = rng.randrange(n), rng.randrange(L); a = rng.choice((0, math.pi / 2, math.pi / 2)) + rng.uniform(-.4, .4); tar = rng.random() < .3
        for _ in range(rng.randrange(14, 60)):
            q = (int(x) % n, int(y) % L); px[q] = mix(px[q], (26, 26, 30), .62 if tar else .38); a += rng.uniform(-.5, .5); x += math.cos(a); y += math.sin(a)
    if paint in ("lines", "edge"):
        for y in range(L):
            for x in (4, 5, n - 6, n - 5):
                if rng.random() > .10 + .35 * wear * big(x, y): px[x, y] = mix(px[x, y], (222, 220, 208), .85)
            if y % n < n * .5:
                for x in (n // 2 - 1, n // 2):
                    if rng.random() > .08 + .35 * wear * big(x, y): px[x, y] = mix(px[x, y], (222, 220, 208), .85)
    save(im, name)

def stones(name, base, mortar, seed, rows=8, n=128, rough=.5):
    rng = random.Random(seed); im = Image.new("RGB", (n, n), mortar); d = ImageDraw.Draw(im); h = n // rows
    for r in range(rows):
        x = -rng.randrange(0, 14)
        while x < n:
            w = rng.randrange(12, 30); k = rng.uniform(.72, 1.15); c = tuple(clamp(v * k) for v in base); d.rounded_rectangle([x + 1, r * h + 1, x + w - 1, r * h + h - 2], 3, fill=c); d.line([x + 3, r * h + 2, x + w - 4, r * h + 2], fill=tuple(clamp(v * 1.18) for v in c)); x += w
    px = im.load()
    for y in range(n):
        for x in range(n): k = 1 + (rng.random() - .5) * .28; px[x, y] = tuple(clamp(v * k) for v in px[x, y])
    save(im, name)

def rock(name, a, b, seed, n=128, bold=.5):
    rng = random.Random(seed); im = Image.new("RGB", (n, n)); big, mid, fine = blotch(n, 4, rng), blotch(n, 11, rng), blotch(n, 27, rng); px = im.load()
    for y in range(n):
        for x in range(n):
            layer = (y + 22 * big(x, y)) * 7 / n; s = layer % 1                                   # tilted beds of stone, lit on top
            t = .30 * (1 - s) + .40 * mid(x, y) + .18 * fine(x, y) + .12 * rng.random(); c = mix(a, b, t)
            if s > .90: c = mix(c, (52, 50, 52), bold)
            px[x, y] = c
    for _ in range(9):                                                                             # joints
        x, y = rng.randrange(n), rng.randrange(n); g = math.pi / 2 + rng.uniform(-.5, .5)
        for _ in range(rng.randrange(12, 34)): q = (int(x) % n, int(y) % n); px[q] = mix(px[q], (48, 46, 48), .55); g += rng.uniform(-.4, .4); x += math.cos(g); y += math.sin(g)
    save(im, name)

def cutout(name, draw, w=64, h=64):
    im = Image.new("RGBA", (w * 4, h * 4), (0, 0, 0, 0)); draw(ImageDraw.Draw(im), w * 4, h * 4); im = im.resize((w, h), Image.BOX); px = im.load()
    for y in range(h):
        for x in range(w): r, g, b, a = px[x, y]; px[x, y] = (r, g, b, 255 if a > 120 else 0)
    save(im, name)

os.makedirs(OUT, exist_ok=True)
for v, k in (("", 0), ("_b", 50)): asphalt("road_new" + v, 84, 1 + k, "edge", .4); asphalt("road_lines" + v, 97, 2 + k, "lines", .85); asphalt("road_old" + v, 106, 3 + k, "none", 1.7)
ground("grass_meadow", ((74, 116, 44), (122, 156, 66)), 4, fleck=((214, 204, 90), .006)); ground("grass_pasture", ((92, 118, 56), (138, 150, 82)), 5, fleck=((210, 206, 170), .01))
ground("forest_floor", ((66, 70, 38), (112, 92, 58)), 6, fleck=((150, 104, 52), .03)); ground("verge", ((112, 100, 74), (142, 132, 92)), 7, grain=.25, fleck=((180, 176, 164), .04)); ground("dirt", ((92, 80, 60), (126, 110, 84)), 8, grain=.3)
rock("rock", (92, 90, 92), (160, 154, 146), 9); stones("wall_stone", (150, 142, 128), (88, 82, 74), 10); stones("wall_house", (206, 192, 164), (176, 160, 134), 11, 16, rough=.2)
rng = random.Random(12)
for k, plaster in enumerate(((226, 208, 170), (214, 176, 140), (232, 226, 212))):   # house fronts, 4 x 4 windows drawn as 2 x 2
    im = Image.new("RGB", (128, 128), plaster); d = ImageDraw.Draw(im); px = im.load()
    for y in range(128):
        for x in range(128): j = rng.uniform(.93, 1.05) - .10 * (y > 108); px[x, y] = tuple(clamp(v * j) for v in plaster)
    for cx in (34, 94):
        for cy in (30, 88):
            d.rectangle([cx - 12, cy - 16, cx + 12, cy + 16], fill=(236, 232, 222)); d.rectangle([cx - 10, cy - 14, cx + 10, cy + 14], fill=(54, 66, 78)); d.line([cx, cy - 14, cx, cy + 14], fill=(236, 232, 222), width=2); d.line([cx - 10, cy - 2, cx + 10, cy - 2], fill=(236, 232, 222), width=2)
            s = ((70, 104, 74), (120, 60, 44), (76, 92, 116))[k]
            for x0 in (cx - 23, cx + 13): d.rectangle([x0, cy - 16, x0 + 10, cy + 16], fill=s); [d.line([x0 + 1, y, x0 + 9, y], fill=mix(s, (0, 0, 0), .3)) for y in range(cy - 14, cy + 16, 4)]
    save(im, f"house{k}")
im = Image.new("RGB", (64, 64)); px = im.load()
for y in range(64):
    for x in range(64): k = .78 + .3 * ((y % 8) / 8) + rng.uniform(-.07, .07) - (.18 if (x + (y // 8 % 2) * 4) % 8 == 0 else 0); px[x, y] = tuple(clamp(v * k) for v in (158, 84, 58))
save(im, "roof")
def tuft(d, w, h):
    r = random.Random(13)
    for i in range(46):
        x = r.uniform(.1, .9) * w; t = x + r.uniform(-.16, .16) * w; top = r.uniform(.05, .6) * h; c = mix((70, 112, 40), (150, 170, 78), r.random()); d.polygon([(x - w * .014, h), (x + w * .014, h), (t, top)], fill=c + (255,))
def flowers(d, w, h):
    tuft(d, w, h); r = random.Random(14)
    for _ in range(9): x, y = r.uniform(.12, .88) * w, r.uniform(.12, .5) * h; s = w * .028; d.ellipse([x - s, y - s, x + s, y + s], fill=r.choice(((240, 220, 70), (236, 236, 240), (190, 90, 170))) + (255,))
def fern(d, w, h):
    r = random.Random(15)
    for i in range(170): a = r.uniform(.12, math.pi - .12); l = r.uniform(.25, .95) * h; x, y = w / 2 + math.cos(a) * l * .52, h - math.sin(a) * l; s = w * r.uniform(.02, .05); d.ellipse([x - s, y - s * .7, x + s, y + s * .7], fill=mix((40, 78, 34), (98, 128, 56), r.random()) + (255,))
cutout("tuft", tuft); cutout("flowers", flowers); cutout("fern", fern)

def sign(name, size, draw): im = Image.new("RGB", size); draw(ImageDraw.Draw(im), *size); save(im, name)
def chevron(d, w, h):
    d.rectangle([0, 0, w, h], fill=(238, 236, 228))
    for x in (6, 48, 90): d.polygon([(x, 6), (x + 14, 6), (x + 34, h / 2), (x + 14, h - 6), (x, h - 6), (x + 20, h / 2)], fill=(196, 30, 30))
sign("chevron", (128, 48), chevron)
def town(d, w, h): d.rectangle([0, 0, w, h], fill=(238, 236, 228)); d.rectangle([2, 2, w - 3, h - 3], outline=(20, 20, 24), width=2); d.text((w / 2, h / 2), "ROCCALTA", font=font("arialbd.ttf", 21), fill=(20, 20, 24), anchor="mm")
sign("sign_town", (128, 40), town)
def pas(d, w, h): d.rectangle([0, 0, w, h], fill=(104, 64, 36)); d.rectangle([2, 2, w - 3, h - 3], outline=(240, 236, 224), width=2); d.text((w / 2, 20), "PASSO DEL FALCO", font=font("arialbd.ttf", 14), fill=(240, 236, 224), anchor="mm"); d.text((w / 2, 44), "789 m s.l.m.", font=font("arialbd.ttf", 14), fill=(240, 236, 224), anchor="mm")
sign("sign_pass", (144, 60), pas)
for n, s, c in (("start", "PARTENZA", (28, 110, 60)), ("finish", "ARRIVO", (190, 34, 34)), ("split", "CONTROLLO", (34, 78, 150))):
    sign("banner_" + n, (256, 32), lambda d, w, h: (d.rectangle([0, 0, w, h], fill=c), d.text((w / 2, h / 2), s, font=font("arialbd.ttf", 26), fill=(245, 243, 235), anchor="mm")))
def bendsign(d, w, h): d.rectangle([0, 0, w, h], fill=(150, 170, 190)); d.polygon([(w / 2, 4), (w - 4, h - 8), (4, h - 8)], fill=(200, 30, 30)); d.polygon([(w / 2, 15), (w - 13, h - 13), (13, h - 13)], fill=(240, 238, 230)); d.line([(w / 2 - 6, h - 16), (w / 2 - 6, 36), (w / 2 + 6, 30), (w / 2 + 6, 24)], fill=(20, 20, 20), width=4)
cutout("sign_bend", lambda d, w, h: None)
im = Image.new("RGB", (64, 64)); bendsign(ImageDraw.Draw(im), 64, 64); im = im.convert("RGBA"); im.putdata([(r, g, b, 0 if (r, g, b) == (150, 170, 190) else 255) for r, g, b, _ in im.getdata()]); save(im, "sign_bend")
im = Image.new("RGB", (64, 64)); w1 = blotch(64, 7, rng); px = im.load()
for y in range(64):
    for x in range(64): t = w1(x, y) * .7 + rng.random() * .3; px[x, y] = mix((44, 96, 112), (120, 172, 178), t * t * 1.5 if t > .3 else 0)
save(im, "water")

# --- Coast ---
ground("grass_dry", ((168, 150, 84), (206, 186, 118)), 30, fleck=((120, 116, 60), .05)); ground("ground_macchia", ((118, 112, 66), (170, 150, 98)), 31, grain=.24, fleck=((206, 196, 170), .05))
ground("ground_olive", ((140, 122, 74), (176, 156, 96)), 32, grain=.2, fleck=((104, 112, 54), .10)); ground("sand", ((206, 188, 146), (232, 216, 176)), 33, grain=.10, fleck=((170, 150, 116), .03))
rock("rock_lime", (150, 134, 112), (222, 208, 182), 34, bold=.22); stones("wall_coast", (206, 194, 168), (138, 126, 106), 35)
rng = random.Random(36)
for k, plaster in enumerate(((236, 160, 140), (240, 206, 130), (244, 238, 224), (170, 200, 206))):   # pastel fishermen's houses
    im = Image.new("RGB", (128, 128), plaster); d = ImageDraw.Draw(im); px = im.load(); wear = blotch(128, 6, rng)
    for y in range(128):
        for x in range(128): j = rng.uniform(.95, 1.04) - .16 * max(0, wear(x, y) - .62) - .10 * (y > 112); px[x, y] = tuple(clamp(v * j) for v in plaster)
    s = ((60, 110, 96), (96, 70, 52), (52, 96, 140), (236, 236, 228))[k]
    for cx in (34, 94):
        for cy in (28, 90):
            d.rectangle([cx - 10, cy - 15, cx + 10, cy + 15], fill=(52, 62, 72)); d.rectangle([cx - 11, cy - 16, cx + 11, cy + 16], outline=(240, 236, 226), width=2)
            for x0 in (cx - 22, cx + 12): d.rectangle([x0, cy - 16, x0 + 10, cy + 16], fill=s); [d.line([x0 + 1, y, x0 + 9, y], fill=mix(s, (0, 0, 0), .25)) for y in range(cy - 14, cy + 16, 4)]
    d.line([4, 58, 58, 58], fill=(110, 110, 112)); [d.rectangle([x, 58, x + 7, 72], fill=c) for x, c in ((8, (220, 70, 60)), (20, (240, 240, 236)), (32, (70, 120, 190)), (44, (240, 200, 80)))]   # washing line
    save(im, f"coast_house{k}")
def drytuft(d, w, h):
    r = random.Random(37)
    for i in range(44): x = r.uniform(.1, .9) * w; t = x + r.uniform(-.2, .2) * w; d.polygon([(x - w * .012, h), (x + w * .012, h), (t, r.uniform(.08, .62) * h)], fill=mix((168, 146, 78), (222, 204, 134), r.random()) + (255,))
def agave(d, w, h):
    r = random.Random(38)
    for i in range(15): a = math.pi * (.06 + .88 * i / 14); l = r.uniform(.70, .96) * h; x, y = w / 2 + math.cos(a) * l * .52, h - math.sin(a) * l * .96; nx, ny = -math.sin(a) * w * .045, -math.cos(a) * w * .045; d.polygon([(w / 2 - nx, h - ny), (w / 2 + nx, h + ny), (x, y)], fill=mix((92, 126, 106), (146, 176, 146), r.random()) + (255,))
def oleander(d, w, h):
    fern(d, w, h); r = random.Random(39)
    for _ in range(34): a = r.uniform(.2, math.pi - .2); l = r.uniform(.5, .92) * h; x, y = w / 2 + math.cos(a) * l * .5, h - math.sin(a) * l; s = w * .022; d.ellipse([x - s, y - s, x + s, y + s], fill=r.choice(((236, 96, 146), (248, 176, 200), (250, 240, 244))) + (255,))
cutout("tuft_dry", drytuft); cutout("agave", agave); cutout("oleander", oleander)
sign("sign_town_coast", (144, 40), lambda d, w, h: (d.rectangle([0, 0, w, h], fill=(238, 236, 228)), d.rectangle([2, 2, w - 3, h - 3], outline=(20, 20, 24), width=2), d.text((w / 2, h / 2), "PORTO CORVO", font=font("arialbd.ttf", 18), fill=(20, 20, 24), anchor="mm")))
im = Image.new("RGB", (128, 128)); a1, a2 = blotch(128, 9, rng), blotch(128, 25, rng); px = im.load()
for y in range(128):
    for x in range(128): t = .6 * a1(x, y) + .4 * a2(x, y); px[x, y] = mix((18, 84, 128), (62, 152, 178), t) if t < .74 else mix((62, 152, 178), (222, 240, 244), min(1, (t - .74) * 7))
save(im, "sea")

# --- Liguria, inland, in October ---
ground("leaf_litter", ((104, 78, 44), (164, 118, 62)), 41, grain=.26, fleck=((206, 142, 58), .10)); ground("grass_ridge", ((128, 122, 66), (176, 160, 94)), 42, grain=.2, fleck=((112, 104, 60), .05))
def drywall(name, base, gap, seed, n=128):
    """Stones laid without mortar: flat, uneven courses with dark gaps."""
    rng = random.Random(seed); im = Image.new("RGB", (n, n), gap); d = ImageDraw.Draw(im); y = 0
    while y < n:
        h = rng.randrange(6, 13); h = n - y if n - y < 9 else h; x = -rng.randrange(0, 12)
        while x < n + 12:
            w = rng.randrange(9, 27); k = rng.uniform(.70, 1.18); warm = rng.uniform(-10, 12); c = (clamp(base[0] * k + warm), clamp(base[1] * k + warm * .5), clamp(base[2] * k)); t, b = rng.randrange(0, 2), rng.randrange(0, 2)
            d.polygon([(x + 1, y + t), (x + w - 2, y + 1 - t + rng.randrange(0, 2)), (x + w - 1, y + h - 2 - b), (x + 2, y + h - 1 - t)], fill=c); d.line([x + 2, y + t, x + w - 3, y + 1], fill=tuple(clamp(v * 1.16) for v in c)); x += w
        y += h
    px = im.load()
    for yy in range(n):
        for x in range(n): k = 1 + (rng.random() - .5) * .30; px[x, yy] = tuple(clamp(v * k) for v in px[x, yy])
    save(im, name)
drywall("wall_dry", (158, 148, 128), (52, 48, 40), 43)
rng = random.Random(44)
for k, tone in enumerate(((164, 150, 126), (150, 140, 122), (222, 178, 112), (212, 158, 132))):   # two of bare stone, two plastered long ago
    im = Image.new("RGB", (128, 128), tone); d = ImageDraw.Draw(im); wear = blotch(128, 6, rng)
    for r in range(16):
        x = -rng.randrange(0, 12)
        while x < 128: w = rng.randrange(8, 20); q = rng.uniform(.74, 1.14); d.rounded_rectangle([x, r * 8, x + w - 1, r * 8 + 7], 2, fill=tuple(clamp(v * q) for v in ((158, 146, 124) if k > 1 else tone))); x += w
    px = im.load()
    for y in range(128):
        for x in range(128):
            bare = k > 1 and wear(x, y) > .66                                                        # plaster has come off in places
            c = px[x, y] if k < 2 or bare else tone; j = rng.uniform(.93, 1.05) - .12 * (y > 110) - .10 * max(0, wear(x, y) - .5); px[x, y] = tuple(clamp(v * j) for v in c)
    s = ((74, 96, 74), (98, 66, 46), (70, 100, 84), (104, 70, 50))[k]
    for cx in (32, 96):
        for cy in (28, 90):
            d.rectangle([cx - 9, cy - 14, cx + 9, cy + 14], fill=(196, 184, 160)); d.rectangle([cx - 7, cy - 12, cx + 7, cy + 13], fill=(44, 46, 50))
            if (cx + cy + k) % 3: [d.rectangle([x0, cy - 13, x0 + 8, cy + 14], fill=s) for x0 in (cx - 18, cx + 10)]; [d.line([x0 + 1, y, x0 + 7, y], fill=mix(s, (0, 0, 0), .28)) for x0 in (cx - 18, cx + 10) for y in range(cy - 11, cy + 14, 4)]
            else: d.rectangle([cx - 7, cy - 12, cx + 7, cy + 13], fill=s); d.line([cx, cy - 12, cx, cy + 13], fill=mix(s, (0, 0, 0), .4)); [d.line([cx - 6, y, cx + 6, y], fill=mix(s, (0, 0, 0), .28)) for y in range(cy - 10, cy + 13, 4)]   # shutters closed
    save(im, f"hill_house{k}")
sign("sign_town_ronda", (144, 40), lambda d, w, h: (d.rectangle([0, 0, w, h], fill=(238, 236, 228)), d.rectangle([2, 2, w - 3, h - 3], outline=(20, 20, 24), width=2), d.text((w / 2, h / 2), "CASTELBRUNO", font=font("arialbd.ttf", 18), fill=(20, 20, 24), anchor="mm")))
sign("sign_pass_ronda", (144, 60), lambda d, w, h: (d.rectangle([0, 0, w, h], fill=(104, 64, 36)), d.rectangle([2, 2, w - 3, h - 3], outline=(240, 236, 224), width=2), d.text((w / 2, 20), "COLLE DELLA RONDA", font=font("arialbd.ttf", 12), fill=(240, 236, 224), anchor="mm"), d.text((w / 2, 44), "741 m s.l.m.", font=font("arialbd.ttf", 14), fill=(240, 236, 224), anchor="mm")))

# --- Windows at night: what glows in the house fronts, black everywhere else. The game picks which rooms are lit. ---
def lit(name, panes, cross, shut=()):
    im = Image.new("RGB", (128, 128)); d = ImageDraw.Draw(im)
    for n, (cx, cy) in enumerate(((a, b) for a in panes[0] for b in panes[1])):
        w, up, down = panes[2]
        if n in shut:                                                                                    # closed shutters let out a few lines of light
            for y in range(cy - up + 2, cy + down, 4): d.line([cx - w + 2, y, cx + w - 2, y], fill=(96, 62, 26))
            continue
        for y in range(cy - up, cy + down + 1): t = (y - cy + up) / (up + down); d.line([cx - w, y, cx + w, y], fill=mix((255, 214, 140), (214, 142, 70), t))      # brighter near the lamp
        d.rectangle([cx - w, cy - up, cx - w + 3, cy + down], fill=(176, 108, 58)); d.rectangle([cx + w - 3, cy - up, cx + w, cy + down], fill=(176, 108, 58))    # curtains
        if cross: d.line([cx, cy - up, cx, cy + down], fill=(30, 20, 12), width=2); d.line([cx - w, cy - 2, cx + w, cy - 2], fill=(30, 20, 12), width=2)
    save(im, name)
for k in range(3): lit(f"house{k}_lit", ((34, 94), (30, 88), (10, 14, 14)), True)
for k in range(4): lit(f"coast_house{k}_lit", ((34, 94), (28, 90), (10, 15, 15)), False)
for k in range(4): lit(f"hill_house{k}_lit", ((32, 96), (28, 90), (7, 12, 13)), False, [n for n, (cx, cy) in enumerate(((a, b) for a in (32, 96) for b in (28, 90))) if (cx + cy + k) % 3 == 0])
