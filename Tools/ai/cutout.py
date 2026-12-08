"""단색(흰/회색) 배경을 지우고 캐릭터만 잘라 정사각 PNG로 저장.
배경은 가장자리에서 이어진, 배경색과 비슷한 영역으로 판단한다(외부 모델 없이 동작).
사용: python3 cutout.py 입력.png 출력.png [입력2 출력2 ...] [크기]"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage


ISNET = "/tmp/rembg/isnet-anime.onnx"   # rembg 배포본(Apache-2.0), 애니풍 캐릭터 분리 모델
_sess = None


def matte_isnet(src):
    """애니풍 분리 모델로 배경을 지운다(복잡한 배경·테두리에 강함)."""
    global _sess
    import onnxruntime as ort
    if _sess is None:
        _sess = ort.InferenceSession(ISNET, providers=["CPUExecutionProvider"])
    im = Image.open(src).convert("RGB")
    x = np.asarray(im.resize((1024, 1024), Image.LANCZOS)).astype(np.float32) / 255.0
    x = (x - np.array([0.485, 0.456, 0.406], np.float32)) / 1.0
    x = x.transpose(2, 0, 1)[None]
    pred = _sess.run(None, {_sess.get_inputs()[0].name: x})[0][0, 0]
    pred = (pred - pred.min()) / max(pred.max() - pred.min(), 1e-6)
    a = np.asarray(Image.fromarray((pred * 255).astype(np.uint8)).resize(im.size, Image.LANCZOS)).astype(np.float32) / 255.0
    a = np.clip((a - 0.1) / 0.8, 0, 1)
    # 작은 떨어진 조각 제거
    lab, n = ndimage.label(a > 0.5)
    if n > 1:
        sizes = ndimage.sum(a > 0.5, lab, range(1, n + 1))
        keep = np.isin(lab, np.where(sizes > sizes.max() * 0.02)[0] + 1)
        keep = ndimage.binary_dilation(keep, iterations=3)
        a = a * keep
    rgb = np.asarray(im).astype(np.float32)
    return Image.fromarray(np.dstack([rgb, a * 255]).astype(np.uint8), "RGBA")


def matte(src, tol=16.0):
    """배경을 지운 RGBA(원래 크기 그대로)를 돌려준다."""
    import os
    if os.path.exists(ISNET) and os.environ.get("CUTOUT") != "simple":
        try:
            return matte_isnet(src)
        except ImportError:
            pass
    im = np.asarray(Image.open(src).convert("RGB")).astype(np.float32)
    h, w, _ = im.shape
    # 행마다 좌우 가장자리 색으로 배경 그라데이션 추정
    edge = np.concatenate([im[:, :12], im[:, -12:]], axis=1)
    bg = np.median(edge, axis=1)[:, None, :]
    d = np.sqrt(((im - bg) ** 2).sum(-1))
    # 바닥 그림자: 채도가 낮고 배경보다 약간 어두운 회색도 배경 후보
    sat = im.max(-1) - im.min(-1)
    lum = im.mean(-1) - bg.mean(-1)
    cand = (d < tol) | ((sat < 14) & (lum > -75) & (lum < 40))
    lab, _ = ndimage.label(cand)
    border = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    border = border[border > 0]
    bgmask = np.isin(lab, border)
    fg = ~bgmask
    fg = ndimage.binary_opening(fg, iterations=1)
    # 작은 조각 제거: 가장 큰 덩어리 + 그 근처 덩어리만
    lab2, n = ndimage.label(fg)
    if n > 1:
        sizes = ndimage.sum(fg, lab2, range(1, n + 1))
        keep = np.isin(lab2, np.where(sizes > sizes.max() * 0.01)[0] + 1)
        fg = keep
    fg = ndimage.binary_fill_holes(fg) & (fg | (d > tol * 0.6))
    # 부드러운 가장자리 + 배경색 번짐 제거
    a = ndimage.gaussian_filter(fg.astype(np.float32), 0.8)
    a = np.clip((a - 0.15) / 0.7, 0, 1)
    rgb = np.clip((im - bg * (1 - a[..., None])) / np.maximum(a[..., None], 0.35), 0, 255)
    rgb = np.where(a[..., None] > 0.98, im, rgb)
    return Image.fromarray(np.dstack([rgb, a * 255]).astype(np.uint8), "RGBA")


def cut(src, dst, size=512, tol=16.0):
    out = matte(src, tol)
    bb = out.getbbox()
    out = out.crop(bb)
    cw, ch = out.size
    s = int(max(cw, ch) * 1.04)
    c = Image.new("RGBA", (s, s))
    c.paste(out, ((s - cw) // 2, s - ch - int(s * 0.02)), out)
    c.resize((size, size), Image.LANCZOS).save(dst)
    print(dst, bb)


if __name__ == "__main__":
    args = sys.argv[1:]
    size = 512
    if len(args) % 2:
        size = int(args.pop())
    for s, d in zip(args[::2], args[1::2]):
        cut(s, d, size)
