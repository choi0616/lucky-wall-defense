"""운빨거상전 그림 생성기.

Assets/Resources/Art/ 아래 PNG를 만든다. 실행: python3 Tools/gen_art.py
필요 패키지: pip install numpy pillow scipy cairosvg

- 유닛 메달, 몬스터: Tools/icons/*.svg (game-icons.net, CC BY 3.0) 실루엣에 색·입체감·테두리를 입힌다.
- 바닥(풀밭, 흙길, 성벽돌, 마루), 나무·바위·장독, UI 판넬은 코드로 직접 그린다.
- 반복 무늬는 FFT 노이즈라서 이어 붙여도 이음새가 안 보인다.
"""
import io
import json
import math
import os
import random

import cairosvg
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ICONS = os.path.join(ROOT, "Tools", "icons")
OUT = os.path.join(ROOT, "Assets", "Resources", "Art")
os.makedirs(OUT, exist_ok=True)

LIGHT = np.array([-0.55, -0.6, 0.58])  # 왼쪽 위에서 오는 빛 (y는 아래가 +)
LIGHT = LIGHT / np.linalg.norm(LIGHT)


# ---------------------------------------------------------------- 공통 도구
def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def mix(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) else t
    return a * (1 - t) + b * t


def clamp(x):
    return np.clip(x, 0.0, 1.0)


def blur(a, s):
    return ndimage.gaussian_filter(a, s, mode="nearest")


def blur_wrap(a, s):
    return ndimage.gaussian_filter(a, s, mode="wrap")


def grid(n):
    y, x = np.mgrid[0:n, 0:n].astype(np.float64)
    return (x + 0.5) / n * 2 - 1, (y + 0.5) / n * 2 - 1  # -1..1, y 아래가 +


def smooth(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0))
    return t * t * (3 - 2 * t)


