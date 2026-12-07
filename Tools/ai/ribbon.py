"""머리띠 매듭에서 뒤로 휘날리는 붉은 끈 두 가닥을 일러스트풍으로 그린다.
사용: python3 ribbon.py 입력.png 출력.png 매듭x,매듭y"""
import sys, numpy as np
from PIL import Image, ImageDraw
SS = 4
def strip(d, pts, w0, w1, fill, ink):
    pts = np.array(pts, float); n = len(pts)
    L, R = [], []
    for i in range(n):
        t = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]; t /= np.linalg.norm(t)
        nn = np.array([-t[1], t[0]]); w = (w0 + (w1 - w0) * i / (n - 1)) / 2
        L.append(pts[i] + nn * w); R.append(pts[i] - nn * w)
    poly = [tuple(p * SS) for p in L + R[::-1]]
    d.polygon(poly, fill=ink)
    c = pts.mean(0)
    inner = [tuple((c + (np.array(p) / SS - c) * 0.86) * SS) for p in poly]
    d.polygon(inner, fill=fill)
def main(src, dst, knot):
    im = Image.open(src).convert("RGBA")
    big = Image.new("RGBA", (im.width * SS, im.height * SS)); d = ImageDraw.Draw(big)
    kx, ky = knot
    ink, red, dark = (40, 16, 16, 255), (214, 44, 40, 255), (160, 26, 30, 255)
    curve = lambda a, b, c_, k: [(kx + a * s + c_ * np.sin(s * k), ky + b * s) for s in np.linspace(0, 1, 9)]
    up = [(kx + 95 * s, ky - 10 + 60 * s - 30 * np.sin(s * 3.1)) for s in np.linspace(0, 1, 9)]
    dn = [(kx + 70 * s + 10 * np.sin(s * 5), ky + 8 + 110 * s) for s in np.linspace(0, 1, 9)]
    strip(d, dn, 26, 10, dark, ink)
    strip(d, up, 28, 10, red, ink)
    d.ellipse([(kx - 15) * SS, (ky - 13) * SS, (kx + 15) * SS, (ky + 13) * SS], fill=ink)
    d.ellipse([(kx - 10) * SS, (ky - 8) * SS, (kx + 10) * SS, (ky + 8) * SS], fill=red)
    big = big.resize(im.size, Image.LANCZOS)
    im.alpha_composite(big); im.convert("RGB").save(dst)
if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], tuple(map(float, sys.argv[3].split(","))))
