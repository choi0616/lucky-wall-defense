"""유닛 공격력 밸런스: 같은 등급이면 '실제 쓸모'가 비슷하도록 공식으로 공격력을 정한다.
근접(사거리 짧음)은 공격력·범위·스킬 위력으로 보상, 원거리는 사거리 대신 공격력이 낮다.
목표 초당 피해(단일 기준) = 등급 기준 x 사거리 배율 x 공격 방식 배율 x CC 배율 → attack = 목표 x 공격 간격
사용: python3 Tools/balance.py  (units.json을 고쳐 쓰고 표를 출력)"""
import json, os
P = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Data", "units.json")
TIER_DPS = {"Mercenary": 20, "General": 75, "Elite": 260, "Legendary": 1800, "Mythic": 3600, "Transcendent": 9000}
AWAKEN = 1.6          # 각성 장수(에픽 안의 상위)
MELEE_ICONS = {"spear", "katana", "claw", "twinblade", "halberd", "staff"}

def is_melee(u): return u["icon"] in MELEE_ICONS or u["range"] < 2.4

def range_mul(u):
    if is_melee(u): return 1.45                       # 근접: 공격력 크게
    return max(0.85, min(1.15, 1 + 0.25 * (3.8 - u["range"])))   # 원거리: 멀수록 약간 약하게

def type_mul(u, melee):
    t = u["attackType"]
    if t == "Splash": return (0.92 if melee else 0.82) - 0.08 * max(0, u["splash"] - 1.0)
    if t == "Chain": return max(0.55, 0.78 - 0.04 * (u["chain"] - 3))
    if t == "Line": return 0.82
    return 1.0

def cc_mul(u):
    c = u["cc"]; ch = c.get("chance", 0) if c["type"] != "None" else 0
    w = {"Slow": 0.35, "Knockback": 0.3, "Root": 0.5, "Stun": 0.7, "Freeze": 0.8, "AreaStun": 0.9, "Seal": 0.6}.get(c["type"], 0)
    return 1 - w * ch

def main():
    D = json.load(open(P)); rows = []
    for u in D["units"]:
        melee = is_melee(u)
        base = TIER_DPS[u["tier"]] * (AWAKEN if u.get("category") == "각성 장수" else 1)
        dps = base * range_mul(u) * type_mul(u, melee) * cc_mul(u)
        a = dps * u["interval"]
        u["attack"] = int(round(a)) if a < 1000 else int(round(a, -1))
        sk = u.get("skill")
        if melee and sk and sk.get("chance", 0) > 0 and not u.get("meleeBoosted"):
            sk["damageMul"] = round(sk["damageMul"] * 1.4, 1); sk["chance"] = round(min(0.3, sk["chance"] + 0.03), 2)
            u["meleeBoosted"] = True   # 근접 스킬 강화는 한 번만
        rows.append((u["tier"][:5], u["name"], "근접" if melee else "원거리", u["range"], u["attackType"], u["attack"], round(u["attack"] / u["interval"])))
    json.dump(D, open(P, "w"), ensure_ascii=False, indent=1)
    for r in rows: print(*r, sep="\t")

if __name__ == "__main__": main()