def icon_alpha(name, n, box=0.66, cy=0.0):
    """SVG 실루엣을 n×n 캔버스 가운데 box 비율 크기로 그린 알파(0~1)."""
    s = int(n * box)
    svg = open(os.path.join(ICONS, name + ".svg")).read().replace("currentColor", "#fff")
    png = cairosvg.svg2png(bytestring=svg.encode(), output_width=s, output_height=s)
    im = Image.open(io.BytesIO(png)).convert("RGBA")
    canvas = Image.new("RGBA", (n, n))
    canvas.paste(im, ((n - s) // 2, int((n - s) / 2 + cy * n)), im)
    return np.asarray(canvas)[..., 3] / 255.0


def fill_holes(a):
    return ndimage.binary_fill_holes(a > 0.5).astype(np.float64)


def dilate(a, r):
    if r <= 0:
        return a
    y, x = np.mgrid[-r:r + 1, -r:r + 1]
    fp = (x * x + y * y) <= r * r
    return ndimage.grey_dilation(a, footprint=fp)


def heights_normal(h, strength):
    gy, gx = np.gradient(h)
    nx, ny, nz = -gx * strength, -gy * strength, np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return nx / l, ny / l, nz / l


def lambert(nx, ny, nz):
    return clamp(nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2])


def spec(nx, ny, nz, p=24):
    # 반사 방향 대신 하프 벡터 근사
    hv = LIGHT + np.array([0, 0, 1.0])
    hv = hv / np.linalg.norm(hv)
    return clamp(nx * hv[0] + ny * hv[1] + nz * hv[2]) ** p


def over(dst_rgb, dst_a, src_rgb, src_a):
    """알파 합성 (src를 dst 위에)."""
    sa = src_a[..., None]
    da = dst_a[..., None]
    out_a = sa + da * (1 - sa)
    out_rgb = (src_rgb * sa + dst_rgb * da * (1 - sa)) / np.maximum(out_a, 1e-6)
    return out_rgb, out_a[..., 0]


def save(name, rgb, a, size=None):
    """색 번짐 처리(투명 부분에 가까운 색을 채움) 후 저장. 축소 시 Lanczos."""
    rgb = clamp(rgb)
    a = clamp(a)
    # 투명 영역 색을 주변 색으로 채워 테두리가 검게 번지지 않게
    mask = a > 0.02
    if not mask.all() and mask.any():
        idx = ndimage.distance_transform_edt(~mask, return_distances=False, return_indices=True)
        rgb = rgb[idx[0], idx[1]]
    im = Image.fromarray((np.dstack([rgb, a]) * 255 + 0.5).astype(np.uint8), "RGBA")
    if size:
        im = im.resize(size if isinstance(size, tuple) else (size, size), Image.LANCZOS)
    im.save(os.path.join(OUT, name + ".png"), optimize=True)


def fft_noise(n, beta, seed, m=None):
    """주기적인(이어 붙여도 이음새 없는) 1/f 노이즈, 0~1."""
    m = m or n
    rng = np.random.default_rng(seed)
    w = rng.normal(size=(m, n))
    fy = np.fft.fftfreq(m)[:, None]
    fx = np.fft.fftfreq(n)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    spec_ = np.fft.fft2(w) / f ** beta
    spec_[0, 0] = 0
    r = np.real(np.fft.ifft2(spec_))
    r = (r - r.min()) / (r.max() - r.min())
    return r


# ---------------------------------------------------------------- 유닛 메달
TIERS = {
    # 테두리 금속: (어두운색, 밝은색), 보석색
    "Mercenary": (hexc("#4a2a12"), hexc("#e3a866"), None),
    "General": (hexc("#26364e"), hexc("#e6f0ff"), hexc("#ffcf4a")),
    "Elite": (hexc("#2e1446"), hexc("#e2b8ff"), hexc("#ffcf4a")),
    "Mythic": (hexc("#5a3304"), hexc("#fff0a0"), hexc("#ff3a4a")),
}

UNIT_ICON = {
    "spearman": "spear-hook", "archer": "archer", "ronin": "ninja-heroic-stance", "gunner": "musket",
    "taoist": "tied-scroll", "cannoneer": "cannon", "beastman": "claw-slashes", "shaman": "ceremonial-mask",
    "yisunsin": "galleon", "gwonyul": "vertical-banner", "torano": "samurai-helmet", "zhuge": "handheld-fan",
    "leigong": "lightning-storm", "phoenix": "feathered-wing", "sihochung": "sharp-halberd", "turtle": "sea-turtle",
    "firecart": "firework-rocket", "a_siho": "halberd", "a_torano": "dervish-swords", "a_zhuge": "handheld-fan",
    "qinglong": "spiked-dragon-head", "zhuque": "eagle-emblem", "jiguk": "warlord-helmet", "damun": "pagoda",
    "hundun": "cyclops", "taotie": "tiger-head", "hangsamse": "spark-spirit", "budong": "fire-silhouette",
}


def unit_token(uid, color, tier):
    n = 512
    x, y = grid(n)
    r = np.sqrt(x * x + y * y)
    px = 2.0 / n
    dark, light, gem = TIERS[tier]
    base = hexc(color)
    ti = ["Mercenary", "General", "Elite", "Mythic"].index(tier)

    R = 0.97
    rim_w = 0.085 + 0.012 * ti
    rin = R - rim_w * 2

    # 안쪽 판: 국가 색 방사형 그라데이션 + 비단결 + 가장자리 그림자
    silk = fft_noise(n, 1.6, hash(uid) % 1000)
    field = mix(base * 0.42, mix(base, np.ones(3), 0.12), clamp(1 - (np.sqrt((x + 0.25) ** 2 + (y + 0.3) ** 2) / 1.25)))
    field = field * (0.92 + 0.16 * silk)[..., None]
    # 은은한 구름 무늬 띠 (동심원 물결)
    ang = np.arctan2(y, x)
    wave = 0.5 + 0.5 * np.sin(r * 34 + np.sin(ang * 6) * 1.2)
    field = field * (1 - 0.06 * wave * smooth(0.35, 0.8, r))[..., None]
    inset = smooth(rin - 0.18, rin, np.sqrt((x + 0.04) ** 2 + (y + 0.06) ** 2))
    field = field * (1 - 0.45 * inset)[..., None]
    field_a = clamp(0.5 - (r - rin) / px)

    rgb = field.copy()
    a = field_a.copy()

    # 아이콘 그림자 → 아이콘
    ia = icon_alpha(UNIT_ICON[uid], n, box=0.6, cy=-0.01)
    hole = fill_holes(ia)
    out = blur(dilate(ia, 7), 1.0)
    sh = np.roll(np.roll(blur(dilate(ia, 7), 7), 10, 0), 7, 1) * 0.55 * field_a
    rgb = mix(rgb, np.zeros(3), sh)
    # 외곽선
    ol_col = base * 0.18
    rgb = mix(rgb, ol_col, out * field_a)
    # 아이콘 몸통: 상아색~금색, 입체감
    if tier == "Mythic":
        top, bot = hexc("#fff6c8"), hexc("#e0a630")
    elif tier == "Elite":
        top, bot = hexc("#fff8ee"), hexc("#d8c0f0")
    else:
        top, bot = hexc("#fffaf0"), hexc("#d9c49a")
    body = mix(top, bot, clamp(y * 0.7 + 0.5))
    h = blur(ia, 5)
    nx, ny, nz = heights_normal(h, 22)
    lit = lambert(nx, ny, nz)
    body = body * (0.72 + 0.42 * lit)[..., None] + spec(nx, ny, nz, 30)[..., None] * 0.35
    rgb = mix(rgb, body, ia * field_a)

    # 윗부분 광택
    gloss = clamp(1 - np.sqrt((x / 0.75) ** 2 + ((y + 0.42) / 0.42) ** 2)) ** 1.5 * 0.22
    rgb = mix(rgb, np.ones(3), gloss * field_a)

    # 테두리 금속 고리 (토러스 단면 조명)
    rm = R - rim_w
    t = (r - rm) / rim_w
    ring_a = clamp(0.5 - (np.abs(r - rm) - rim_w) / px)
    tt = clamp(np.abs(t))
    nz_ = np.sqrt(clamp(1 - tt * tt))
    nr = np.clip(t, -1, 1)
    rx, ry = x / np.maximum(r, 1e-6), y / np.maximum(r, 1e-6)
    nx, ny = nr * rx, nr * ry
    l = lambert(nx, ny, nz_)
    metal = mix(dark, light, l ** 0.9)
    # 금속 결 (방사형 줄무늬)
    brushed = 0.5 + 0.5 * np.sin(ang * 90 + silk * 4)
    metal = metal * (0.93 + 0.07 * brushed)[..., None]
    metal = metal + spec(nx, ny, nz_, 40)[..., None] * 0.6
    # 가운데 홈선
    groove = clamp(0.5 - (np.abs(r - rm) - 0.008) / px) * 0.35
    metal = mix(metal, dark, groove)
    rgb = mix(rgb, metal, ring_a)
    a = np.maximum(a, ring_a)

    # 징 / 보석
    studs = 8 if ti >= 1 else 0
    for k in range(studs):
        th = k * math.pi * 2 / studs + (math.pi / 8 if ti >= 2 else 0)
        cx, cy = math.cos(th) * rm, math.sin(th) * rm
        d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2)
        sr = 0.032
        sa = clamp(0.5 - (d - sr) / px)
        sn = clamp(1 - (d / sr) ** 2)
        snx, sny = (x - cx) / sr, (y - cy) / sr
        snz = np.sqrt(sn)
        sl = lambert(snx * 0.8, sny * 0.8, snz)
        rgb = mix(rgb, mix(dark, light, sl) + spec(snx * 0.8, sny * 0.8, snz, 20)[..., None] * 0.5, sa)
    if gem is not None and ti >= 2:
        for k in range(4):
            th = k * math.pi / 2 - math.pi / 2
            cx, cy = math.cos(th) * rm, math.sin(th) * rm
            d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2)
            gr = rim_w * 1.05
            ga = clamp(0.5 - (d - gr) / px)
            gn = clamp(1 - (d / gr) ** 2)
            gnx, gny = (x - cx) / gr, (y - cy) / gr
            gnz = np.sqrt(gn)
            gl = lambert(gnx * 0.7, gny * 0.7, gnz)
            gcol = gem * (0.35 + 0.9 * gl)[..., None] + spec(gnx * 0.7, gny * 0.7, gnz, 30)[..., None] * 0.9
            setting = clamp(0.5 - (d - gr - 0.018) / px)
            rgb = mix(rgb, dark * 1.4, setting)
            rgb = mix(rgb, gcol, ga)
            a = np.maximum(a, setting)

    # 바깥 검은 선
    edge = clamp(0.5 - (np.abs(r - R) - 0.006) / px) * 0.8
    rgb = mix(rgb, dark * 0.5, edge)
    save("unit_" + uid, rgb, a, 192)


