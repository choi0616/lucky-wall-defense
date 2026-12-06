"""창 자루 끝에 큰 창날을 그려 덮는다(일러스트풍: 검은 외곽선 + 은색 면 + 반사광).
사용: python3 spearhead.py 입력.png 출력.png 밑동x,밑동y 자루아래x,자루아래y 날길이 날폭"""
import sys, numpy as np
from PIL import Image, ImageDraw

def draw(src, dst, top, bot, L, W, ss=4):
    im = Image.open(src).convert("RGBA")
    big = Image.new("RGBA", (im.width * ss, im.height * ss))
    d = ImageDraw.Draw(big)
    t, b = np.array(top, float), np.array(bot, float)
    u = (t - b) / np.linalg.norm(t - b); n = np.array([-u[1], u[0]])
    base = t                                     # 날 밑동
    P = lambda v: tuple(v * ss)
    tip = base + u * L
    shoulder = base + u * L * 0.28
    outline = [base, shoulder + n * W / 2, base + u * L * 0.62 + n * W * 0.33, tip,
               base + u * L * 0.62 - n * W * 0.33, shoulder - n * W / 2]
    lw = 6 * ss
    d.polygon([P(p) for p in outline], fill=(40, 34, 32, 255))
    # 안쪽 면(외곽선 두께만큼 줄이기)
    c = sum(outline) / len(outline)
    inner = [c + (p - c) * 0.84 for p in outline]
    d.polygon([P(p) for p in inner], fill=(196, 204, 214, 255))
    # 한쪽 면 그림자 + 가운데 능선 반사광
    half = [inner[0], inner[1], inner[2], inner[3]]
    d.polygon([P(p) for p in half], fill=(150, 160, 175, 255))
    d.line([P(base + u * L * 0.1), P(base + u * L * 0.92)], fill=(250, 252, 255, 255), width=int(3 * ss))
    # 소켓(쇠 고리)
    s0, s1 = base - u * 18, base + u * 4
    d.line([P(s0), P(s1)], fill=(40, 34, 32, 255), width=int(22 * ss))
    d.line([P(s0 + u * 3), P(s1 - u * 3)], fill=(176, 140, 70, 255), width=int(14 * ss))
    big = big.resize(im.size, Image.LANCZOS)
    im.alpha_composite(big); im.convert("RGB").save(dst)

if __name__ == "__main__":
    a = sys.argv[1:]
    draw(a[0], a[1], tuple(map(float, a[2].split(","))), tuple(map(float, a[3].split(","))), float(a[4]), float(a[5]))
