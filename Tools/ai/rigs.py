"""한 장짜리 AI 유닛 그림에서 무기를 지우고, 코드로 그린 무기를 따로 만들어 움직일 수 있게 한다.
make_units.py 다음에 실행: Art/unit_<id>.png(전체) → unit_<id>_body.png(무기 지움) + unit_<id>_wpn.png(무기) + unit_<id>.png(합친 그림).
손(무기 기준점) 위치(512 기준)는 Unit.cs의 HandOverride / WeaponTip과 같아야 한다."""
import os
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
N, SS = 512, 4
INK = (30, 24, 24, 255)


class Pen:
    """4배 크기에 그리고 줄여서 매끄럽게."""
    def __init__(self):
        self.im = Image.new("RGBA", (N * SS, N * SS)); self.d = ImageDraw.Draw(self.im)

    def P(self, p): return (p[0] * SS, p[1] * SS)

    def line(self, pts, w, fill):
        pts = [self.P(p) for p in pts]
        self.d.line(pts, fill=fill, width=int(w * SS), joint="curve")
        r = w * SS / 2
        for p in (pts[0], pts[-1]):
            self.d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=fill)

    def poly(self, pts, fill): self.d.polygon([self.P(p) for p in pts], fill=fill)

    def circle(self, c, r, fill):
        c = self.P(c); r *= SS
        self.d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=fill)

    def ell(self, c, rx, ry, fill):
        c = self.P(c)
        self.d.ellipse([c[0] - rx * SS, c[1] - ry * SS, c[0] + rx * SS, c[1] + ry * SS], fill=fill)

    def done(self): return self.im.resize((N, N), Image.LANCZOS)


def V(*a): return np.array(a, float)


# ---------------- 무기 ----------------
def bow(g):
    """각궁: 손잡이 g가 가장 앞, 양 끝은 뒤로 휘었다가 끝이 다시 앞으로 젖혀진다. 시위는 게임 코드가 그린다."""
    pen = Pen()
    def limb(t):
        s = abs(t)
        x = g[0] - 44 * s ** 1.6
        if s > 0.82: x += 70 * (s - 0.82) ** 1.5 * 4
        return (x, g[1] + 118 * t)
    ts = np.linspace(-1, 1, 41)
    pts = [limb(t) for t in ts]
    for i in range(len(pts) - 1):
        w = 13 - 6 * abs(ts[i])
        pen.line([pts[i], pts[i + 1]], w + 6, INK)
    for i in range(len(pts) - 1):
        w = 13 - 6 * abs(ts[i])
        pen.line([pts[i], pts[i + 1]], w, (70, 46, 34, 255))
    # 앞면(뿔) 밝은 줄 + 끝(고자) 밝은 나무색
    for i in range(len(pts) - 1):
        if abs(ts[i]) < 0.78:
            pen.line([(pts[i][0] + 2, pts[i][1]), (pts[i + 1][0] + 2, pts[i + 1][1])], 3, (150, 108, 70, 255))
        elif abs(ts[i]) < 0.97:
            pen.line([pts[i], pts[i + 1]], 5, (214, 176, 112, 255))
    # 손잡이 감개(붉은 천 + 금테)
    pen.line([(g[0] - 1, g[1] - 20), (g[0] - 1, g[1] + 20)], 18, INK)
    pen.line([(g[0] - 1, g[1] - 17), (g[0] - 1, g[1] + 17)], 12, (182, 40, 36, 255))
    for dy in (-17, 17):
        pen.line([(g[0] - 7, g[1] + dy), (g[0] + 5, g[1] + dy)], 4, (214, 170, 70, 255))
    tips = [limb(-0.985), limb(0.985)]
    return pen.done(), tips