# ---------------------------------------------------------------- 몬스터
MON_ICON = {1: "goblin", 2: "bandit", 3: "wolf-head", 4: "boar", 5: "fish-monster", 6: "orc-head",
            7: "gargoyle", 8: "ogre", 9: "oni", 10: "horned-reptile"}


def monster(name, icon, color, boss=False, grade=1):
    n = 512
    x, y = grid(n)
    base = hexc(color)
    lum = base @ np.array([0.3, 0.59, 0.11])
    if lum < 0.4:  # 너무 어두운 등급색은 조금 밝혀서 입체감이 보이게
        base = mix(base, np.ones(3), (0.4 - lum) * 0.9)
    ia = icon_alpha(icon, n, box=0.78 if not boss else 0.74, cy=0.0)
    hull = blur(fill_holes(ia), 1.0)
    detail = clamp(hull - ia)  # 아이콘의 구멍 = 눈·입·무늬

    # 몸통 높이 → 둥근 입체감
    h = blur(hull, 14) + blur(hull, 4) * 0.35
    nx, ny, nz = heights_normal(h, 26)
    lit = lambert(nx, ny, nz)
    body = mix(base * 0.5, mix(base, np.ones(3), 0.25), clamp(0.5 - y * 0.6))
    body = body * (0.55 + 0.62 * lit)[..., None] + spec(nx, ny, nz, 28)[..., None] * 0.28
    # 피부 결
    tex = fft_noise(n, 1.3, grade * 7 + (99 if boss else 0))
    body = body * (0.9 + 0.2 * tex)[..., None]

    # 무늬(구멍) 부분: 깊게 파인 느낌
    dcol = base * 0.16
    cav = blur(detail, 1.5)
    body = mix(body, dcol, cav)
    # 파인 곳 아래쪽 가장자리 밝게(턱 하이라이트)
    rimhl = clamp(np.roll(cav, -3, 0) - cav) * 0.6
    body = mix(body, mix(base, np.ones(3), 0.5), rimhl)

    rgb = np.zeros((n, n, 3))
    a = np.zeros((n, n))
    # 보스: 붉은 기운
    if boss:
        aura = blur(dilate(hull, 18), 14)
        rgb, a = over(rgb, a, np.broadcast_to(hexc("#ff4a20"), (n, n, 3)), aura * 0.75)
        rgb, a = over(rgb, a, np.broadcast_to(hexc("#ffd040"), (n, n, 3)), blur(dilate(hull, 9), 4) * 0.9)
    outline = blur(dilate(hull, 8 if boss else 7), 0.8)
    rgb, a = over(rgb, a, np.broadcast_to(hexc("#140c0a"), (n, n, 3)), outline)
    rgb, a = over(rgb, a, body, hull)
    save(name, rgb, a, 192 if not boss else 256)


# ---------------------------------------------------------------- 바닥 무늬 (이어 붙이기용)
def wrap_stamp(canvas_rgb, canvas_a, stamp_rgb, stamp_a, cx, cy):
    """주기 경계로 감싸며 도장 찍기."""
    H, W = canvas_a.shape
    sh, sw = stamp_a.shape
    for ox in (-W, 0, W):
        for oy in (-H, 0, H):
            x0, y0 = int(cx - sw / 2 + ox), int(cy - sh / 2 + oy)
            x1, y1 = x0 + sw, y0 + sh
            if x1 <= 0 or y1 <= 0 or x0 >= W or y0 >= H:
                continue
            cx0, cy0 = max(x0, 0), max(y0, 0)
            cx1, cy1 = min(x1, W), min(y1, H)
            sa = stamp_a[cy0 - y0:cy1 - y0, cx0 - x0:cx1 - x0]
            sr = stamp_rgb[cy0 - y0:cy1 - y0, cx0 - x0:cx1 - x0]
            d = canvas_rgb[cy0:cy1, cx0:cx1]
            canvas_rgb[cy0:cy1, cx0:cx1] = d * (1 - sa[..., None]) + sr * sa[..., None]
            canvas_a[cy0:cy1, cx0:cx1] = np.maximum(canvas_a[cy0:cy1, cx0:cx1], sa)


