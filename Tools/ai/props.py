"""AI가 잘 못 그리는 소품(화포 등)을 일러스트풍으로 덧그린다.
사용: python3 props.py cannon 입력.png 출력.png 뒤끝x,y 포구x,y 굵기"""
import sys, numpy as np
from PIL import Image, ImageDraw
SS = 4

def cannon(src, dst, a, b, r):
    im = Image.open(src).convert("RGBA")
    big = Image.new("RGBA", (im.width * SS, im.height * SS)); d = ImageDraw.Draw(big)
    a, b = np.array(a, float), np.array(b, float)
    u = (b - a) / np.linalg.norm(b - a); n = np.array([-u[1], u[0]])
    P = lambda v: tuple(v * SS)
    ink, iron, hi, brass = (22, 20, 24, 255), (58, 60, 70, 255), (120, 126, 140, 255), (196, 150, 60, 255)
    def tube(p0, p1, r0, r1, fill):
        q = [p0 + n * r0, p1 + n * r1, p1 - n * r1, p0 - n * r0]
        d.polygon([P(p) for p in q], fill=fill)
    L = np.linalg.norm(b - a)
    # 외곽선 → 몸통 → 반사광
    tube(a - u * 6, b + u * 6, r + 7, r * 0.86 + 7, ink)
    d.ellipse([*(P(a - u * 4 - np.array([r + 9, r + 9]))), *(P(a - u * 4 + np.array([r + 9, r + 9])))], fill=ink)
    tube(a, b, r, r * 0.86, iron)
    d.ellipse([*(P(a - np.array([r, r]))), *(P(a + np.array([r, r])))], fill=iron)
    tube(a + n * r * 0.45, b + n * r * 0.4, r * 0.18, r * 0.14, hi)
    # 놋쇠 띠
    for t in (0.18, 0.55, 0.9):
        c = a + u * L * t; rr = r * (1 - 0.14 * t) + 5
        tube(c - u * 7, c + u * 7, rr + 4, rr + 4, ink)
        tube(c - u * 4, c + u * 4, rr, rr, brass)
    # 포구(벌어진 입) + 구멍
    m = b + u * 4
    d.ellipse([*(P(m - np.array([r * 0.5, r * 1.05]))), *(P(m + np.array([r * 0.5, r * 1.05])))], fill=ink)
    d.ellipse([*(P(m - np.array([r * 0.3, r * 0.62]))), *(P(m + np.array([r * 0.3, r * 0.62])))], fill=(8, 6, 8, 255))
    # 심지
    f = a + u * L * 0.1 - n * (r + 6)
    d.line([P(f), P(f - n * 22 - u * 10)], fill=ink, width=6 * SS)
    d.line([P(f), P(f - n * 20 - u * 9)], fill=(150, 110, 60, 255), width=3 * SS)
    big = big.resize(im.size, Image.LANCZOS)
    im.alpha_composite(big); im.convert("RGB").save(dst)

if __name__ == "__main__":
    k = sys.argv[1]
    if k == "cannon":
        cannon(sys.argv[2], sys.argv[3], tuple(map(float, sys.argv[4].split(","))), tuple(map(float, sys.argv[5].split(","))), float(sys.argv[6]))


def headband(src, dst, pts, thick=32, color=(246, 246, 242, 255), tails=True):
    """머리띠(이마를 가로지르는 띠 + 뒤로 날리는 두 가닥 끈)를 덧그린다. pts: 띠 중심선 3점 이상."""
    im = Image.open(src).convert("RGBA")
    big = Image.new("RGBA", (im.width * SS, im.height * SS)); d = ImageDraw.Draw(big)
    ink, shade = (30, 26, 28, 255), (200, 200, 206, 255)
    pts = [np.array(p, float) for p in pts]
    # 부드러운 곡선(2차 베지어 연결)
    curve = []
    for t in np.linspace(0, 1, 30):
        a, b, c = pts[0], pts[1], pts[2]
        curve.append((1 - t) ** 2 * a + 2 * (1 - t) * t * b + t ** 2 * c)
    def strip(cs, w, fill):
        L, R = [], []
        for i, p in enumerate(cs):
            tg = cs[min(i + 1, len(cs) - 1)] - cs[max(i - 1, 0)]; tg /= np.linalg.norm(tg)
            n = np.array([-tg[1], tg[0]])
            L.append(p + n * w / 2); R.append(p - n * w / 2)
        d.polygon([tuple(q * SS) for q in L + R[::-1]], fill=fill)
    if tails:
        e = curve[-1]
        for k, (dx, dy) in enumerate([(70, 40), (55, 85)]):
            tc = [e + np.array([dx * s, dy * s + 12 * np.sin(s * 3)]) for s in np.linspace(0, 1, 12)]
            strip(tc, 22 + 6 * 0, ink); strip(tc, 14, color if k == 0 else shade)
    strip(curve, thick + 10, ink)
    strip(curve, thick, color)
    strip([p + np.array([0, thick * 0.22]) for p in curve], thick * 0.25, shade)
    big = big.resize(im.size, Image.LANCZOS)
    im.alpha_composite(big); im.convert("RGB").save(dst)
