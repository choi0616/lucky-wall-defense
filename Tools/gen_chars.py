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

    def merge(self, sub, scale, pin, pout):
        """sub 캔버스를 pin 기준 scale배 줄여 pout 위치에 얹는다 (머리 묶음 축소용)."""
        inv = 1.0 / scale
        off = (P(pin[1]) - P(pout[1]) * inv, P(pin[0]) - P(pout[0]) * inv)
        tf = lambda arr: ndimage.affine_transform(arr, [inv, inv], offset=off, order=1, mode="constant")  # noqa: E731
        a = G.clamp(tf(sub.a))
        rgb = np.dstack([tf(sub.rgb[..., i] * sub.a) for i in range(3)]) / np.maximum(a, 1e-4)[..., None]
        self.rgb, self.a = G.over(self.rgb, self.a, G.clamp(rgb), a)
        self.union = np.maximum(self.union, G.clamp(tf(sub.union)))

    def compose(self, outline=4, outline_alpha=1.0):
        ol = G.blur(G.dilate((self.union > 0.5).astype(float), max(1, int(P(outline)))), 1.0) * outline_alpha
        rgb, a = G.over(np.zeros((N, N, 3)), np.zeros((N, N)), np.broadcast_to(G.hexc("#1c120c"), (N, N, 3)), ol)
        return G.over(rgb, a, self.rgb, self.a)

    def finish(self, name, size=256, outline=4, outline_alpha=1.0):
        # 전체 외곽선
        rgb, a = self.compose(outline, outline_alpha)
        # 받침 그림자는 외곽선 밖
        G.save(name, rgb, a, size)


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


def pedestal_flat(cv, tier, cy=452):
    """거상식 캐릭터용 납작한 등급 발판."""
    dark, light = PEDESTAL[tier]
    ring = G.clamp(ellipse(256, cy, 118, 24) - ellipse(256, cy, 100, 18))
    cv.part(ellipse(256, cy, 118, 24) * 0.35, G.hexc(dark), shade=False, line_w=0, outline=False)
    cv.part(ring, G.hexc(light), gloss=0.5, line_w=1.5, outline=False, bump=0.006)
    if tier in ("Elite", "Mythic"):
        for gx, gy in ((140, cy), (372, cy), (256, cy + 21)):
            cv.part(ellipse(gx, gy, 9, 7), "#ff3a4a" if tier == "Mythic" else "#ffcf4a", gloss=0.9, line_w=1, outline=False)


def cast_shadow(cv, cx=256, cy=448, w=70):
    """왼쪽 아래로 길게 눕는 그림자 (거상 화면처럼)."""
    y, x = np.mgrid[0:N, 0:N] / K
    u = (x - (cx - 60)) / (w * 1.6)
    v = (y - (cy + 8)) / 20.0 - (x - cx) * 0.12 / 20.0
    m = G.clamp(1 - (u * u + v * v)) ** 0.6
    cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.zeros((N, N, 3)), G.blur(m, P(4)) * 0.5)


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
        if mood == "female":
            side = -1 if ex < 256 else 1
            cv.part(line([(ex - 16, ey - 14), (ex + 4, ey - 20), (ex + 18 * side, ey - 14)], 5), "#1a0e0a", shade=False, line_w=0, outline=False)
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
    if mood == "female":
        cv.part(ellipse(256, ey + 35, 9, 5), "#c83040", shade=False, line_w=0, outline=False)
    elif mood == "angry":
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
    w0, w1 = (70, 104) if not wide else (80, 122)
    # 바지(다리)
    cv.part(rrect(214, 368, 246, 424, 10), "#3a3028")
    cv.part(rrect(266, 368, 298, 424, 10), "#3a3028")
    robe = poly([(256 - w0, 240), (256 + w0, 240), (256 + w1, 386), (256 - w1, 386)])
    robe = np.maximum(robe, ellipse(256, 384, w1, 16))
    robe = np.maximum(robe, ellipse(256, 246, w0 + 6, 24))
    cv.part(robe, color, gloss=0.15)
    if armor:
        # 비늘 갑옷 조각
        y, x = np.mgrid[0:N, 0:N] / K
        scales = (np.sin(x / 9) * np.sin(y / 9) > 0).astype(float)
        plate = poly([(256 - w0 + 8, 256), (256 + w0 - 8, 256), (256 + w0 + 6, 346), (256 - w0 - 6, 346)])
        ac = G.mix(G.hexc(armor), G.hexc(armor) * 0.7, scales * 0.6)
        cv.part(plate, ac, gloss=0.5, line_w=2.5)
    # 앞섶(동정) V자
    cv.part(poly([(222, 240), (242, 240), (256, 290), (270, 240), (290, 240), (256, 310)]), collar, line_w=2)
    # 허리띠
    cv.part(rrect(256 - w0 - 12, 312, 256 + w0 + 12, 330, 8), belt, line_w=2)