def tile_grass():
    n = 512
    big = fft_noise(n, 1.8, 11)
    mid = fft_noise(n, 1.2, 12)
    fine = fft_noise(n, 0.6, 13)
    dark, lightc = hexc("#2c4d22"), hexc("#6e9a3c")
    t = clamp(big * 0.6 + mid * 0.3 + fine * 0.2 - 0.05)
    rgb = mix(dark, lightc, t)
    # 마른 풀 얼룩
    dry = smooth(0.62, 0.8, fft_noise(n, 2.0, 14))
    rgb = mix(rgb, hexc("#8a9a48"), dry * 0.35)
    a = np.ones((n, n))
    rng = random.Random(5)
    # 풀잎 획
    for _ in range(2600):
        L = rng.randint(6, 13)
        s = np.zeros((16, 16))
        ang = rng.uniform(-0.5, 0.5) - math.pi / 2
        for k in range(L):
            px_ = int(8 + math.cos(ang) * k * 0.6)
            py_ = int(12 + math.sin(ang) * k * 0.6)
            if 0 <= px_ < 16 and 0 <= py_ < 16:
                s[py_, px_] = 1
        s = blur(s, 0.5) * 1.6
        s = clamp(s)
        col = mix(hexc("#22401a"), hexc("#9cc45a"), rng.random())
        cx, cy = rng.uniform(0, n), rng.uniform(0, n)
        wrap_stamp(rgb, a, np.broadcast_to(col, (16, 16, 3)), s * rng.uniform(0.25, 0.6), cx, cy)
    # 작은 꽃
    for _ in range(70):
        col = [hexc("#fff4e0"), hexc("#ffd84a"), hexc("#f0a0c0"), hexc("#c8b0ff")][rng.randint(0, 3)]
        s = np.zeros((9, 9))
        yy, xx = np.mgrid[0:9, 0:9]
        s = clamp(1.5 - np.sqrt((xx - 4) ** 2 + (yy - 4) ** 2))
        cx, cy = rng.uniform(0, n), rng.uniform(0, n)
        wrap_stamp(rgb, a, np.broadcast_to(col, (9, 9, 3)), s * 0.9, cx, cy)
    save("tile_grass", rgb, a)


def tile_road():
    n = 256
    big = fft_noise(n, 1.7, 21)
    fine = fft_noise(n, 0.8, 22)
    t = clamp(big * 0.7 + fine * 0.35 - 0.05)
    rgb = mix(hexc("#7a5a38"), hexc("#b59366"), t)
    # 바퀴 자국 느낌의 결
    _, yy = np.mgrid[0:n, 0:n]
    a = np.ones((n, n))
    rng = random.Random(9)
    for _ in range(55):
        rs = rng.randint(3, 8)
        sz = rs * 2 + 5
        yy, xx = np.mgrid[0:sz, 0:sz] - sz / 2 + 0.5
        e = (xx / rs) ** 2 + (yy / (rs * rng.uniform(0.6, 0.95))) ** 2
        sa = clamp((1 - e) * rs)
        sn = np.sqrt(clamp(1 - e))
        l = clamp((-xx / rs) * LIGHT[0] * -1 + (-yy / rs) * LIGHT[1] * -1 + sn * LIGHT[2])
        col = mix(hexc("#6a5844"), hexc("#c8b898"), rng.uniform(0.3, 0.7))
        srgb = col * (0.55 + 0.6 * l)[..., None]
        cx, cy = rng.uniform(0, n), rng.uniform(0, n)
        # 그림자 먼저
        wrap_stamp(rgb, a, np.zeros((sz, sz, 3)), blur(sa, 1.2) * 0.35, cx + 1.5, cy + 2)
        wrap_stamp(rgb, a, srgb, sa, cx, cy)
    save("tile_road", rgb, a)


def tile_wall():
    """성곽 돌: 엇갈려 쌓은 큰 돌덩이."""
    n = 256
    rows = 4
    rh = n // rows
    rgb = np.zeros((n, n, 3))
    hmap = np.zeros((n, n))
    colmap = np.zeros((n, n, 3))
    rng = random.Random(3)
    yy, xx = np.mgrid[0:n, 0:n]
    for r in range(rows):
        widths = []
        while sum(widths) < n:
            widths.append(rng.randint(56, 104))
        scale = n / sum(widths)
        widths = [w * scale for w in widths]
        off = rng.uniform(0, n)
        x0 = off
        for w in widths:
            cx = x0 + w / 2
            cy = r * rh + rh / 2
            dx = (xx - cx + n / 2) % n - n / 2
            dy = yy - cy
            hw, hh = w / 2 - 3, rh / 2 - 3
            q = np.maximum(np.abs(dx) - hw + 10, 0) ** 2 + np.maximum(np.abs(dy) - hh + 10, 0) ** 2
            d = np.sqrt(q) - 10
            inside = d < 0
            bump = clamp(-d / 12)
            hmap = np.where(inside, np.maximum(hmap, bump), hmap)
            col = mix(hexc("#8d8a80"), hexc("#c9c0ad"), rng.random())
            colmap[inside] = col
            x0 += w
    noise = fft_noise(n, 1.1, 31)
    h = hmap + noise * 0.15 * (hmap > 0)
    nx, ny, nz = heights_normal(blur_wrap(h, 1.5) * 40, 1.0)
    l = lambert(nx, ny, nz)
    stone = colmap * (0.5 + 0.65 * l)[..., None] * (0.88 + 0.24 * noise)[..., None]
    mortar = hexc("#3a342c") * (0.8 + 0.4 * noise)[..., None]
    m = clamp(hmap * 8)
    rgb = mix(mortar, stone, m)
    # 이끼
    moss = smooth(0.65, 0.85, fft_noise(n, 1.9, 33))
    rgb = mix(rgb, hexc("#4e6a30"), moss * 0.45 * (1 - m * 0.5))
    save("tile_wall", rgb, np.ones((n, n)))