def katana(g, u, length=190):
    u = V(*u); u /= np.linalg.norm(u); n = V(-u[1], u[0])
    g = V(*g); pen = Pen()
    tsuba = g + u * 20
    # 칼날: 살짝 뒤로 휜 곡선
    blade = [tsuba + u * (length * t) + n * (-10 * t * t) for t in np.linspace(0, 1, 24)]
    tip = blade[-1]
    pen.line([blade[0], *blade[1:]], 15, INK)
    pen.line(blade[:-1], 9, (196, 204, 216, 255))
    pen.line([b + n * 2.2 for b in blade[1:-2]], 3.2, (250, 252, 255, 255))
    pen.poly([blade[-3] + n * 5, tip + u * 6, blade[-3] - n * 5], INK)
    pen.poly([blade[-3] + n * 3, tip + u * 2, blade[-3] - n * 3], (220, 226, 236, 255))
    # 날밑(금색 타원) + 손잡이(감색에 마름모 무늬) + 끝마개
    pen.line([g - u * 40, tsuba], 17, INK)
    pen.line([g - u * 37, tsuba - u * 3], 11, (38, 42, 78, 255))
    for t in np.linspace(-32, 10, 6):
        c = g + u * t
        pen.line([c - n * 5 + u * 3, c + n * 5 - u * 3], 2.5, (220, 214, 196, 255))
    pen.line([g - u * 42, g - u * 36], 13, (196, 150, 60, 255))
    a, b = tsuba - n * 15, tsuba + n * 15
    pen.line([a, b], 13, INK); pen.line([a + n * 2, b - n * 2], 7, (204, 160, 64, 255))
    return pen.done(), tip


def musket(g, u=(1, 0)):
    u = V(*u); u /= np.linalg.norm(u); n = V(-u[1], u[0])  # n: 화면 기준 위(-y)쪽이 아니라 오른손 좌표 법선
    g = V(*g); pen = Pen()
    up = V(0, -1) * 1.5
    butt, muzzle = g - u * 72, g + u * 118
    # 개머리(나무): 뒤로 갈수록 두껍고 아래로 처짐
    stock = [g + u * 30 + up * 5, g + u * 30 - up * 7, g - u * 30 - up * 9, butt - up * 15, butt + up * 4, g - u * 34 + up * 6]
    pen.poly([p + (p - g) * 0.0 for p in stock], INK)
    inner = [g + u * 28 + up * 2, g + u * 28 - up * 4, g - u * 30 - up * 6, butt + u * 3 - up * 12, butt + u * 3 + up * 1, g - u * 34 + up * 3]
    pen.poly(inner, (126, 74, 40, 255))
    pen.line([g - u * 60 + up * 0, g + u * 24 + up * 1], 3.5, (168, 108, 64, 255))
    # 총열(쇠)
    pen.line([g - u * 20 + up * 5, muzzle + up * 5], 17, INK)
    pen.line([g - u * 18 + up * 5, muzzle - u * 2 + up * 5], 11, (70, 72, 82, 255))
    pen.line([g - u * 16 + up * 7, muzzle - u * 4 + up * 7], 3, (150, 156, 170, 255))
    for t in (40, 80):
        c = g + u * t + up * 4
        pen.line([c - up * 6, c + up * 7], 5, INK); pen.line([c - up * 5, c + up * 6], 2.5, (204, 160, 64, 255))
    pen.ell(muzzle + up * 5, 5, 10, INK); pen.ell(muzzle + up * 5, 2.5, 5, (10, 8, 10, 255))
    # 화승 집게(뱀 모양) + 불씨
    cock = g - u * 14 + up * 9
    pen.line([cock, cock + up * 12 + u * 8], 5, INK); pen.line([cock, cock + up * 11 + u * 7], 2.5, (204, 160, 64, 255))
    pen.circle(cock + up * 13 + u * 9, 3, (255, 110, 40, 255))
    return pen.done(), muzzle + up * 5