def feet(cv, color="#2a1e18"):
    cv.part(ellipse(228, 424, 24, 13), color, gloss=0.3, line_w=2)
    cv.part(ellipse(284, 424, 24, 13), color, gloss=0.3, line_w=2)


HAND_L, HAND_R = (160, 326), (352, 326)


def arms(cv, color, skin=SKIN, left=HAND_L, right=HAND_R):
    for (hx, hy), sx in ((left, 194), (right, 318)):
        cv.part(line([(sx, 262), (hx, hy - 8)], 38), color, gloss=0.1)
    for hx, hy in (left, right):
        cv.part(ellipse(hx, hy, 17, 16), skin, line_w=2)


def weapon(cv, name, cx, cy, size, angle=0, color="#c8c8d0", flip=False):
    if name == "SPEAR":  # 긴 창: 자루 + 창날 (손을 지나 비스듬히)
        x0, y0, x1, y1 = cx - 40, cy + 200, cx + 30, cy - 200
        cv.part(line([(x0, y0), (x1, y1)], 8), "#7a5230", gloss=0.2, line_w=1.5, bump=0.006)
        dx, dy = x1 - x0, y1 - y0
        l = math.hypot(dx, dy); ux, uy = dx / l, dy / l
        tip = (x1 + ux * 46, y1 + uy * 46)
        cv.part(poly([tip, (x1 - uy * 10, y1 + ux * 10), (x1 + uy * 10, y1 - ux * 10)]), color, gloss=0.8, line_w=1.5, bump=0.006)
        cv.part(ellipse(x1, y1, 9, 9), "#c83a2a", line_w=1, bump=0.006)
        return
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


def flame_halo(cv, cy=150, color="#ff6a1a", rad=150):  # 명왕 화염 광배
    y, x = np.mgrid[0:N, 0:N] / K
    ang = np.arctan2(y - (cy + 40), x - 256)
    r = np.sqrt((x - 256) ** 2 + (y - (cy + 40)) ** 2)
    rr = rad + 20 * np.sin(ang * 9) + 8 * np.sin(ang * 17)
    m = G.clamp((rr - r) * K * 0.5) * (y < cy + 130)
    col = G.mix(G.hexc("#ffe060"), G.hexc(color), G.clamp(r / (rad + 10)))
    cv.part(m, col, gloss=0.1, line_w=2, line_dark=0.6)


def wings(cv, color):
    for flip in (False, True):
        m = icon("feathered-wing", 140 if not flip else 372, 250, 200, 0, flip=not flip)
        cv.part(m, color, gloss=0.3)


# ---------------------------------------------------------------- 사람 유닛
HEAD_SCALE = 0.62


def tone(color, k=0.18):
    """거상풍 차분한 색: 채도를 조금 낮추고 살짝 어둡게."""
    c = G.hexc(color) if isinstance(color, str) else np.asarray(color)
    g = c @ np.array([0.3, 0.59, 0.11])
    return G.clamp(G.mix(c, np.array([g, g, g]), k) * 0.94)