def merlon():
    """성가퀴(여장) 돌 한 덩이, 위에서 본 모습."""
    n = 128
    x, y = grid(n)
    d = np.sqrt(np.maximum(np.abs(x) - 0.62, 0) ** 2 + np.maximum(np.abs(y) - 0.62, 0) ** 2) - 0.28
    a = clamp(0.5 - d * n / 2)
    h = clamp(-d * 3)
    noise = fft_noise(n, 1.2, 41)
    nx, ny, nz = heights_normal(blur(h, 2) * 30 + noise * 2, 1.0)
    l = lambert(nx, ny, nz)
    col = mix(hexc("#a39b8a"), hexc("#ddd4bf"), noise)
    rgb = col * (0.45 + 0.7 * l)[..., None]
    # 위 기와 덮개 느낌의 어두운 띠
    cap = clamp(0.5 - (np.abs(y) - 0.12) * n / 2) * a * 0.25
    rgb = mix(rgb, hexc("#3a3a40"), cap)
    out = clamp(0.5 - (d - 0.06) * n / 2)
    rgb2, a2 = over(np.zeros((n, n, 3)), np.zeros((n, n)), np.broadcast_to(hexc("#2a241c"), (n, n, 3)), out)
    rgb2, a2 = over(rgb2, a2, rgb, a)
    save("merlon", rgb2, a2, 64)


def cell_tile():
    """유닛 칸: 마루 판자 3장 + 놋쇠 징."""
    n = 256
    x, y = grid(n)
    d = np.sqrt(np.maximum(np.abs(x) - 0.82, 0) ** 2 + np.maximum(np.abs(y) - 0.82, 0) ** 2) - 0.12
    a = clamp(0.5 - d * n / 2)
    grain = fft_noise(n, 1.0, 51)
    _, yy = np.mgrid[0:n, 0:n]
    plank = np.floor((x + 1) / 2 * 3).clip(0, 2)
    lines = 0.5 + 0.5 * np.sin(y * 3 + (x * 40 + plank * 7 + grain * 6))
    wood = mix(hexc("#6a4426"), hexc("#b07a46"), clamp(0.35 + plank * 0.12 + grain * 0.3))
    wood = wood * (0.86 + 0.14 * lines)[..., None]
    # 판자 사이 홈
    gx = np.abs(((x + 1) / 2 * 3) - np.round((x + 1) / 2 * 3))
    seam = clamp(1 - gx * n / 3 / 2.5) * (np.abs(x) < 0.9)
    wood = mix(wood, hexc("#2e1c0e"), seam * 0.8)
    # 가장자리 입체
    h = clamp(-d * 6)
    nx, ny, nz = heights_normal(blur(h, 3) * 20, 1.0)
    l = lambert(nx, ny, nz)
    wood = wood * (0.65 + 0.5 * l)[..., None]
    # 놋쇠 징 4개
    for sx in (-0.74, 0.74):
        for sy in (-0.74, 0.74):
            dd = np.sqrt((x - sx) ** 2 + (y - sy) ** 2)
            sr = 0.065
            sa = clamp(0.5 - (dd - sr) * n / 2)
            snx, sny = (x - sx) / sr * 0.8, (y - sy) / sr * 0.8
            snz = np.sqrt(clamp(1 - (dd / sr) ** 2))
            sl = lambert(snx, sny, snz)
            col = mix(hexc("#5a3a10"), hexc("#ffe08a"), sl) + spec(snx, sny, snz, 20)[..., None] * 0.6
            wood = mix(wood, col, sa)
    rgb = wood
    edge = clamp(0.5 - (np.abs(d) - 0.012) * n / 2) * 0.7
    rgb = mix(rgb, hexc("#20140a"), edge)
    save("cell", rgb, a, 128)


def floor_tile():
    n = 256
    g = fft_noise(n, 1.4, 61)
    rgb = mix(hexc("#2a1d12"), hexc("#4a3420"), g)
    save("tile_floor", rgb, np.ones((n, n)))


# ---------------------------------------------------------------- 장식
def tree(name, seed, pine=True):
    """쿼터뷰 나무: 아래 줄기 + 위쪽 잎 덩이."""
    n = 512
    rng = random.Random(seed)
    rgb = np.zeros((n, n, 3))
    a = np.zeros((n, n))
    yy, xx = np.mgrid[0:n, 0:n]
    # 땅 그림자
    gsh = blur(clamp(1 - np.sqrt(((xx - 270) / 150.0) ** 2 + ((yy - 470) / 34.0) ** 2)) * 3, 6) * 0.45
    rgb, a = over(rgb, a, np.zeros((n, n, 3)), clamp(gsh))
    # 줄기 (살짝 휜 소나무 줄기)
    tr = np.zeros((n, n))
    for k in range(60):
        t = k / 59
        cx = 256 + math.sin(t * 2.2 + seed) * 14
        cy = 470 - t * 200
        w = 26 - t * 10
        tr = np.maximum(tr, clamp(w - np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)))
    tr = clamp(tr)
    bark = mix(hexc("#3a2414"), hexc("#8a5a34"), clamp((256 - xx) / 40 + 0.5)) * (0.85 + 0.3 * fft_noise(n, 0.7, seed + 9))[..., None]
    rgb, a = over(rgb, a, np.broadcast_to(hexc("#140c08"), (n, n, 3)), blur(dilate((tr > 0.5).astype(float), 4), 1))
    rgb, a = over(rgb, a, bark, tr)
    blobs = []
    for i in range(14):
        ang = rng.uniform(0, math.tau)
        dist = rng.uniform(0, 0.5) ** 0.8
        blobs.append((n / 2 + math.cos(ang) * dist * n * 0.32, n * 0.36 + math.sin(ang) * dist * n * 0.2,
                      rng.uniform(0.13, 0.2) * n))
    blobs.sort(key=lambda b: b[1] - b[0] * 0.3)  # 아래쪽(그림자쪽) 먼저
    if pine:
        dark, lightc = hexc("#173a2a"), hexc("#5e9a52")
    else:
        dark, lightc = hexc("#2a4a1a"), hexc("#9cc050")
    tex = fft_noise(n, 0.9, seed)
    for bx, by, br in blobs:
        d = np.sqrt((xx - bx) ** 2 + (yy - by) ** 2) / br
        # 들쭉날쭉한 잎 가장자리
        ang = np.arctan2(yy - by, xx - bx)
        edge = 1 + 0.08 * np.sin(ang * rng.randint(7, 11) + rng.uniform(0, 6)) + (tex - 0.5) * 0.25
        ba = clamp((edge - d) * br * 0.5)
        nz = np.sqrt(clamp(1 - d * d))
        nxx, nyy = (xx - bx) / br, (yy - by) / br
        l = lambert(nxx, nyy, nz)
        col = mix(dark, lightc, clamp(l * 0.9 + (tex - 0.5) * 0.5))
        # 잎 결
        col = col * (0.85 + 0.3 * fft_noise(n, 0.4, seed + int(bx))[..., None] * 0.6)
        # 이전 덩이 위에 그림자
        sh = clamp((1.15 - np.sqrt((xx - bx - br * 0.12) ** 2 + (yy - by - br * 0.18) ** 2) / br) * 3) * 0.35
        rgb = mix(rgb, rgb * 0.5, sh * a)
        rgb, a = over(rgb, a, col, ba)
    save(name, rgb, a, 192)