def cannon_barrel(t, u, back=64, front=100, r=21):
    u = V(*u); u /= np.linalg.norm(u); n = V(-u[1], u[0])
    t = V(*t); pen = Pen()
    a, b = t - u * back, t + u * front
    ink, iron, hi, brass = INK, (58, 60, 70, 255), (130, 136, 150, 255), (200, 152, 60, 255)
    def tube(p0, p1, r0, r1, fill): pen.poly([p0 + n * r0, p1 + n * r1, p1 - n * r1, p0 - n * r0], fill)
    tube(a - u * 5, b + u * 5, r + 5, r * 0.82 + 5, ink); pen.circle(a - u * 4, r + 6, ink)
    tube(a, b, r, r * 0.82, iron); pen.circle(a, r, iron)
    pen.circle(a - u * 6, r * 0.45 + 4, ink); pen.circle(a - u * 6, r * 0.45, iron)  # 뒤꼭지
    tube(a + n * r * 0.42, b + n * r * 0.36, r * 0.16, r * 0.12, hi)
    L = back + front
    for k in (0.15, 0.5, 0.86):
        c = a + u * L * k; rr = r * (1 - 0.18 * k) + 3
        tube(c - u * 6, c + u * 6, rr + 4, rr + 4, ink); tube(c - u * 3.5, c + u * 3.5, rr, rr, brass)
    m = b + u * 3
    pen.ell(m, r * 0.42, r * 1.0, ink); pen.ell(m, r * 0.24, r * 0.6, (10, 8, 10, 255))
    pen.circle(t, 9, ink); pen.circle(t, 6, brass)  # 포이(굴대)
    return pen.done(), m


def carriage(pen, t):
    """포가: 나무 받침 + 바퀴(몸 그림 위에 덧그림)."""
    t = V(*t); wood, wood2 = (120, 78, 44, 255), (156, 104, 60, 255)
    cheek = [t + V(-62, 52), t + V(-36, 4), t + V(26, -2), t + V(40, 20), t + V(14, 48)]
    pen.poly([p + (p - t) * 0.08 for p in cheek], INK); pen.poly(cheek, wood)
    pen.line([t + V(-50, 44), t + V(20, 6)], 3, wood2)
    for dx in (-30, 10):
        pen.line([t + V(dx, 6), t + V(dx + 6, 40)], 4, (70, 70, 78, 255))
    w = t + V(6, 40); R = 32
    pen.circle(w, R + 5, INK); pen.circle(w, R, wood); pen.circle(w, R - 7, INK); pen.circle(w, R - 10, wood2)
    for a in np.linspace(0, np.pi, 6, endpoint=False):
        d = V(np.cos(a), np.sin(a)) * (R - 8)
        pen.line([w - d, w + d], 4, INK)
    pen.circle(w, 9, INK); pen.circle(w, 6, (200, 152, 60, 255))
    pen.ell(w + V(0, R + 2), R + 10, 6, (0, 0, 0, 0))


# ---------------- 몸에서 기존 무기 지우기 ----------------
def erase(im, boxes, keep=()):
    a = np.asarray(im).copy()
    m = np.zeros(a.shape[:2], bool)
    for x0, y0, x1, y1 in boxes: m[y0:y1, x0:x1] = True
    for x0, y0, x1, y1 in keep: m[y0:y1, x0:x1] = False
    a[m] = 0
    return Image.fromarray(a)


RIGS = {
    # hand: 무기 기준점(512). behind: 무기를 몸 뒤에 그림
    "archer": dict(hand=(368, 336), erase=[(356, 226, 384, 480)], keep=[(346, 312, 384, 358)],
                   patch=[(360, 172, 378, 228, -16)], behind=True),
    "ronin": dict(hand=(333, 368), erase=[(337, 352, 380, 420)], keep=[(318, 350, 346, 384)], behind=True),
    "gunner": dict(hand=(318, 272), erase=[(338, 244, 420, 300)], behind=True),
    "cannoneer": dict(hand=(346, 398), erase=[(306, 278, 400, 328), (297, 284, 310, 322), (300, 322, 375, 340)], behind=False),
}