def figure(name, robe, hat, weapon_spec=None, skin=SKIN, mood="normal", hair="#1e1614", extra=None,
           armor=None, collar="#f6f0e4", beard_kind=None, behind=None, wide=False, tier=None, size=256,
           pants="#3a3028", shoes="#2a1e18", face_fn=None, back_hair=None, ring=None, beard_color="#2a1c14"):
    cv = Canvas()
    if tier:
        pedestal(cv, tier)
    else:
        sh = G.blur(ellipse(256, 430, 120, 22), P(8)) * 0.5
        cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.zeros((N, N, 3)), sh)
        if ring:
            rg = G.clamp(ellipse(256, 428, 118, 26) - ellipse(256, 428, 100, 19))
            cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.broadcast_to(G.hexc(ring), (N, N, 3)), G.blur(rg, 2) * 0.85)
    if behind:
        behind(cv)
    if back_hair:  # 긴 머리는 몸 뒤에
        bh = Canvas()
        back_hair(bh)
        cv.merge(bh, HEAD_SCALE, (256, 274), (256, 250))
    robe = tone(robe)
    wsp = None
    if weapon_spec:
        wsp = {k: v for k, v in weapon_spec.items() if k != "back"}
        wsp["cx"] = wsp["cx"] - 10
    if weapon_spec and weapon_spec.get("back"):
        weapon(cv, **wsp)
    feet(cv, shoes)
    body(cv, robe, collar=collar, armor=armor, wide=wide)
    arms(cv, robe, skin)
    if weapon_spec and not weapon_spec.get("back"):
        weapon(cv, **wsp)
        cv.part(ellipse(HAND_R[0], HAND_R[1], 17, 16), skin, line_w=2)
    # 머리 묶음은 크게 그린 뒤 줄여서 목 위에 얹는다 (3등신 비율)
    hc = Canvas()
    head_base(hc, skin)
    if hair:
        hair_cap(hc, hair, bangs=hat not in ("tugu", "kabuto", "beast"))
    (face_fn or face)(hc, mood=mood)
    if beard_kind:
        beard(hc, color=beard_color, long=beard_kind == "long")
    if hat:
        HATS[hat](hc)
    if extra:
        extra(hc)
    cv.merge(hc, HEAD_SCALE, (256, 274), (256, 250))
    cv.finish(name, size)


def skull_face(cv, cy=178, mood=None):
    ey = cy + 20
    for ex in (214, 298):
        cv.part(ellipse(ex, ey, 26, 28), "#1a1010", shade=False, line_w=0, outline=False)
        cv.part(ellipse(ex, ey + 4, 6, 6), "#ff4a2a", shade=False, line_w=0, outline=False)
    cv.part(poly([(256, ey + 30), (244, ey + 52), (268, ey + 52)]), "#1a1010", shade=False, line_w=0, outline=False)
    for tx in range(226, 290, 12):
        cv.part(rrect(tx, ey + 62, tx + 9, ey + 80, 2), "#f4ecd8", line_w=1.5, outline=False)


def ghost_face(cv, cy=178, mood=None):
    ey = cy + 26
    cv.part(ellipse(298, ey, 12, 16), "#1a0a10", shade=False, line_w=0, outline=False)
    cv.part(ellipse(298, ey + 2, 4, 5), "#ff3030", shade=False, line_w=0, outline=False)
    cv.part(ellipse(256, ey + 38, 9, 6), "#a01818", shade=False, line_w=0, outline=False)
    # 한쪽 눈을 가리는 앞머리
    cv.part(poly([(150, cy - 70), (250, cy - 80), (236, cy + 60), (196, cy + 100), (150, cy + 50)]), "#0e0a0e", gloss=0.3)


def long_hair(cv, cy=178, color="#0e0a0e"):
    cv.part(rrect(136, cy - 70, 376, 470, 70), color, gloss=0.3)


def mane(cv, cy=178, color="#f0f0f0", r=170):
    """사자 갈기처럼 크게 뻗친 머리 (몸 뒤)."""
    pts = []
    for i in range(24):
        a = i * math.tau / 24
        rr = r if i % 2 else r * 0.72
        pts.append((256 + math.cos(a) * rr, cy + 40 + math.sin(a) * rr * 0.95))
    cv.part(poly(pts), color, gloss=0.3)


