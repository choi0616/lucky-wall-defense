"""배경 제거 후 남은 납작한 배경 조각(그림 왼쪽 가장자리에서 이어진 비슷한 색 영역)을 지운다.
사용: python deblob.py 그림.png [허용차=18]"""
import sys
from collections import deque
import numpy as np
from PIL import Image

def deblob(path, tol=18, side="left"):
    im = Image.open(path).convert("RGBA"); a = np.asarray(im).astype(int).copy()
    al = a[..., 3] > 0; H, W = al.shape
    ys, xs = np.nonzero(al)
    x0 = xs.min() if side == "left" else xs.max()
    seen = np.zeros_like(al); q = deque()
    for y in ys[xs == x0]:
        c = a[y, x0, :3]
        if c.max() - c.min() < 60 and 30 < c.mean() < 200:  # 회색빛 배경색만 씨앗으로
            q.append((y, x0)); seen[y, x0] = True
    ref = np.median(np.array([a[y, x, :3] for y, x in q]), axis=0) if q else None
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < H and 0 <= nx < W and al[ny, nx] and not seen[ny, nx]:
                if np.abs(a[ny, nx, :3] - a[y, x, :3]).max() < tol and np.abs(a[ny, nx, :3] - ref).max() < tol * 2:
                    seen[ny, nx] = True; q.append((ny, nx))
    a[seen] = 0
    Image.fromarray(a.astype(np.uint8)).save(path)
    print(path, "removed", int(seen.sum()))

if __name__ == "__main__":
    deblob(sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 18)
