"""Builds img/eclipse.webp: the rendered boss over drawn speed lines.
1. godot --path . res://Scenes/Dev/Shots.tscn -- out=<dir> portrait
2. python tools/eclipse_portrait.py <dir>/eclipse_raw.png
"""
import math, random, sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024; random.seed(6)
bg = Image.new("RGB", (S, S), (58, 30, 128)); d = ImageDraw.Draw(bg)
for r in range(700, 0, -10):
    k = 1 - r / 700; d.ellipse((S / 2 - r, S * .6 - r, S / 2 + r, S * .6 + r), fill=(int(40 + 70 * k), int(18 + 36 * k), int(96 + 90 * k)))
for i in range(150):
    a, w, r0 = random.uniform(0, math.tau), random.uniform(.004, .022), random.uniform(330, 520); c = random.choice([(214, 170, 255), (246, 232, 255), (150, 90, 235)])
    p = lambda ang, r: (S / 2 + math.cos(ang) * r, S * .6 + math.sin(ang) * r)
    d.polygon([p(a, r0), p(a - w, 1100), p(a + w, 1100)], fill=c)
man = Image.open(sys.argv[1]).convert("RGBA").resize((S, S), Image.LANCZOS)
edge = man.getchannel("A").filter(ImageFilter.MaxFilter(9)); bg.paste((12, 4, 26), (0, 0), edge); bg.paste(man, (0, 0), man)
bg.resize((256, 256), Image.LANCZOS).save("img/eclipse.webp", quality=92)
