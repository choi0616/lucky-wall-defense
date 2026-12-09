# 80웨이브 데이터(Assets/Resources/Data/waves.json)를 만드는 스크립트.
# 수치를 바꾸고 싶으면 아래 숫자를 고치고 `python3 Tools/gen_waves.py` 를 실행하면 된다.
# 1웨이브 체력 100 기준, 20웨이브까지는 직선으로, 그 뒤로는 지수 곡선으로 오른다.
import json, os

BOSSES = {
    10: ("흑풍채 산적왕", 6, 60),
    20: ("바다의 왜구 대두목", 7, 65),
    30: ("만년설 설인 장군", 8, 70),
    40: ("구미호 여왕", 9, 75),
    50: ("요괴왕 두억시니", 10, 80),
    60: ("흑룡 대장군", 10, 85),
    70: ("저승 염라사자", 10, 90),
    80: ("천마 대왕", 10, 120),
}

def normal_hp(w):
    if w <= 20:
        return 100 * (1 + 0.30 * (w - 1))
    if w <= 50:
        return normal_hp(20) * (1.095 ** (w - 20))
    return normal_hp(50) * (1.07 ** (w - 50))    # 50웨이브 뒤로는 완만하게

waves = []
for w in range(1, 81):
    d = dict(wave=w, count=int(round(18 + w * 0.5)), hp=round(normal_hp(w)), speed=round(1.35 + 0.012 * w, 3),
             grade=min(8, 1 + (w - 1) // 6), spawnTime=16.0, duration=24.0, clearReward=15 + w,
             boss=False, bossName="", bossHp=0, bossGrade=0, bossTime=0, bossStones=0)
    if w in BOSSES:
        name, grade, t = BOSSES[w]
        d.update(boss=True, count=0, bossName=name, bossGrade=grade, bossTime=t,
                 bossHp=round(normal_hp(w) * (80 if w == 80 else 45)), bossStones=3, speed=round(d["speed"] * 0.7, 3))
    waves.append(d)

path = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Data", "waves.json")
with open(path, "w", encoding="utf-8") as f:
    json.dump({"waves": waves}, f, ensure_ascii=False, indent=1)
print("wrote", path)