def hat_qing(cv, cy=178):  # 강시: 청나라 관모 + 부적
    y = np.mgrid[0:N, 0:N][0] / K
    cv.part(ellipse(256, cy - 62, 128, 26), "#1a1a22", gloss=0.3)
    cv.part(ellipse(256, cy - 84, 92, 56) * (y < cy - 64), "#2a2a34", gloss=0.3)
    cv.part(ellipse(256, cy - 140, 16, 14), "#c82a2a", gloss=0.6)
    cv.part(rrect(228, cy - 70, 284, cy + 64, 4), "#f0d040", line_w=2)
    for k in range(4):
        cv.part(line([(244, cy - 50 + k * 28), (268, cy - 36 + k * 28)], 5), "#c02020", shade=False, line_w=0, outline=False)


def horns(cv, cy=178, color="#f0e0b0"):
    cv.part(poly([(196, cy - 70), (166, cy - 160), (226, cy - 84)]), color, gloss=0.6)
    cv.part(poly([(316, cy - 70), (346, cy - 160), (286, cy - 84)]), color, gloss=0.6)


def wild_hair(cv, cy=178, color="#2a1a14"):
    pts = []
    for i in range(13):
        a = math.pi + i * math.pi / 12
        r = 128 if i % 2 else 100
        pts.append((256 + math.cos(a) * r, cy - 10 + math.sin(a) * r))
    cv.part(poly(pts), color, gloss=0.3)


def headband(cv, cy=178, color="#c8402a"):
    cv.part(rrect(150, cy - 56, 362, cy - 36, 8), color, line_w=2)


# ---------------------------------------------------------------- 거상식 비율 (6~7등신)
RH = (334, 246)  # 오른손
LH = (180, 252)  # 왼손


