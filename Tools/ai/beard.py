"""뾰족뾰족한 턱수염 + 끝이 올라간 팔자수염을 일러스트풍으로 덮어 그린다(창잡이용 좌표).
사용: python3 beard.py 입력.png 출력.png"""
import sys
from PIL import Image, ImageDraw
SS = 4
def P(pts): return [(x * SS, y * SS) for x, y in pts]
def main(src, dst):
    im = Image.open(src).convert("RGBA")
    big = Image.new("RGBA", (im.width * SS, im.height * SS)); d = ImageDraw.Draw(big)
    ink, hair, shine = (20, 16, 18, 255), (36, 31, 34, 255), (92, 86, 96, 255)
    top = [(262, 372), (276, 420), (300, 452), (340, 470), (387, 466), (434, 470), (474, 452), (498, 420), (552, 372)]
    bottom = [(556, 470), (528, 486), (514, 548), (484, 512), (458, 584), (428, 530),
              (387, 622), (346, 530), (316, 584), (290, 512), (260, 548), (246, 486), (258, 470)]
    bottom = [(x, 470 + (y - 470) * 0.72) for x, y in bottom]
    poly = top + bottom
    d.polygon(P(poly), fill=ink)
    # 안쪽(외곽선 두께만큼 줄임)
    cx = sum(p[0] for p in poly) / len(poly); cy = sum(p[1] for p in poly) / len(poly)
    inner = [(cx + (x - cx) * 0.95, cy + (y - cy) * 0.93) for x, y in poly]
    d.polygon(P(inner), fill=hair)
    # 털결(밝은 선)
    for x0, y0, x1, y1 in [] and [(300, 480, 318, 560), (345, 490, 350, 585), (387, 495, 387, 596),
                           (430, 490, 425, 585), (475, 480, 457, 560), (520, 470, 510, 520), (262, 472, 272, 520)]:
        d.line(P([(x0, y0), (x1, y1)]), fill=shine, width=3 * SS)
    # 입(작은 붉은 선)
    d.line(P([(372, 478), (402, 478)]), fill=(150, 60, 60, 255), width=5 * SS)
    # 팔자수염: 가운데에서 양옆으로 뻗다가 끝이 위로 뾰족하게
    for s in (-1, 1):
        m = [(387, 440), (387 + s * 30, 432), (387 + s * 70, 440), (387 + s * 105, 428), (387 + s * 122, 400),
             (387 + s * 112, 438), (387 + s * 72, 462), (387 + s * 30, 458), (387, 462)]
        d.polygon(P(m), fill=ink)
        mi = [(387 + s * 4, 444), (387 + s * 30, 437), (387 + s * 70, 445), (387 + s * 100, 434), (387 + s * 112, 418),
              (387 + s * 104, 440), (387 + s * 70, 456), (387 + s * 30, 453), (387 + s * 4, 456)]
        d.polygon(P(mi), fill=hair)
        d.line(P([(387 + s * 30, 443), (387 + s * 85, 444)]), fill=shine, width=2 * SS)
    big = big.resize(im.size, Image.LANCZOS)
    im.alpha_composite(big); im.convert("RGB").save(dst)
if __name__ == "__main__": main(*sys.argv[1:3])
