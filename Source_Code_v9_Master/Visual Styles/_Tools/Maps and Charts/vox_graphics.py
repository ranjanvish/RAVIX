"""Visual-only clock drawing and easing helpers adapted from vox-doc render.py. No timing, audio or render pipeline."""
import math
from PIL import Image, ImageDraw
CREAM=(245,237,215)
INK=(35,38,45)
RED=(222,83,68)
_vec={}

def ss(key, w, h, draw):
    """2x पर बनाओ, नीचे करो -- PIL की रेखाएँ antialias नहीं होतीं।"""
    if key not in _vec:
        im = Image.new("RGBA", (max(1, int(w * 2)), max(1, int(h * 2))), (0, 0, 0, 0))
        draw(ImageDraw.Draw(im), 2)
        _vec[key] = im.resize((max(1, int(w)), max(1, int(h))), Image.LANCZOS)
        if len(_vec) > 4000:
            _vec.clear()
    return _vec[key]

def clock_img(d, minutes):
    minutes = round(minutes * 2) / 2

    def draw(g, k):
        D = d * k
        r = D / 2
        lw = max(2, D * 0.045)
        g.ellipse([lw / 2, lw / 2, D - lw / 2, D - lw / 2], fill=CREAM + (255,), outline=INK + (255,), width=int(lw))
        for i in range(12):
            a = i * math.pi / 6
            big = i % 3 == 0
            r0, r1 = r * (0.70 if big else 0.78), r * 0.86
            g.line([r + r0 * math.sin(a), r - r0 * math.cos(a), r + r1 * math.sin(a), r - r1 * math.cos(a)],
                   fill=INK + (255,), width=int(D * (0.03 if big else 0.015)))
        ha = (minutes / 60 % 12) * math.pi / 6
        ma = (minutes % 60) * math.pi / 30
        g.line([r, r, r + r * 0.48 * math.sin(ha), r - r * 0.48 * math.cos(ha)], fill=INK + (255,), width=int(D * 0.055))
        g.line([r, r, r + r * 0.72 * math.sin(ma), r - r * 0.72 * math.cos(ma)], fill=INK + (255,), width=int(D * 0.035))
        c = D * 0.05
        g.ellipse([r - c, r - c, r + c, r + c], fill=RED + (255,))
    return ss(("clock", d, minutes), d, d, draw)

def hm(s):
    h, m = s.split(":")
    return int(h) % 12 * 60 + int(m)

def ease_out(e):
    return 1 - (1 - e) ** 3

def back_out(e):
    c = 1.9
    return 1 + (c + 1) * (e - 1) ** 3 + c * (e - 1) ** 2

def clamp(v):
    return max(0.0, min(1.0, v))
