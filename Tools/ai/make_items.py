"""생성한 아이템 그림(gen_items.py 결과)의 배경을 지우고 가운데 맞춘 256px 아이콘으로 저장.
사용: /tmp/sd/bin/python Tools/ai/make_items.py /tmp/items"""
import sys, os, glob
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
import cutout

src = sys.argv[1]
dst = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art")
for f in sorted(glob.glob(src + "/*.png")):
    name = os.path.basename(f)[:-4]
    if not (name.startswith("it_") or name.startswith("ex_")): continue
    out = cutout.matte_isnet(f)
    import numpy as np
    a = np.asarray(out)[..., 3]
    # 애니 분리 모델이 놓치는 그림(원판·빛나는 물체)은 흰 배경 지우기 방식으로
    if (a > 128).mean() < 0.04:
        os.environ["CUTOUT"] = "simple"
        out = cutout.matte(f, 18.0)
        os.environ.pop("CUTOUT")
        print("  simple matte:", name)
    bb = out.getbbox()
    out = out.crop(bb)
    w, h = out.size
    s = int(max(w, h) * 1.08)
    c = Image.new("RGBA", (s, s))
    c.paste(out, ((s - w) // 2, (s - h) // 2), out)
    c.resize((256, 256), Image.LANCZOS).save(os.path.join(dst, "item_" + name + ".png"))
    print(name, bb)
