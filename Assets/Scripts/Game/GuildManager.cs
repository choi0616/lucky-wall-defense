using System.Collections.Generic;
using UnityEngine;

// 상단(본거지) 업그레이드: 용병·장수·신화 훈련, 신용등급, 객잔 증축.
public class GuildManager
{
    readonly Dictionary<string, int> levels = new Dictionary<string, int>();

    public void Reset() { levels.Clear(); }

    public int Level(string id) => levels.TryGetValue(id, out var v) ? v : 0;

    public int Cost(GuildUpgradeData u) => u.baseCost + u.costStep * Level(u.id);

    public bool IsMax(GuildUpgradeData u) => Level(u.id) >= u.maxLevel || (u.id == "inn" && Capacity >= GridManager.TotalCells);

    public string TryUpgrade(GuildUpgradeData u)
    {
        if (IsMax(u)) return "이미 최고 단계예요";
        int cost = Cost(u);
        var gm = GameManager.I;
        if (gm.Coins < cost) return "코인이 부족해요";
        gm.Coins -= cost;
        levels[u.id] = Level(u.id) + 1;
        if (u.id == "inn") gm.Grid.Capacity = Capacity;
        return null;
    }

    float Value(string id)
    {
        var u = GameDB.Upgrade(id);
        return u == null ? 0f : u.valuePerLevel * Level(id);
    }

    // 단계별 공격력 배율 (용병 훈련 / 장수 훈련 / 신화 수련)
    public float DamageMul(UnitTier t)
    {
        switch (t)
        {
            case UnitTier.Mercenary: return 1f + Value("train_merc");
            case UnitTier.General:
            case UnitTier.Elite: return 1f + Value("train_general");
            default: return 1f + Value("train_mythic");
        }
    }

    public float CreditBonus => Value("credit");

    public int Capacity => Mathf.Min(GridManager.TotalCells, GameDB.Balance.basePopulation + Mathf.RoundToInt(Value("inn")));
}
