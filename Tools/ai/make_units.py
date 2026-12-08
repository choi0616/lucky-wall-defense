"""AI로 그린 유닛 그림을 게임용 몸/무기/전체 PNG로 만든다.
원본은 Tools/ai/src/<id>.png(창을 지우고 끈을 그린 상태), 결과는 Assets/Resources/Art/unit_<id>{,_body,_wpn}.png.
손 위치(512 기준)는 Unit.cs의 HandOverride와 같아야 한다."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(__file__))
from cutout import matte
ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
N, SS = 512, 4

UNITS = {
    # id: 원본 손 위치(x,y), 원본 발밑 y, 배율, 반전 후 몸 중심 x, 창 방향(원본 기준 손→창끝), 위/아래 길이, 날 길이/폭
    "spearman": dict(hand=(140, 580), foot=986, scale=0.42, center_x=370,
                     up=(40, -887), up_len=165, down_len=140, blade=(122, 58),
                     # 앞팔(소매 끝+주먹)을 떼어 따로 움직일 영역(512 기준)과 팔꿈치 기준점
                     arm_box=(318, 264, 384, 330), arm_pivot=(318, 297)),
}


def spear(hand, u, up_len, down_len, blade_len, blade_w):
    im = Image.new("RGBA", (N * SS, N * SS)); d = ImageDraw.Draw(im)
    h = np.array(hand, float); u = np.array(u, float); u /= np.linalg.norm(u); n = np.array([-u[1], u[0]])
    P = lambda v: tuple(v * SS)
    top, bot = h + u * up_len, h - u * down_len
    ink, wood, wood_hi = (34, 26, 22, 255), (112, 72, 40, 255), (160, 112, 68, 255)
    d.line([P(bot), P(top)], fill=ink, width=17 * SS)
    d.line([P(bot + u * 3), P(top - u * 3)], fill=wood, width=11 * SS)
    d.line([P(bot + u * 5 + n * 2.5), P(top - u * 5 + n * 2.5)], fill=wood_hi, width=3 * SS)
    base = top
    tip = base + u * blade_len
    sh = base + u * blade_len * 0.28
    W = blade_w
    out = [base, sh + n * W / 2, base + u * blade_len * 0.62 + n * W * 0.33, tip,
           base + u * blade_len * 0.62 - n * W * 0.33, sh - n * W / 2]
    d.polygon([P(p) for p in out], fill=ink)
    c = sum(out) / len(out)
    inner = [c + (p - c) * 0.84 for p in out]
    d.polygon([P(p) for p in inner], fill=(200, 208, 218, 255))
    d.polygon([P(p) for p in inner[:4]], fill=(150, 160, 176, 255))
    d.line([P(base + u * blade_len * 0.12), P(base + u * blade_len * 0.9)], fill=(250, 252, 255, 255), width=4 * SS)
    # 쇠고리 + 붉은 술
    d.line([P(base - u * 14), P(base + u * 4)], fill=ink, width=22 * SS)
    d.line([P(base - u * 11), P(base + u * 1)], fill=(184, 146, 70, 255), width=15 * SS)
    for k in (-1, 0, 1):
        d.line([P(base - u * 14), P(base - u * 44 + n * 11 * k)], fill=(200, 40, 36, 255), width=6 * SS)
    return im.resize((N, N), Image.LANCZOS)


def build(uid, cfg):
    src = os.path.join(os.path.dirname(__file__), "src", uid + ".png")
    m = matte(src).transpose(Image.FLIP_LEFT_RIGHT)
    W0, H0 = m.size
    s = cfg["scale"]
    hx, hy = W0 - cfg["hand"][0], cfg["hand"][1]
    # 원본 → 512 캔버스: (x - cx)*s + 256, (y - foot)*s + 470
    cx = cfg["center_x"]  # 좌우반전 후 좌표
    tx = lambda x: (x - cx) * s + 256
    ty = lambda y: (y - cfg["foot"]) * s + 470
    small = m.resize((round(W0 * s), round(H0 * s)), Image.LANCZOS)
    body = Image.new("RGBA", (N, N))
    body.alpha_composite(small, (round(tx(0)), round(ty(0))))
    hand = (tx(hx), ty(hy))
    ux, uy = cfg["up"]
    wpn = spear(hand, (-ux, uy), cfg["up_len"], cfg["down_len"], *cfg["blade"])
    # 창은 몸 뒤(주먹이 자루를 덮어 쥔 것처럼 보이게)
    full = wpn.copy(); full.alpha_composite(body)
    if "arm_box" in cfg:
        x0, y0, x1, y1 = cfg["arm_box"]
        a = np.asarray(body).copy()
        arm = np.zeros_like(a)
        arm[y0:y1, x0:x1] = a[y0:y1, x0:x1]
        a[y0:y1, x0:x1] = 0
        body = Image.fromarray(a); Image.fromarray(arm).save(os.path.join(ART, f"unit_{uid}_arm.png"))
        print(uid, "arm pivot(512) =", cfg["arm_pivot"])
    body.save(os.path.join(ART, f"unit_{uid}_body.png"))
    wpn.save(os.path.join(ART, f"unit_{uid}_wpn.png"))
    full.save(os.path.join(ART, f"unit_{uid}.png"))
    print(uid, "hand(512) =", tuple(round(v, 1) for v in hand), "bbox", body.getbbox())


# 무기까지 AI가 함께 그린 한 장짜리 유닛: 몸 전체를 움직이는 모션을 쓴다.
# flip: 원본이 왼쪽을 보고 있으면 True (게임 기본 방향은 오른쪽)
TOKENS = {
    "archer": dict(), "ronin": dict(), "gunner": dict(flip=True), "taoist": dict(flip=True),
    "cannoneer": dict(), "beastman": dict(flip=True), "shaman": dict(),
    # 고급
    "yisunsin": dict(), "gwonyul": dict(), "torano": dict(), "zhuge": dict(), "leigong": dict(), "phoenix": dict(),
    # 정예·각성
    "sihochung": dict(), "turtle": dict(flip=True), "firecart": dict(), "a_siho": dict(), "a_torano": dict(), "a_zhuge": dict(),
    # 전설
    "qinglong": dict(), "zhuque": dict(), "jiguk": dict(), "damun": dict(), "hundun": dict(), "taotie": dict(),
    "hangsamse": dict(), "budong": dict(),
    # 신규(뽑기) 유닛 — 거상 용병 기반
    "swordsman": dict(), "monk": dict(), "scholar": dict(), "sinrip": dict(), "seimei": dict(), "zhurong": dict(),
    "dongfang": dict(), "kimyusin": dict(), "baekho": dict(), "hyeonmu": dict(), "gungi": dict(), "jeungjang": dict(),
    "gwangmok": dict(), "a_jiguk": dict(), "a_damun": dict(), "a_jeungjang": dict(), "a_gwangmok": dict(),
}


def build_token(uid, cfg, out_name=None):
    src = os.path.join(os.path.dirname(__file__), "src", uid + ".png")
    m = matte(src)
    if cfg.get("flip"):
        m = m.transpose(Image.FLIP_LEFT_RIGHT)
    m = m.crop(m.getbbox())
    w, h = m.size
    s = min(cfg.get("height", 405) / h, 470 / w)
    m = m.resize((round(w * s), round(h * s)), Image.LANCZOS)
    out = Image.new("RGBA", (N, N))
    out.alpha_composite(m, (round(256 - m.width / 2 + cfg.get("dx", 0)), 472 - m.height))
    if out_name:
        out.save(os.path.join(ART, out_name + ".png")); print(out_name, out.getbbox()); return
    out.save(os.path.join(ART, f"unit_{uid}.png"))
    for suf in ("_body", "_wpn", "_arm"):
        p = os.path.join(ART, f"unit_{uid}{suf}.png")
        if os.path.exists(p):
            os.remove(p)
            if os.path.exists(p + ".meta"):
                os.remove(p + ".meta")
    print(uid, "token", out.getbbox())


# 몬스터(오른쪽을 보게): 원본 Tools/ai/src/mon_*.png → Art/mon_*.png
MONSTERS = {k: dict(height=420) for k in
            ["mon_1", "mon_2", "mon_3", "mon_4", "mon_5", "mon_6", "mon_7", "mon_8", "mon_9", "mon_10", "mon_boss", "mon_bonus"]}


if __name__ == "__main__":
    for k, v in MONSTERS.items():
        build_token(k, v, out_name=k)
    for k, v in UNITS.items():
        build(k, v)
    for k, v in TOKENS.items():
        build_token(k, v)
    # 배경 조각이 남는 그림 정리
    from deblob import deblob
    for k in ("monk", "baekho", "hyeonmu"):
        deblob(os.path.join(ART, f"unit_{k}.png"))
    # 무기를 따로 움직이는 유닛: 기존 무기를 지우고 코드 무기를 만들거나(RIGS), AI 무기를 잘라낸다(CUTS)
    import rigs
    for k in list(rigs.RIGS) + list(rigs.CUTS):
        p = os.path.join(os.path.dirname(__file__), "src", f"_rig_{k}.png")
        if os.path.exists(p): os.remove(p)
    rigs.all_rigs()
