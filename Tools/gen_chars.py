"""운빨거상전 유닛 캐릭터 생성기 (2등신 귀여운 캐릭터).

Assets/Resources/Art/unit_<id>.png 를 만든다. 실행: python3 Tools/gen_chars.py
- 사람 유닛: 머리·얼굴·머리모양·모자(국가별 복식)·옷(유닛 색)·무기를 부품으로 조립
- 신수(청룡·주작·혼돈·도철)와 탈것(거북차·화룡차): 실루엣에 입체감
- 발밑 받침 색으로 등급 구분 (청동/은/보라/금)
무기 실루엣은 game-icons.net (CC BY 3.0).
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_art as G  # noqa: E402

N = 768
K = N / 512.0  # 설계 좌표(512) → 캔버스


def P(v):
    return v * K


def new_mask():
    return Image.new("L", (N, N), 0)


def to_arr(im):
    return np.asarray(im, dtype=np.float64) / 255.0


def ellipse(cx, cy, rx, ry):
    m = new_mask()
    ImageDraw.Draw(m).ellipse([P(cx - rx), P(cy - ry), P(cx + rx), P(cy + ry)], fill=255)
    return to_arr(m)


def poly(pts):
    m = new_mask()
    ImageDraw.Draw(m).polygon([(P(x), P(y)) for x, y in pts], fill=255)
    return to_arr(m)


def rrect(x0, y0, x1, y1, r):
    m = new_mask()
    ImageDraw.Draw(m).rounded_rectangle([P(x0), P(y0), P(x1), P(y1)], radius=P(r), fill=255)
    return to_arr(m)


def line(pts, w):
    m = new_mask()
    d = ImageDraw.Draw(m)
    d.line([(P(x), P(y)) for x, y in pts], fill=255, width=int(P(w)), joint="curve")
    for x, y in (pts[0], pts[-1]):
        d.ellipse([P(x - w / 2), P(y - w / 2), P(x + w / 2), P(y + w / 2)], fill=255)
    return to_arr(m)


def icon(name, cx, cy, size, angle=0, flip=False):
    a = G.icon_alpha(name, N, box=size / 512.0)
    im = Image.fromarray((a * 255).astype(np.uint8))
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if angle:
        im = im.rotate(angle, resample=Image.BICUBIC)
    a = to_arr(im)
    return ndimage.shift(a, (P(cy - 256), P(cx - 256)), order=1, mode="constant", cval=0.0)


def soft(a, s=1.0):
    return G.blur(a, s)


class Canvas:
    def __init__(self):
        self.rgb = np.zeros((N, N, 3))
        self.a = np.zeros((N, N))
        self.union = np.zeros((N, N))

    def part(self, mask, color, shade=True, line_w=3.0, line_dark=0.42, gloss=0.0, outline=True, bump=0.03):
        mask = G.clamp(mask)
        if mask.max() <= 0:
            return
        col = G.hexc(color) if isinstance(color, str) else np.asarray(color, dtype=float)
        if col.ndim == 1:
            col = np.broadcast_to(col, (N, N, 3))
        if shade:
            h = G.blur(mask, N * bump)
            nx, ny, nz = G.heights_normal(h, 30)
            l = G.lambert(nx, ny, nz)
            c = col * (0.62 + 0.5 * l)[..., None] + G.spec(nx, ny, nz, 30)[..., None] * gloss
        else:
            c = col.copy()
        if line_w > 0:
            er = ndimage.grey_erosion(mask, size=(int(P(line_w)) * 2 + 1,) * 2)
            edge = G.clamp(mask - er)
            c = G.mix(c, col * line_dark, soft(edge, 0.8) * 0.9)
        self.rgb, self.a = G.over(self.rgb, self.a, c, mask)
        if outline:
            self.union = np.maximum(self.union, mask)

    def finish(self, name):
        # 전체 외곽선
        ol = G.blur(G.dilate((self.union > 0.5).astype(float), int(P(4))), 1.0)
        rgb, a = G.over(np.zeros((N, N, 3)), np.zeros((N, N)), np.broadcast_to(G.hexc("#1c120c"), (N, N, 3)), ol)
        rgb, a = G.over(rgb, a, self.rgb, self.a)
        # 받침 그림자는 외곽선 밖
        G.save(name, rgb, np.maximum(a, self.shadow if hasattr(self, "shadow") else 0), 256)


# ---------------------------------------------------------------- 공통 부품
PEDESTAL = {
    "Mercenary": ("#5a3416", "#d89a5a"),
    "General": ("#2e4058", "#dfe8f6"),
    "Elite": ("#3a1a52", "#d6a8ff"),
    "Mythic": ("#6a4004", "#ffe07a"),
}
SKIN = "#f7d3b5"


def pedestal(cv, tier):
    dark, light = PEDESTAL[tier]
    # 바닥 그림자
    sh = G.blur(ellipse(256, 478, 150, 26), P(8)) * 0.55
    cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.zeros((N, N, 3)), sh)
    side = G.clamp(ellipse(256, 458, 140, 34) + rrect(116, 430, 396, 458, 0))
    cv.part(side, G.hexc(dark) * 1.1, line_w=2, gloss=0.2)
    top = ellipse(256, 430, 140, 34)
    y, x = np.mgrid[0:N, 0:N] / K
    grad = G.mix(G.hexc(light), G.hexc(dark), G.clamp((x - 140) / 260) * 0.8)
    cv.part(top, grad, shade=False, line_w=2.5, line_dark=0.5)
    inner = ellipse(256, 430, 112, 24)
    rgb = G.mix(G.hexc(dark), G.hexc(light), 0.45)
    cv.part(inner * 0.35, rgb, shade=False, line_w=0, outline=False)
    if tier in ("Elite", "Mythic"):
        for gx in (150, 256, 362):
            gy = 430 + (0 if gx == 256 else -4) + 30 * (1 if gx == 256 else 0.6)
            cv.part(ellipse(gx, gy, 11, 8), "#ff3a4a" if tier == "Mythic" else "#ffcf4a", gloss=0.9, line_w=1.5)


def head_base(cv, skin=SKIN, cy=178):
    cv.part(ellipse(256, cy, 104, 96), skin, gloss=0.05, bump=0.05)
    # 귀
    cv.part(ellipse(152, cy + 12, 14, 20), skin, line_w=2)
    cv.part(ellipse(360, cy + 12, 14, 20), skin, line_w=2)


def face(cv, cy=178, mood="normal", eye="#2a1810"):
    ey = cy + 26
    for ex in (214, 298):
        if mood == "closed":
            cv.part(line([(ex - 14, ey + 2), (ex, ey - 6), (ex + 14, ey + 2)], 6), eye, shade=False, line_w=0, outline=False)
            continue
        cv.part(ellipse(ex, ey, 13, 18), eye, shade=False, line_w=0, outline=False)
        cv.part(ellipse(ex - 4, ey - 7, 5, 6), "#ffffff", shade=False, line_w=0, outline=False)
        cv.part(ellipse(ex + 5, ey + 7, 2.5, 3), "#ffffff", shade=False, line_w=0, outline=False)
    # 눈썹
    if mood == "angry":
        cv.part(line([(192, ey - 34), (232, ey - 22)], 8), "#2a1810", shade=False, line_w=0, outline=False)
        cv.part(line([(320, ey - 34), (280, ey - 22)], 8), "#2a1810", shade=False, line_w=0, outline=False)
    elif mood == "calm":
        cv.part(line([(196, ey - 30), (230, ey - 32)], 6), "#2a1810", shade=False, line_w=0, outline=False)
        cv.part(line([(282, ey - 32), (316, ey - 30)], 6), "#2a1810", shade=False, line_w=0, outline=False)
    # 볼터치
    for bx in (186, 326):
        cv.part(G.blur(ellipse(bx, ey + 26, 18, 9), P(3)) * 0.55, "#ff8a8a", shade=False, line_w=0, outline=False)
    # 입
    if mood == "angry":
        cv.part(ellipse(256, ey + 34, 10, 6), "#6a2020", shade=False, line_w=0, outline=False)
    else:
        cv.part(line([(248, ey + 32), (256, ey + 37), (264, ey + 32)], 4), "#6a2a20", shade=False, line_w=0, outline=False)


def hair_cap(cv, color="#1e1614", cy=178, bangs=True):
    head = ellipse(256, cy - 4, 108, 100)
    y = np.mgrid[0:N, 0:N][0] / K
    x = np.mgrid[0:N, 0:N][1] / K
    # 이마 선: 가운데가 살짝 내려온 곡선
    edge = cy - 18 + 22 * np.cos((x - 256) / 120) - 10
    m = head * (y < edge)
    if bangs:
        for bx in (200, 236, 276, 312):
            m = np.maximum(m, poly([(bx - 26, cy - 40), (bx + 26, cy - 40), (bx + 4, cy + 4)]) * head)
    # 옆머리
    m = np.maximum(m, rrect(146, cy - 40, 170, cy + 46, 10))
    m = np.maximum(m, rrect(342, cy - 40, 366, cy + 46, 10))
    cv.part(m, color, gloss=0.35, bump=0.025)


def beard(cv, cy=178, color="#2a1c14", long=False):
    ey = cy + 26
    cv.part(line([(230, ey + 24), (246, ey + 20), (256, ey + 24), (266, ey + 20), (282, ey + 24)], 7), color, shade=False, line_w=0, outline=False)
    if long:
        cv.part(poly([(238, ey + 44), (274, ey + 44), (256, ey + 96)]), color, line_w=2)


def body(cv, color, collar="#f6f0e4", belt="#3a2a1e", wide=False, armor=None):
    w0, w1 = (80, 124) if not wide else (92, 140)
    robe = poly([(256 - w0, 262), (256 + w0, 262), (256 + w1, 412), (256 - w1, 412)])
    robe = np.maximum(robe, ellipse(256, 410, w1, 18))
    robe = np.maximum(robe, ellipse(256, 268, w0 + 6, 26))
    cv.part(robe, color, gloss=0.15)
    if armor:
        # 비늘 갑옷 조각
        y, x = np.mgrid[0:N, 0:N] / K
        scales = (np.sin(x / 9) * np.sin(y / 9) > 0).astype(float)
        plate = poly([(256 - w0 + 10, 280), (256 + w0 - 10, 280), (256 + w0 + 6, 372), (256 - w0 - 6, 372)])
        ac = G.mix(G.hexc(armor), G.hexc(armor) * 0.7, scales * 0.6)
        cv.part(plate, ac, gloss=0.5, line_w=2.5)
    # 앞섶(동정) V자
    cv.part(poly([(214, 262), (238, 262), (256, 318), (274, 262), (298, 262), (256, 340)]), collar, line_w=2)
    # 허리띠
    cv.part(rrect(256 - w0 - 16, 336, 256 + w0 + 16, 356, 8), belt, line_w=2)


def feet(cv, color="#2a1e18"):
    cv.part(ellipse(222, 420, 28, 16), color, gloss=0.3, line_w=2)
    cv.part(ellipse(290, 420, 28, 16), color, gloss=0.3, line_w=2)


def arms(cv, color, skin=SKIN, left=(150, 330), right=(362, 330)):
    for (hx, hy), sx in ((left, 186), (right, 326)):
        cv.part(line([(sx, 284), (hx, hy - 8)], 46), color, gloss=0.1)
    for hx, hy in (left, right):
        cv.part(ellipse(hx, hy, 21, 20), skin, line_w=2)


def weapon(cv, name, cx, cy, size, angle=0, color="#c8c8d0", flip=False):
    m = icon(name, cx, cy, size, angle, flip)
    cv.part(m, color, gloss=0.6, line_w=2.5, bump=0.01)


# ---------------------------------------------------------------- 모자
def hat_jeonrip(cv, cy=178):  # 조선 군졸 전립
    cv.part(ellipse(256, cy - 72, 138, 30), "#1a1a20", gloss=0.3)
    cv.part(ellipse(256, cy - 100, 66, 50) * (np.mgrid[0:N, 0:N][0] / K < cy - 76), "#22222a", gloss=0.3)
    cv.part(ellipse(256, cy - 152, 16, 16), "#d82a2a", gloss=0.6)
    cv.part(line([(256, cy - 140), (300, cy - 168), (330, cy - 160)], 9), "#e8c040", line_w=1.5)


def hat_tugu(cv, cy=178, color="#4a4a58", plume="#d82a2a", trim="#e8c040"):  # 조선 장수 투구
    y = np.mgrid[0:N, 0:N][0] / K
    dome = ellipse(256, cy - 40, 112, 92) * (y < cy - 28)
    cv.part(dome, color, gloss=0.8)
    cv.part(rrect(140, cy - 44, 372, cy - 22, 10), trim, gloss=0.7)
    cv.part(line([(256, cy - 130), (256, cy - 176)], 12), trim, gloss=0.6)
    cv.part(poly([(256, cy - 230), (226, cy - 170), (286, cy - 170)]), plume, line_w=2)
    # 귀덮개
    cv.part(rrect(130, cy - 30, 164, cy + 56, 14), color, gloss=0.5)
    cv.part(rrect(348, cy - 30, 382, cy + 56, 14), color, gloss=0.5)


def hat_jingasa(cv, cy=178, color="#5a2a1a"):  # 일본 진가사
    cv.part(poly([(256, cy - 140), (100, cy - 58), (412, cy - 58)]), color, gloss=0.4)
    cv.part(ellipse(256, cy - 58, 156, 16), G.hexc(color) * 0.8, gloss=0.3)
    cv.part(ellipse(256, cy - 120, 16, 10), "#e8c040", gloss=0.6)


def hat_kabuto(cv, cy=178, color="#2a2a30", crest="#e8c040"):  # 일본 투구 + 초승달 장식
    y = np.mgrid[0:N, 0:N][0] / K
    cv.part(ellipse(256, cy - 46, 110, 86) * (y < cy - 24), color, gloss=0.8)
    cv.part(poly([(120, cy - 34), (392, cy - 34), (420, cy + 10), (92, cy + 10)]), color, gloss=0.6)
    moon = G.clamp(ellipse(256, cy - 140, 110, 80) - ellipse(256, cy - 170, 104, 84))
    cv.part(moon, crest, gloss=0.9, line_w=2)
    cv.part(ellipse(256, cy - 70, 20, 16), "#d82a2a", gloss=0.6)


def hat_topknot(cv, cy=178):  # 낭인: 상투 + 머리띠
    cv.part(ellipse(256, cy - 108, 26, 18), "#1e1614", gloss=0.4)
    cv.part(rrect(150, cy - 52, 362, cy - 32, 8), "#f0f0f0", line_w=2)
    cv.part(line([(360, cy - 42), (402, cy - 20), (412, cy + 8)], 10), "#f0f0f0", line_w=1.5)


def hat_daoist(cv, cy=178):  # 도사: 상투관 + 비녀
    cv.part(ellipse(256, cy - 104, 34, 28), "#1e1614", gloss=0.4)
    cv.part(rrect(228, cy - 122, 284, cy - 96, 6), "#e8c040", gloss=0.8)
    cv.part(line([(196, cy - 106), (316, cy - 112)], 7), "#f0e0b0", line_w=1)


def hat_scholar(cv, cy=178):  # 제갈공명 윤건
    cv.part(rrect(178, cy - 150, 334, cy - 54, 24), "#1e2a44", gloss=0.3)
    cv.part(rrect(170, cy - 70, 342, cy - 46, 8), "#2a3a5a", gloss=0.3)
    cv.part(line([(334, cy - 60), (380, cy - 10), (388, cy + 40)], 12), "#1e2a44", line_w=1.5)


def hat_cap(cv, cy=178, color="#b02a2a"):  # 중국 병사 둥근 모자
    y = np.mgrid[0:N, 0:N][0] / K
    cv.part(ellipse(256, cy - 52, 106, 70) * (y < cy - 40), color, gloss=0.3)
    cv.part(rrect(146, cy - 52, 366, cy - 32, 8), "#2a1a14", line_w=2)
    cv.part(ellipse(256, cy - 124, 14, 12), "#e8c040", gloss=0.8)


def hat_spiky(cv, cy=178, color="#f0e8f8"):  # 뇌공: 삐죽 머리 + 뿔
    pts = []
    for i in range(11):
        a = math.pi + i * math.pi / 10
        r = 140 if i % 2 else 96
        pts.append((256 + math.cos(a) * r, cy - 20 + math.sin(a) * r))
    cv.part(poly(pts), color, gloss=0.3)
    cv.part(poly([(186, cy - 80), (150, cy - 160), (210, cy - 96)]), "#e8c040", gloss=0.7)
    cv.part(poly([(326, cy - 80), (362, cy - 160), (302, cy - 96)]), "#e8c040", gloss=0.7)


def hat_beast(cv, cy=178, color="#8a5a30"):  # 야수 두건 + 귀
    y = np.mgrid[0:N, 0:N][0] / K
    cv.part(poly([(150, cy - 60), (156, cy - 150), (206, cy - 86)]), color)
    cv.part(poly([(362, cy - 60), (356, cy - 150), (306, cy - 86)]), color)
    cv.part(ellipse(256, cy - 30, 116, 96) * (y < cy - 14), color, gloss=0.2)
    cv.part(ellipse(256, cy - 30, 116, 96) * (y >= cy - 14) * (y < cy + 60) *
            (np.abs(np.mgrid[0:N, 0:N][1] / K - 256) > 96), color)


def hat_feather(cv, cy=178, colors=("#e84a2a", "#f0c030", "#3aa0d0")):  # 깃털 머리띠
    for i, ang in enumerate((-40, -20, 0, 20, 40)):
        a = math.radians(ang - 90)
        x1, y1 = 256 + math.cos(a) * 150, cy - 70 + math.sin(a) * 120
        col = colors[i % len(colors)]
        m = line([(256 + math.cos(a) * 60, cy - 70 + math.sin(a) * 50), (x1, y1)], 30)
        cv.part(m, col, line_w=2)
    cv.part(rrect(150, cy - 56, 362, cy - 34, 8), "#c8402a", line_w=2)


def hat_crown(cv, cy=178, color="#e8c040", gem="#d82a2a"):  # 천왕 보관
    pts = [(160, cy - 50), (176, cy - 140), (212, cy - 96), (256, cy - 170), (300, cy - 96), (336, cy - 140), (352, cy - 50)]
    cv.part(poly(pts), color, gloss=0.9)
    cv.part(ellipse(256, cy - 92, 16, 16), gem, gloss=0.9)


def flame_halo(cv, cy=178, color="#ff6a1a"):  # 명왕 화염 광배
    y, x = np.mgrid[0:N, 0:N] / K
    ang = np.arctan2(y - (cy + 40), x - 256)
    r = np.sqrt((x - 256) ** 2 + (y - (cy + 40)) ** 2)
    rr = 190 + 24 * np.sin(ang * 9) + 10 * np.sin(ang * 17)
    m = G.clamp((rr - r) * K * 0.5) * (y < cy + 160)
    col = G.mix(G.hexc("#ffe060"), G.hexc(color), G.clamp(r / 200))
    cv.part(m, col, gloss=0.1, line_w=2, line_dark=0.6)


def wings(cv, color):
    for flip in (False, True):
        m = icon("feathered-wing", 120 if not flip else 392, 250, 230, 0, flip=not flip)
        cv.part(m, color, gloss=0.3)


# ---------------------------------------------------------------- 사람 유닛
def human(uid, tier, robe, hat, weapon_spec=None, skin=SKIN, mood="normal", hair="#1e1614", extra=None,
          armor=None, collar="#f6f0e4", beard_kind=None, behind=None, wide=False):
    cv = Canvas()
    pedestal(cv, tier)
    if behind:
        behind(cv)
    if weapon_spec and weapon_spec.get("back"):
        weapon(cv, **{k: v for k, v in weapon_spec.items() if k != "back"})
    feet(cv)
    body(cv, robe, collar=collar, armor=armor, wide=wide)
    arms(cv, robe, skin)
    if weapon_spec and not weapon_spec.get("back"):
        weapon(cv, **{k: v for k, v in weapon_spec.items() if k != "back"})
        # 손을 무기 위에 다시
        cv.part(ellipse(362, 330, 21, 20), skin, line_w=2)
    head_base(cv, skin)
    if hair:
        hair_cap(cv, hair, bangs=hat not in ("tugu", "kabuto", "beast"))
    face(cv, mood=mood)
    if beard_kind:
        beard(cv, long=beard_kind == "long")
    if hat:
        HATS[hat](cv)
    if extra:
        extra(cv)
    cv.finish("unit_" + uid)


HATS = {
    "jeonrip": hat_jeonrip, "tugu": hat_tugu, "jingasa": hat_jingasa, "kabuto": hat_kabuto,
    "topknot": hat_topknot, "daoist": hat_daoist, "scholar": hat_scholar, "cap": hat_cap,
    "spiky": hat_spiky, "beast": hat_beast, "feather": hat_feather, "crown": hat_crown,
    "tugu_gold": lambda cv: hat_tugu(cv, color="#c89a30", plume="#ff3a2a", trim="#fff0a0"),
    "tugu_blue": lambda cv: hat_tugu(cv, color="#3a4a7a", plume="#3a8aff", trim="#e8c040"),
    "kabuto_red": lambda cv: hat_kabuto(cv, color="#8a1a1a", crest="#ffe07a"),
    "crown_blue": lambda cv: hat_crown(cv, gem="#3a8aff"),
}


# 무기 위치: 오른손(362,330) 근처
def W(name, cx=380, cy=300, size=210, angle=0, color="#c8ccd8", back=False, flip=False):
    return dict(name=name, cx=cx, cy=cy, size=size, angle=angle, color=color, back=back, flip=flip)


def creature(uid, tier, icon_name, color, size=360, cy=250):
    cv = Canvas()
    pedestal(cv, tier)
    m = icon(icon_name, 256, cy, size)
    hull = G.blur(G.fill_holes(m), 1.0)
    detail = G.clamp(hull - m)
    base = G.hexc(color)
    h = G.blur(hull, N * 0.03) + G.blur(hull, N * 0.008) * 0.3
    nx, ny, nz = G.heights_normal(h, 30)
    l = G.lambert(nx, ny, nz)
    y = np.mgrid[0:N, 0:N][0] / N
    col = G.mix(G.mix(base, np.ones(3), 0.3), base * 0.55, G.clamp(y * 1.2 - 0.1))
    col = col * (0.6 + 0.55 * l)[..., None] + G.spec(nx, ny, nz, 30)[..., None] * 0.35
    col = G.mix(col, base * 0.18, G.blur(detail, 1.5))
    cv.rgb, cv.a = G.over(cv.rgb, cv.a, col, hull)
    cv.union = np.maximum(cv.union, hull)
    cv.finish("unit_" + uid)


def main():
    import json
    units = {u["id"]: u for u in json.load(open(os.path.join(G.ROOT, "Assets/Resources/Data/units.json")))["units"]}
    c = lambda uid: units[uid]["color"]  # noqa: E731
    t = lambda uid: units[uid]["tier"]  # noqa: E731

    # 용병
    human("spearman", t("spearman"), c("spearman"), "jeonrip", W("spear-hook", 380, 236, 260, 125, "#d8d8e0"))
    human("archer", t("archer"), c("archer"), "jeonrip", W("bow-arrow", 392, 300, 230, 0, "#a86a3a"))
    human("ronin", t("ronin"), "#3a3a48", "topknot", W("katana", 384, 270, 270, 0, "#e0e4ee"), mood="angry", collar="#c9504a")
    human("gunner", t("gunner"), c("gunner"), "jingasa", W("musket", 370, 290, 240, 10, "#8a5a30"))
    human("taoist", t("taoist"), c("taoist"), "daoist", W("tied-scroll", 386, 318, 140, 0, "#f6e8c0"), mood="calm")
    human("cannoneer", t("cannoneer"), c("cannoneer"), "cap", W("cannon", 150, 380, 190, 0, "#5a5a66", back=False, flip=True))
    human("beastman", t("beastman"), c("beastman"), "beast", W("wolverine-claws", 390, 320, 140, 0, "#e8e8f0"), mood="angry", hair="#4a2a14")
    human("shaman", t("shaman"), c("shaman"), "feather", W("wizard-staff", 384, 260, 260, 0, "#a86a3a"), hair="#2a1a10")

    # 1차 장수
    human("yisunsin", t("yisunsin"), c("yisunsin"), "tugu", W("broadsword", 386, 270, 250, 0, "#e8ecf4"),
          mood="calm", armor="#c8a040", beard_kind="long")
    human("gwonyul", t("gwonyul"), c("gwonyul"), "tugu", W("vertical-banner", 380, 220, 250, 0, "#d83a2a", back=True),
          mood="calm", armor="#8a9aa8", beard_kind="short")
    human("torano", t("torano"), c("torano"), "kabuto", W("katana", 384, 270, 280, 0, "#e8ecf4"), mood="angry", armor="#3a3a40")
    human("zhuge", t("zhuge"), c("zhuge"), "scholar", W("handheld-fan", 384, 300, 160, 0, "#f6f0e0"), mood="calm", collar="#ffffff", wide=True)
    human("leigong", t("leigong"), c("leigong"), "spiky", W("thor-hammer", 386, 280, 220, -20, "#e8c040"),
          mood="angry", skin="#9ac8f0", hair=None)
    human("phoenix", t("phoenix"), c("phoenix"), "feather", W("crescent-staff", 384, 270, 240, 0, "#e8c040"),
          behind=lambda cv: wings(cv, "#ff9a3a"))

    # 2차·개조·각성
    human("sihochung", t("sihochung"), c("sihochung"), "tugu_blue", W("sharp-halberd", 370, 236, 240, 0, "#d8dce6"),
          mood="angry", armor="#5a6a8a")
    human("a_siho", t("a_siho"), c("a_siho"), "tugu_gold", W("halberd", 370, 236, 240, 0, "#fff0a0"),
          mood="angry", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#3a8aff"))
    human("a_torano", t("a_torano"), c("a_torano"), "kabuto_red", W("dervish-swords", 384, 300, 220, 0, "#f0f0f8"),
          mood="angry", armor="#5a1a1a", behind=lambda cv: flame_halo(cv, color="#ff3a2a"))
    human("a_zhuge", t("a_zhuge"), c("a_zhuge"), "scholar", W("handheld-fan", 384, 300, 170, 0, "#fff6d0"),
          mood="closed", collar="#ffffff", wide=True, behind=lambda cv: flame_halo(cv, color="#5ad0ff"))
    creature("turtle", t("turtle"), "sea-turtle", c("turtle"), 380, 290)
    creature("firecart", t("firecart"), "firework-rocket", c("firecart"), 330, 260)

    # 신화
    creature("qinglong", t("qinglong"), "spiked-dragon-head", c("qinglong"), 380, 250)
    creature("zhuque", t("zhuque"), "eagle-emblem", c("zhuque"), 380, 250)
    creature("hundun", t("hundun"), "cyclops", c("hundun"), 330, 270)
    creature("taotie", t("taotie"), "tiger-head", c("taotie"), 350, 260)
    human("jiguk", t("jiguk"), c("jiguk"), "crown_blue", W("broadsword", 386, 270, 250, 0, "#e8ecf4"),
          mood="angry", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#4a8aff"))
    human("damun", t("damun"), c("damun"), "crown", W("pagoda", 388, 290, 150, 0, "#ffd860"),
          mood="angry", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#ffb040"))
    human("hangsamse", t("hangsamse"), c("hangsamse"), None, W("flaming-trident", 376, 250, 220, 0, "#ffd040"),
          mood="angry", skin="#e86a6a", hair="#ff7a2a", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#ff3a2a"))
    human("budong", t("budong"), c("budong"), None, W("broadsword", 386, 270, 260, 0, "#e8ecf4"),
          mood="angry", skin="#6a8ae0", hair="#2a1a3a", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#ff6a1a"))
    print("chars done")


if __name__ == "__main__":
    only = sys.argv[1:]
    main()