def rock(name, seed):
    n = 256
    x, y = grid(n)
    rng = random.Random(seed)
    ang = np.arctan2(y, x)
    r = np.sqrt(x * x + (y * 1.25) ** 2)
    bump = 0.62 + sum(rng.uniform(0.02, 0.06) * np.sin(ang * k + rng.uniform(0, 6)) for k in (2, 3, 5, 7))
    d = r - bump
    a = clamp(0.5 - d * n / 2)
    h = clamp(-d * 2.5) ** 0.7
    tex = fft_noise(n, 1.2, seed)
    nx, ny, nz = heights_normal(blur(h, 3) * 60 + tex * 4, 1.0)
    l = lambert(nx, ny, nz)
    col = mix(hexc("#6a675e"), hexc("#bdb5a2"), tex)
    rgb = col * (0.35 + 0.8 * l)[..., None]
    moss = smooth(0.55, 0.8, fft_noise(n, 1.8, seed + 1)) * clamp(-y)
    rgb = mix(rgb, hexc("#5a7a34"), moss * 0.6)
    out = clamp(0.5 - (d - 0.04) * n / 2)
    o_rgb, o_a = over(np.zeros((n, n, 3)), np.zeros((n, n)), np.broadcast_to(hexc("#1e1a16"), (n, n, 3)), out)
    o_rgb, o_a = over(o_rgb, o_a, rgb, a)
    save(name, o_rgb, o_a, 128)


def jars():
    """장독 세 개 (위에서 비스듬히)."""
    n = 512
    rgb = np.zeros((n, n, 3))
    a = np.zeros((n, n))
    yy, xx = np.mgrid[0:n, 0:n]
    for cx, cy, rr in [(200, 300, 120), (330, 250, 100), (300, 380, 85)]:
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / rr
        ja = clamp((1 - d) * rr * 0.5)
        nz = np.sqrt(clamp(1 - d * d))
        nxx, nyy = (xx - cx) / rr, (yy - cy) / rr
        l = lambert(nxx, nyy, nz)
        col = mix(hexc("#2a160c"), hexc("#8a4a24"), l) + spec(nxx, nyy, nz, 40)[..., None] * 0.7
        # 뚜껑
        dl = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / (rr * 0.55)
        la = clamp((1 - dl) * rr * 0.3)
        lz = np.sqrt(clamp(1 - dl * dl))
        ll = lambert((xx - cx) / (rr * 0.55), (yy - cy) / (rr * 0.55), lz)
        lid = mix(hexc("#3a1e10"), hexc("#a05a2c"), ll) + spec((xx - cx) / (rr * .55), (yy - cy) / (rr * .55), lz, 40)[..., None] * 0.5
        o = clamp((1.06 - d) * rr * 0.5)
        rgb, a = over(rgb, a, np.broadcast_to(hexc("#120a06"), (n, n, 3)), o)
        rgb, a = over(rgb, a, col, ja)
        rgb, a = over(rgb, a, np.broadcast_to(hexc("#1a0e08"), (n, n, 3)), clamp((1.08 - dl) * rr * 0.3) * 0.8)
        rgb, a = over(rgb, a, lid, la)
    save("jars", rgb, a, 160)