def figure_real(name, robe, hat, weapon_spec=None, skin=SKIN, mood="normal", hair="#1e1614", extra=None,
                armor=None, collar="#f6f0e4", beard_kind=None, behind=None, wide=False, tier=None, size=256,
                pants="#3a3028", shoes="#2a1e18", face_fn=None, back_hair=None, ring=None, beard_color="#2a1c14",
                vest=None, belt="#3a2a1e", bare=False, prop=None, glow=None):
    cv = Canvas()
    if tier:
        pedestal_flat(cv, tier)
    elif ring:
        rg = G.clamp(ellipse(256, 450, 96, 20) - ellipse(256, 450, 80, 15))
        cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.broadcast_to(G.hexc(ring), (N, N, 3)), G.blur(rg, 2) * 0.85)
    cast_shadow(cv)
    if behind:
        behind(cv)
    if back_hair:
        bh = Canvas()
        back_hair(bh)
        cv.merge(bh, 0.36, (256, 274), (256, 134))
    robe = tone(robe, 0.32)
    lw = dict(line_w=1.6, line_dark=0.55, bump=0.012)
    wsp = None
    if weapon_spec:
        wsp = {k: v for k, v in weapon_spec.items() if k != "back"}
        wsp["cx"] = RH[0] + (wsp["cx"] - 362) * 0.8
        wsp["cy"] = RH[1] + (wsp["cy"] - 330) * 0.8
        wsp["size"] = wsp["size"] * 0.85
    wcv = Canvas()  # 무기만 (공격 모션용으로 따로 저장)
    w_back = bool(weapon_spec and weapon_spec.get("back"))
    if prop:
        prop(cv, "back")
    # 다리 + 신발
    pc = tone(pants, 0.2)
    cv.part(line([(242, 318), (226, 440)], 24), pc, **lw)
    cv.part(line([(272, 318), (292, 440)], 24), pc, **lw)
    cv.part(ellipse(222, 446, 18, 9), shoes, gloss=0.3, **lw)
    cv.part(ellipse(296, 446, 18, 9), shoes, gloss=0.3, **lw)
    # 몸통 (저고리/도포: 무릎 위까지)
    w0, w1 = (50, 70) if not wide else (56, 86)
    torso = poly([(256 - w0, 138), (256 + w0, 138), (256 + w1, 338), (256 - w1, 338)])
    torso = np.maximum(torso, ellipse(256, 144, w0 + 4, 18))
    cv.part(torso, skin if bare else robe, gloss=0.15, **lw)
    if bare:  # 근육: 가슴·배 음영
        for cx_, cy_ in ((236, 176), (276, 176)):
            cv.part(G.blur(ellipse(cx_, cy_, 18, 12), P(3)) * 0.35, G.hexc(skin) * 0.6, shade=False, line_w=0, outline=False)
        cv.part(rrect(220, 232, 292, 338, 8), robe, gloss=0.1, **lw)  # 아래옷
    if armor:
        y, x = np.mgrid[0:N, 0:N] / K
        scales = (np.sin(x / 5) * np.sin(y / 5) > 0).astype(float)
        plate = poly([(256 - w0 + 4, 150), (256 + w0 - 4, 150), (256 + w0 + 4, 236), (256 - w0 - 4, 236)])
        ac = G.mix(tone(armor, 0.2), tone(armor, 0.2) * 0.65, scales * 0.6)
        cv.part(plate, ac, gloss=0.6, **lw)
        # 어깨 갑옷
        cv.part(ellipse(200, 152, 22, 16), tone(armor, 0.2), gloss=0.6, **lw)
        cv.part(ellipse(312, 152, 22, 16), tone(armor, 0.2), gloss=0.6, **lw)
        # 치마 갑옷
        cv.part(poly([(256 - w0 - 6, 244), (256 + w0 + 6, 244), (256 + w1 + 4, 320), (256 - w1 - 4, 320)]) * 0.92,
                tone(armor, 0.2) * 0.8, gloss=0.4, **lw)
    if vest:
        cv.part(poly([(256 - w0 + 2, 140), (240, 140), (246, 236), (256 - w0 - 6, 236)]), tone(vest, 0.25), **lw)
        cv.part(poly([(256 + w0 - 2, 140), (272, 140), (266, 236), (256 + w0 + 6, 236)]), tone(vest, 0.25), **lw)
    if not bare:
        cv.part(poly([(238, 138), (248, 138), (256, 170), (264, 138), (274, 138), (256, 184)]), collar, **lw)
    cv.part(rrect(256 - w0 - 4, 226, 256 + w0 + 4, 238, 4), belt, **lw)
    # 팔
    sleeve = skin if bare else robe
    cv.part(line([(208, 148), (196, 200), LH], 22), sleeve, gloss=0.1, **lw)
    cv.part(line([(304, 148), (322, 200), RH], 22), sleeve, gloss=0.1, **lw)
    if weapon_spec:
        weapon(wcv, **wsp)
    if prop:
        prop(cv, "front")
    for hx, hy in (LH, RH):
        cv.part(ellipse(hx, hy, 11, 11), skin, **lw)
    if glow:
        g = G.blur(ellipse(LH[0] - 10, LH[1] - 6, 30, 30), P(6))
        cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.broadcast_to(G.hexc(glow), (N, N, 3)), G.clamp(g * 1.4) * 0.9)
    # 머리 묶음 (작게)
    hc = Canvas()
    head_base(hc, skin)
    if hair:
        hair_cap(hc, hair, bangs=False)
    (face_fn or face)(hc, mood=mood)
    if beard_kind:
        beard(hc, color=beard_color, long=beard_kind == "long")
    if hat:
        HATS[hat](hc)
    if extra:
        extra(hc)
    cv.merge(hc, 0.36, (256, 274), (256, 140))
    brgb, ba = cv.compose(1.3, 0.75)
    if not weapon_spec:
        G.save(name, brgb, ba, size)
        return
    wrgb, wa = wcv.compose(1.3, 0.75)
    if w_back:
        frgb, fa = G.over(wrgb, wa, brgb, ba)
    else:
        frgb, fa = G.over(brgb, ba, wrgb, wa)
    G.save(name, frgb, fa, size)
    if name.startswith("unit_"):
        G.save(name + "_body", brgb, ba, size)
        G.save(name + "_wpn", wrgb, wa, size)


REAL = True


# AI로 그린 유닛(Tools/ai/make_units.py가 만듦)은 여기서 덮어쓰지 않는다
AI_UNITS = {"spearman", "archer", "ronin", "gunner", "taoist", "cannoneer", "beastman", "shaman"}