def build(uid, cfg):
    path = os.path.join(ART, f"unit_{uid}.png")
    src = os.path.join(os.path.dirname(__file__), "src", f"_rig_{uid}.png")
    # 원본(무기 있는 한 장)을 따로 보관해 두고 항상 거기서 다시 만든다
    if not os.path.exists(src): Image.open(path).save(src)
    full = Image.open(src).convert("RGBA")
    body = erase(full, cfg["erase"], cfg.get("keep", ()))
    # 모자 챙 위에 겹친 옛 무기: 같은 줄의 왼쪽 무늬를 옮겨 덮는다
    for x0, y0, x1, y1, dx in cfg.get("patch", ()):
        a = np.asarray(body).copy(); a[y0:y1, x0:x1] = a[y0:y1, x0 + dx:x1 + dx]; body = Image.fromarray(a)
    g = cfg["hand"]
    if uid == "archer":
        wpn, tips = bow(g); info = {"tips": tips}
    elif uid == "ronin":
        wpn, tip = katana(g, (0.42, -1)); info = {"tip": tip}
    elif uid == "gunner":
        wpn, tip = musket(g); info = {"muzzle": tip}
    elif uid == "cannoneer":
        u = (np.cos(np.radians(10)), -np.sin(np.radians(10)))
        wpn, tip = cannon_barrel(g, u); info = {"muzzle": tip}
        pen = Pen(); carriage(pen, g)
        body.alpha_composite(pen.done())
    body.save(os.path.join(ART, f"unit_{uid}_body.png"))
    wpn.save(os.path.join(ART, f"unit_{uid}_wpn.png"))
    if cfg["behind"]: comp = wpn.copy(); comp.alpha_composite(body)
    else: comp = body.copy(); comp.alpha_composite(wpn)
    comp.save(path)
    rel = {k: [(round(p[0] - g[0], 1), round(p[1] - g[1], 1)) for p in (v if isinstance(v, list) else [v])] for k, v in info.items()}
    print(uid, "hand", g, "rel(px, y down)", rel)




# ---------------- AI가 그린 무기를 그대로 잘라 따로 움직이기 ----------------
# hand: 회전 기준점(손), boxes: 무기 부분(손 바깥쪽). Unit.cs HandOverride와 같게.
CUTS = {
    "beastman": dict(hand=(322, 292), boxes=[(323, 105, 390, 284)]),
    "gwonyul": dict(hand=(356, 278), boxes=[(342, 60, 382, 264), (342, 292, 382, 478)]),
    "yisunsin": dict(hand=(192, 372), boxes=[(100, 348, 182, 394)]),
    "torano": dict(hand=(185, 385), boxes=[(112, 244, 168, 372)]),
    "a_torano": dict(hand=(160, 360), boxes=[(108, 335, 150, 402)]),
    "sihochung": dict(hand=(195, 370), boxes=[(104, 305, 180, 362)]),
    "a_siho": dict(hand=(165, 300), boxes=[(98, 138, 150, 372)]),
    "jiguk": dict(hand=(184, 382), boxes=[(104, 278, 170, 372)]),
    "budong": dict(hand=(185, 380), boxes=[(98, 372, 172, 434)]),
    "zhuge": dict(hand=(158, 338), boxes=[(104, 165, 163, 326), (148, 352, 180, 414)]),
    "a_zhuge": dict(hand=(189, 379), boxes=[(162, 322, 204, 368)]),
    "shaman": dict(hand=(152, 340), boxes=[(118, 282, 152, 330), (128, 352, 162, 414)]),
    "taoist": dict(hand=(285, 320), boxes=[(290, 262, 410, 384)]),
}


def cut(uid, cfg):
    path = os.path.join(ART, f"unit_{uid}.png")
    src = os.path.join(os.path.dirname(__file__), "src", f"_rig_{uid}.png")
    if not os.path.exists(src): Image.open(path).save(src)
    full = Image.open(src).convert("RGBA")
    a = np.asarray(full)
    m = np.zeros(a.shape[:2], bool)
    for x0, y0, x1, y1 in cfg["boxes"]: m[y0:y1, x0:x1] = True
    w = a.copy(); w[~m] = 0
    b = a.copy(); b[m] = 0
    Image.fromarray(b).save(os.path.join(ART, f"unit_{uid}_body.png"))
    Image.fromarray(w).save(os.path.join(ART, f"unit_{uid}_wpn.png"))
    full.save(path)
    print(uid, "cut", cfg["hand"])


def all_rigs():
    for k, v in RIGS.items(): build(k, v)
    for k, v in CUTS.items(): cut(k, v)


if __name__ == "__main__":
    all_rigs()