def gate():
    """출발 지점 기와지붕 문 (쿼터뷰)."""
    n = 512
    yy, xx = np.mgrid[0:n, 0:n].astype(float)
    rgb = np.zeros((n, n, 3))
    a = np.zeros((n, n))

    def put(mask, col, gloss=0.0, line=True):
        nonlocal rgb, a
        mask = clamp(mask)
        h = blur(mask, 6)
        nx, ny, nz = heights_normal(h, 24)
        l = lambert(nx, ny, nz)
        c = col * (0.6 + 0.5 * l)[..., None] + spec(nx, ny, nz, 30)[..., None] * gloss
        if line:
            er = ndimage.grey_erosion(mask, size=(5, 5))
            c = mix(c, col * 0.35, blur(clamp(mask - er), 0.7))
        rgb, a = over(rgb, a, c, mask)

    def box(x0, y0, x1, y1):
        return ((xx >= x0) & (xx <= x1) & (yy >= y0) & (yy <= y1)).astype(float)

    sh = blur(box(90, 440, 430, 470), 10) * 0.5
    rgb, a = over(rgb, a, np.zeros((n, n, 3)), sh)
    # 돌 기단
    put(box(100, 430, 412, 462), hexc("#9a9282"))
    # 붉은 기둥
    for px in (140, 350):
        put(box(px, 230, px + 24, 436), hexc("#b0301e"), 0.3)
    # 단청 들보
    put(box(118, 220, 396, 250), hexc("#2a7a6a"), 0.2)
    put(box(126, 228, 388, 236), hexc("#e8c060"), 0.0, False)
    # 기와 지붕 (처마 끝이 들린 곡선)
    u = (xx - 256) / 210
    eave = 214 - 26 * u ** 4 * (np.abs(u) <= 1.25)
    ridge = 132 - 14 * u ** 4
    roof = ((np.abs(u) <= 1.18) & (yy <= eave) & (yy >= ridge)).astype(float)
    roof = blur(roof, 1.0)
    tiles = 0.5 + 0.5 * np.sin(xx / 7.0)
    rc = mix(hexc("#1e2228"), hexc("#5a6474"), clamp(0.3 + 0.5 * tiles + (214 - yy) / 160))
    put(roof, rc, 0.4)
    # 용마루
    put(blur(((np.abs(u) <= 0.95) & (np.abs(yy - ridge + 6) <= 10)).astype(float), 1), hexc("#2a2e36"), 0.5)
    # 현판
    put(box(220, 236, 292, 266), hexc("#1a1410"))
    put(box(226, 242, 286, 260), hexc("#c8a040"), 0.5, False)
    out_rgb, out_a = over(np.zeros((n, n, 3)), np.zeros((n, n)), np.broadcast_to(hexc("#140c08"), (n, n, 3)),
                          blur(dilate((a > 0.6).astype(float), 3), 1) * 0.9)
    out_rgb, out_a = over(out_rgb, out_a, rgb, a)
    save("gate", out_rgb, out_a, 256)


def gate_flag():
    """출발 지점 깃발 (붉은 기)."""
    n = 256
    ia = icon_alpha("flying-flag", n, box=0.8)
    hull = fill_holes(ia)
    h = blur(ia, 4)
    nx, ny, nz = heights_normal(h, 18)
    l = lambert(nx, ny, nz)
    col = mix(hexc("#7a1010"), hexc("#ff5a3a"), l)
    rgb, a = over(np.zeros((n, n, 3)), np.zeros((n, n)), np.broadcast_to(hexc("#ffd060"), (n, n, 3)), blur(dilate(ia, 5), 1))
    rgb, a = over(rgb, a, np.broadcast_to(hexc("#2a0808"), (n, n, 3)), blur(dilate(ia, 3), 0.8))
    rgb, a = over(rgb, a, col, ia)
    save("gate_flag", rgb, a, 128)


def coin():
    n = 256
    x, y = grid(n)
    r = np.sqrt(x * x + y * y)
    a = clamp(0.5 - (r - 0.92) * n / 2)
    hole = clamp(0.5 - (np.maximum(np.abs(x), np.abs(y)) - 0.2) * n / 2)
    t = (r - 0.6) / 0.33
    nz = np.sqrt(clamp(1 - t * t)) * 0.6 + 0.4
    rx, ry = x / np.maximum(r, 1e-6), y / np.maximum(r, 1e-6)
    l = lambert(rx * t * 0.8, ry * t * 0.8, nz)
    col = mix(hexc("#6a4208"), hexc("#ffe58a"), l) + spec(rx * t * 0.8, ry * t * 0.8, nz, 30)[..., None] * 0.6
    rgb = col
    a = a * (1 - hole)
    ring = clamp(0.5 - (np.abs(r - 0.62) - 0.02) * n / 2) * 0.5
    rgb = mix(rgb, hexc("#8a5a10"), ring)
    save("coin", rgb, a, 64)


# ---------------------------------------------------------------- UI
def rounded_rect_sdf(x, y, hw, hh, rad):
    qx, qy = np.abs(x) - hw + rad, np.abs(y) - hh + rad
    return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - rad


def ui_panel():
    """판넬 배경: 옻칠한 나무 + 금색 테두리 + 모서리 장식. 9칸 나누기 테두리 32px."""
    n = 128
    yy, xx = np.mgrid[0:n, 0:n].astype(float) + 0.5
    x, y = xx - n / 2, yy - n / 2
    d = rounded_rect_sdf(x, y, n / 2 - 1, n / 2 - 1, 14)
    a = clamp(0.5 - d)
    grain = fft_noise(n, 1.0, 71)
    lac = mix(hexc("#1c120c"), hexc("#3a2418"), clamp(0.5 - y / n * 0.9 + (grain - 0.5) * 0.3))
    rgb = lac
    # 바깥 금테 (두꺼운)
    outer = clamp(0.5 - (np.abs(d + 3.5) - 2.2))
    gold = mix(hexc("#7a5218"), hexc("#ffe08a"), clamp(0.5 - y / n * 1.2))
    rgb = mix(rgb, gold, outer)
    # 안쪽 가는 금선
    inner = clamp(0.5 - (np.abs(d + 10) - 0.7)) * 0.85
    rgb = mix(rgb, gold * 0.9, inner)
    # 모서리 꺾쇠 장식
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (n / 2 - 17), sy * (n / 2 - 17)
            lx = (np.abs(x - cx) < 7) & (np.abs(y - cy) < 1.4)
            ly = (np.abs(y - cy) < 7) & (np.abs(x - cx) < 1.4)
            dot = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) < 2.6
            m = blur((lx | ly | dot).astype(float), 0.5)
            rgb = mix(rgb, gold, clamp(m * 1.5))
    # 안쪽 그림자
    rgb = rgb * (1 - 0.3 * clamp(1 + (d + 12) / 10) * (d < -12))[..., None]
    save("ui_panel", rgb, a)