def human(uid, tier, robe, hat, weapon_spec=None, **kw):
    if uid in AI_UNITS:
        return
    (figure_real if REAL else figure)("unit_" + uid, robe, hat, weapon_spec, tier=tier, **kw)


HATS = {
    "headband_red": lambda cv: (hair_cap(cv, "#1e1614"), headband(cv, color="#c8302a")),
    "headband_gold": lambda cv: headband(cv, color="#e8c040"),
    "tiara": lambda cv: (cv.part(poly([(206, 96), (230, 70), (256, 50), (282, 70), (306, 96)]), "#e8c040", gloss=0.9),
                         cv.part(ellipse(256, 80, 9, 9), "#40c0a0", gloss=0.9)),
    "qing": hat_qing,
    "satgat": lambda cv: (cv.part(poly([(256, 30), (96, 150), (416, 150)]), "#c8a868", gloss=0.2),
                          cv.part(ellipse(256, 150, 160, 18), "#a88a50")),
    "fox_hood": lambda cv: (hat_beast(cv, color="#e8a050"), cv.part(ellipse(256, 210, 70, 40) * 0, "#fff")),
    "horns": lambda cv: (wild_hair(cv), horns(cv)),
    "horns_gold": lambda cv: (wild_hair(cv, color="#e8e0f0"), horns(cv, color="#ffd040")),
    "bandit": lambda cv: (wild_hair(cv), headband(cv)),
    "rusty": lambda cv: hat_tugu(cv, color="#6a5a4a", plume="#5a2a1a", trim="#8a6a3a"),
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


def creature(uid, tier, icon_name, color, size=360, cy=250, name=None, extra_masks=(), out=256):
    cv = Canvas()
    if tier:
        pedestal(cv, tier)
    else:
        sh = G.blur(ellipse(256, 440, 150, 24), P(8)) * 0.5
        cv.rgb, cv.a = G.over(cv.rgb, cv.a, np.zeros((N, N, 3)), sh)
    m = icon(icon_name, 256, cy, size)
    for em in extra_masks:
        m = np.maximum(m, em)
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
    cv.finish(name or "unit_" + uid, out)


def monsters():
    figure = figure_real  # noqa: F841 (거상식 비율)
    import json
    grades = {g["grade"]: g["color"] for g in json.load(open(os.path.join(G.ROOT, "Assets/Resources/Data/monster_grades.json")))["grades"]}
    gc = lambda g: grades[g]  # noqa: E731
    # 1 늑대, 2 멧돼지 (동물)
    creature(None, None, "wolf-head", "#8a8a96", 330, 250, name="mon_1")
    creature(None, None, "boar", "#7a5a3a", 360, 260, name="mon_2")
    # 3 산적
    figure("mon_3", "#5a4a30", "bandit", W("sickle", 372, 300, 170, 0, "#c8ccd8"), mood="angry", beard_kind="short",
           ring=gc(3), bare=True, skin="#c89068")
    # 4 왜구
    figure("mon_4", "#4a4058", "topknot", W("katana", 384, 270, 260, 0, "#e0e4ee"), mood="angry", ring=gc(4), collar="#8a2a2a")
    # 5 강시
    figure("mon_5", "#2a3a6a", "qing", None, skin="#a8c0a0", mood="closed", ring=gc(5), collar="#c8a040")
    # 6 해골병사
    figure("mon_6", "#5a5048", "rusty", W("bone-mace", 380, 290, 200, 0, "#e8e0c8"), skin="#e8e0c8", hair=None,
           face_fn=skull_face, armor="#6a5a4a", ring=gc(6))
    # 7 처녀귀신
    figure("mon_7", "#e4e4ec", None, None, skin="#e8eaf0", hair=None, face_fn=ghost_face, back_hair=long_hair,
           collar="#ffffff", shoes="#c8c8d0", ring=gc(7))
    # 8 도깨비
    figure("mon_8", "#c8902a", "horns", W("spiked-mace", 382, 270, 230, 0, "#8a6a4a"), skin="#d0503a", hair=None,
           mood="angry", ring=gc(8))
    # 9 구미호: 여우 + 꼬리 여러 개
    tails = [icon("fox-tail", 256 + math.sin(math.radians(a)) * 150, 250 - math.cos(math.radians(a)) * 120, 130, -a)
             for a in (-70, -35, 0, 35, 70)]
    figure("mon_9", "#3a5a9a", "fox_hood", None, mood="female", hair="#1a1210", ring=gc(9), collar="#e8e0d0",
           back_hair=lambda cv: (long_hair(cv, color="#e8a050")), glow="#a0e0ff")
    # 10 흑호
    creature(None, None, "tiger", "#d08a3a", 380, 260, name="mon_10")
    # 보스 대도깨비
    figure("mon_boss", "#7a2a2a", "horns_gold", W("spiked-mace", 382, 260, 260, 0, "#ffd040"), skin="#4a6ad0",
           hair=None, mood="angry", armor="#c8a040", behind=lambda cv: flame_halo(cv, color="#ff3a1a"), ring="#ff4a20")


def main():
    import json
    units = {u["id"]: u for u in json.load(open(os.path.join(G.ROOT, "Assets/Resources/Data/units.json")))["units"]}
    c = lambda uid: units[uid]["color"]  # noqa: E731
    t = lambda uid: units[uid]["tier"]  # noqa: E731

    # 용병 (거리니 도감의 게임 속 모습 참고: 비율·색 배합·복장만)
    human("spearman", t("spearman"), "#e8e2d4", "jeonrip", W("SPEAR", 362, 330, 1, 0, "#d8d8e0"),
          vest="#2a4a8a", pants="#e0d8c8")
    human("archer", t("archer"), "#2a3448", "satgat", W("bow-arrow", 300, 290, 230, 0, "#8a5a30", back=True),
          pants="#3a4050", mood="calm")
    human("ronin", t("ronin"), "#ece6dc", "topknot", W("katana", 384, 270, 230, 0, "#e0e4ee"), mood="angry",
          collar="#b02a2a", belt="#b02a2a", pants="#b02a2a")
    human("gunner", t("gunner"), "#7a2a22", "topknot", W("musket", 370, 290, 260, 10, "#6a4a2a"), mood="angry",
          pants="#2a2224", vest="#2a2224")
    human("taoist", t("taoist"), "#a8382a", None, None, mood="female", hair="#1a1210",
          back_hair=lambda cv: long_hair(cv, color="#1a1210"), glow="#ffe04a", collar="#f0c040", belt="#f0c040")
    human("cannoneer", t("cannoneer"), "#ece4d8", "cap", W("cannon", 300, 320, 230, 0, "#4a4a52"),
          vest="#b02a2a", pants="#d8d0c0", beard_kind="short")
    human("beastman", t("beastman"), "#8a5a2a", "beast", W("SPEAR", 362, 330, 1, 0, "#c8ccd8"), mood="angry",
          hair="#4a2a14", bare=True, skin="#c88a5a")
    human("shaman", t("shaman"), "#8a2a2a", "feather", W("wizard-staff", 384, 260, 250, 0, "#8a5a30"), hair="#2a1a10")

    # 1차 장수
    human("yisunsin", t("yisunsin"), "#2a3a6a", "tugu", W("broadsword", 386, 270, 240, 0, "#e8ecf4"),
          mood="calm", armor="#8a7030", beard_kind="long")
    human("gwonyul", t("gwonyul"), "#2a5a4a", "tugu", W("vertical-banner", 330, 220, 250, 0, "#c83a2a", back=True),
          mood="calm", armor="#7a8a98", beard_kind="short")
    human("torano", t("torano"), "#2a2a30", "kabuto", W("katana", 384, 270, 260, 0, "#e8ecf4"), mood="angry",
          armor="#3a3a44", beard_kind="short")
    human("zhuge", t("zhuge"), "#e8e8f0", "scholar", W("handheld-fan", 384, 300, 170, 0, "#f6f0e0"), mood="calm",
          collar="#2a3a5a", belt="#2a3a5a", wide=True)
    human("leigong", t("leigong"), "#3a5a7a", "spiky", W("thor-hammer", 386, 280, 210, -20, "#e8c040"),
          mood="angry", skin="#9ac0e0", hair=None, armor="#5a6a8a")
    human("phoenix", t("phoenix"), "#c86a2a", "feather", W("crescent-staff", 384, 270, 230, 0, "#e8c040"),
          behind=lambda cv: wings(cv, "#e88a3a"))

    # 2차·개조·각성
    human("sihochung", t("sihochung"), "#2a4a8a", "tugu_blue", W("sharp-halberd", 370, 236, 260, 0, "#d8dce6"),
          mood="angry", armor="#4a6aa8")
    human("a_siho", t("a_siho"), "#2a4aa8", "tugu_blue", W("halberd", 370, 236, 260, 0, "#fff0a0"),
          mood="angry", armor="#6a8ad8", behind=lambda cv: flame_halo(cv, color="#3a8aff"))
    human("a_torano", t("a_torano"), "#1a1a20", "kabuto", W("katana", 384, 270, 270, 0, "#f0f0f8"),
          mood="angry", armor="#2a2a34", behind=lambda cv: flame_halo(cv, color="#ff3a2a"))
    human("a_zhuge", t("a_zhuge"), "#f0f0f8", "scholar", W("handheld-fan", 384, 300, 180, 0, "#fff6d0"),
          mood="closed", collar="#2a3a5a", belt="#2a3a5a", wide=True, behind=lambda cv: flame_halo(cv, color="#5ad0ff"))
    creature("turtle", t("turtle"), "sea-turtle", c("turtle"), 380, 290)
    creature("firecart", t("firecart"), "firework-rocket", c("firecart"), 330, 260)

    # 신화
    creature("qinglong", t("qinglong"), "spiked-dragon-head", c("qinglong"), 380, 250)
    creature("zhuque", t("zhuque"), "eagle-emblem", c("zhuque"), 380, 250)
    creature("hundun", t("hundun"), "cyclops", c("hundun"), 330, 270)
    creature("taotie", t("taotie"), "tiger-head", c("taotie"), 350, 260)
    # 지국천왕: 금빛 투구, 붉은·푸른 갑옷
    human("jiguk", t("jiguk"), "#8a2a1a", "tugu_gold", W("broadsword", 386, 270, 250, 0, "#e8ecf4"),
          mood="angry", armor="#c8a040", beard_kind="long", beard_color="#5a2a14", vest="#2a3a7a",
          behind=lambda cv: flame_halo(cv, color="#ff4a1a"))
    human("damun", t("damun"), "#4a8aa8", "tiara", W("pagoda", 388, 290, 150, 0, "#ffd860"),
          mood="female", hair="#1a3a34", collar="#ffffff", back_hair=lambda cv: long_hair(cv, color="#1a3a34"),
          behind=lambda cv: flame_halo(cv, color="#5ac8ff"))
    human("hangsamse", t("hangsamse"), "#a81a2a", "tiara", W("flaming-trident", 376, 250, 220, 0, "#ffd040"),
          mood="female", hair="#f0eaea", collar="#2a0a0a", back_hair=lambda cv: long_hair(cv, color="#f0eaea"),
          behind=lambda cv: flame_halo(cv, color="#ff2a2a"))
    # 부동명왕: 흰 갈기 머리, 붉은 목도리, 금빛 무기
    human("budong", t("budong"), "#3a3038", "headband_gold", W("broadsword", 386, 270, 250, 0, "#ffd860"),
          mood="angry", skin="#d8c8b8", hair="#f4f0ea", armor="#8a6a3a", collar="#c82a2a",
          back_hair=lambda cv: mane(cv, color="#f4f0ea", r=170), behind=lambda cv: flame_halo(cv, color="#ff6a1a"))
    monsters()
    print("chars done")


if __name__ == "__main__":
    # 2026-12: 모든 유닛·몬스터 그림은 AI 그림(Tools/ai/make_units.py)으로 바뀌었다.
    # 예전 코드 그림이 필요할 때만 --legacy 로 실행한다(AI 그림을 덮어씀).
    if "--legacy" not in sys.argv:
        print("모든 유닛·몬스터는 Tools/ai/make_units.py가 만든다. 예전 그림: --legacy")
        sys.exit(0)
    if "monsters" in sys.argv:
        monsters()
    else:
        main()