def ui_button():
    """버튼: 밝은 회색 볼록판 (코드에서 색을 곱함). 9칸 나누기 테두리 24px."""
    n = 96
    yy, xx = np.mgrid[0:n, 0:n].astype(float) + 0.5
    x, y = xx - n / 2, yy - n / 2
    d = rounded_rect_sdf(x, y, n / 2 - 1, n / 2 - 2, 13)
    a = clamp(0.5 - d)
    v = 1.0 - clamp((y + n / 2) / n) * 0.3
    rgb = np.dstack([v, v, v])
    # 윗면 하이라이트 선, 아래 그림자 띠
    hl = clamp(0.5 - (np.abs(d + 4) - 1.0)) * clamp(-y / (n / 2)) * 0.6
    rgb = mix(rgb, np.ones(3), hl)
    bot = clamp((y - n / 2 + 12) / 8) * (d < -1)
    rgb = mix(rgb, np.array([0.55, 0.55, 0.55]), bot * 0.6)
    # 금색 테두리 (곱해져도 밝게 남도록 밝은 노랑)
    rim = clamp(0.5 - (np.abs(d + 1.6) - 1.4))
    rgb = mix(rgb, hexc("#fff2c0"), rim * 0.9)
    edge = clamp(0.5 - (np.abs(d) - 0.8))
    rgb = mix(rgb, np.array([0.18, 0.15, 0.12]), edge * 0.8)
    save("ui_button", rgb, a)


def ui_box():
    """작은 상자(칩·이름표): 밝은 판 + 얇은 테두리. 색을 곱해서 쓴다. 테두리 12px."""
    n = 48
    yy, xx = np.mgrid[0:n, 0:n].astype(float) + 0.5
    x, y = xx - n / 2, yy - n / 2
    d = rounded_rect_sdf(x, y, n / 2 - 1, n / 2 - 1, 9)
    a = clamp(0.5 - d)
    v = 1.0 - clamp((y + n / 2) / n) * 0.22
    rgb = np.dstack([v, v, v])
    rim = clamp(0.5 - (np.abs(d + 1.5) - 0.9))
    rgb = mix(rgb, hexc("#ffe7a8") * 1.6, rim * 0.55)
    save("ui_box", rgb, a)


def ui_roof():
    """위쪽 바 장식: 기와 처마 (가로로 반복)."""
    w, h = 128, 40
    yy, xx = np.mgrid[0:h, 0:w].astype(float) + 0.5
    rgb = np.zeros((h, w, 3))
    a = np.zeros((h, w))
    # 기와 골: 가로 주기 32
    u = (xx % 32) / 32 * 2 - 1
    tile_h = np.sqrt(clamp(1 - u * u))
    body = (yy < 30)
    l = clamp(0.35 + 0.65 * tile_h * (1 - u * 0.4))
    col = mix(hexc("#1a1f26"), hexc("#5a6676"), l)
    rgb = np.where(body[..., None], col, rgb)
    a = np.where(body, 1.0, a)
    # 막새 (둥근 끝)
    for cx in range(16, w + 32, 32):
        d = np.sqrt(((xx - cx + w / 2) % w - w / 2) ** 2 + (yy - 30) ** 2)
        m = clamp(9.5 - d)
        nz = np.sqrt(clamp(1 - (d / 9) ** 2))
        ll = lambert((xx - cx) / 9, (yy - 30) / 9, nz)
        c2 = mix(hexc("#22262c"), hexc("#8a96a6"), ll)
        rgb = mix(rgb, c2, m)
        a = np.maximum(a, m)
        # 연꽃 무늬 점
        ring = clamp(1.2 - np.abs(d - 5.5)) * m * 0.5
        rgb = mix(rgb, hexc("#20242a"), ring)
    # 아래 단청 띠
    save("ui_roof", rgb, a)


def ui_dancheong():
    """단청 띠 (가로 반복): 녹청 바탕 + 붉은·금 무늬."""
    w, h = 128, 24
    yy, xx = np.mgrid[0:h, 0:w].astype(float) + 0.5
    rgb = np.broadcast_to(hexc("#1e6a5a"), (h, w, 3)).copy()
    rgb = mix(rgb, hexc("#0e3a32"), clamp((yy - 18) / 6))
    # 위·아래 금선
    rgb = mix(rgb, hexc("#e8c060"), clamp(1.5 - np.abs(yy - 2)))
    rgb = mix(rgb, hexc("#e8c060"), clamp(1.5 - np.abs(yy - 21)))
    # 마름모 + 꽃잎
    u = (xx % 32) - 16
    v = yy - 11.5
    dia = np.abs(u) / 9 + np.abs(v) / 6
    rgb = mix(rgb, hexc("#c8302a"), clamp((1 - dia) * 6))
    rgb = mix(rgb, hexc("#f4e0a0"), clamp((0.45 - dia) * 8))
    circ = np.sqrt(((xx + 16) % 32 - 16) ** 2 + v ** 2)
    rgb = mix(rgb, hexc("#2a3a8a"), clamp(4 - circ))
    rgb = mix(rgb, hexc("#ffffff"), clamp(1.8 - circ) * 0.8)
    save("ui_dancheong", rgb, np.ones((h, w)))


def main():
    units = json.load(open(os.path.join(ROOT, "Assets/Resources/Data/units.json")))["units"]
    # 유닛 그림은 Tools/gen_chars.py (캐릭터)가 만든다. 메달(unit_token)은 예비로 남겨 둠.
    grades = json.load(open(os.path.join(ROOT, "Assets/Resources/Data/monster_grades.json")))["grades"]
    # 몬스터는 Tools/gen_chars.py가 만든다 (거상풍 사냥터 몬스터).
    tile_grass()
    tile_road()
    tile_wall()
    floor_tile()
    merlon()
    cell_tile()
    tree("tree_pine", 1, True)
    tree("tree_pine2", 2, True)
    tree("tree_leaf", 3, False)
    rock("rock_1", 4)
    rock("rock_2", 5)
    jars()
    gate_flag()
    gate()
    coin()
    ui_panel()
    ui_button()
    ui_box()
    ui_roof()
    ui_dancheong()
    print("done ->", OUT)


if __name__ == "__main__":
    main()
