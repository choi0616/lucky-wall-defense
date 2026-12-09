using System.Collections.Generic;
using UnityEngine;

// 유닛 소환·3합성·특수 조합·판매 규칙.
public class UnitManager
{
    readonly GridManager grid;
    public int SummonCount { get; private set; }

    public UnitManager(GridManager grid) { this.grid = grid; }

    public void Reset() { SummonCount = 0; }

    static BalanceData B => GameDB.Balance;
    static GameManager GM => GameManager.I;

    public int SummonCost => Mathf.Min(B.summonBaseCost + SummonCount * B.summonCostStep, B.summonCostMax);

    // 소환 시 1차 장수가 바로 나올 확률 (신용등급 반영)
    // 소환 등급 확률: 일반(용병) > 희귀(1차 장수) > 에픽(2차 장수). 신용등급이 오를수록 높은 등급 확률이 오른다
    public float HighSummonChance => B.highSummonBase + GM.Guild.CreditBonus;
    public float EliteSummonChance => B.eliteSummonBase + GM.Guild.CreditBonus * B.eliteCreditRatio;

    // ---------- 소환 ----------
    public string Summon()
    {
        if (grid.IsFull) return "인구수가 가득 찼어요 (객잔 증축으로 늘릴 수 있어요)";
        int cost = SummonCost;
        if (GM.Coins < cost) return "코인이 부족해요";
        float r = Random.value;
        var tier = r < EliteSummonChance ? UnitTier.Elite : r < EliteSummonChance + HighSummonChance ? UnitTier.General : UnitTier.Mercenary;
        bool high = tier != UnitTier.Mercenary;
        var pool = GameDB.UnitsOfTier(tier, true);
        var data = pool[Random.Range(0, pool.Count)];
        if (!grid.TryGetEmptyCell(out var cell, data.range)) return "빈 칸이 없어요";
        GM.Coins -= cost;
        SummonCount++;
        var u = Spawn(data, cell);
        if (high)
        {
            bool epic = tier == UnitTier.Elite;
            GM.FloatText(u.transform.position + Vector3.up * 0.6f, epic ? "초대박 소환!" : "대박 소환!", epic ? new Color(0.85f, 0.6f, 1f) : new Color(1f, 0.85f, 0.3f), epic ? 1.3f : 1f);
            Visuals.Burst(u.transform.position, 0.2f, epic ? 1.8f : 1.2f, epic ? new Color(0.8f, 0.55f, 1f, 0.85f) : new Color(1f, 0.85f, 0.3f, 0.8f), 0.4f);
        }
        return null;
    }

    // ---------- 신수석 뽑기 ----------
    // premium=false: 신수석 1개 → 희귀/에픽, premium=true: 신수석 3개 → 에픽/전설
    public string StonePull(bool premium, out Unit made)
    {
        made = null;
        int cost = premium ? B.stonePremiumCost : B.stonePullCost;
        if (GM.Stones < cost) return "신수석이 부족해요";
        if (grid.IsFull) return "인구수가 가득 찼어요";
        var rates = premium ? B.stonePremiumRates : B.stonePullRates;
        var lo = premium ? UnitTier.Elite : UnitTier.General;
        var tier = Random.value < rates[0] ? lo : lo + 1;
        var pool = GameDB.UnitsOfTier(tier, true);
        if (pool.Count == 0) { tier = lo; pool = GameDB.UnitsOfTier(tier, true); }
        if (pool.Count == 0) return "뽑을 수 있는 유닛이 없어요";
        var data = pool[Random.Range(0, pool.Count)];
        if (!grid.TryGetEmptyCell(out var cell, data.range)) return "빈 칸이 없어요";
        GM.Stones -= cost;
        GM.Quests.StonePulls++;
        made = Spawn(data, cell);
        bool big = tier == lo + 1;
        GM.FloatText(made.transform.position + Vector3.up * 0.6f, big ? "대박!" : data.name, big ? new Color(1f, 0.85f, 0.3f) : Color.white, big ? 1.3f : 1f);
        Visuals.Burst(made.transform.position, 0.2f, big ? 1.8f : 1.2f, new Color(0.5f, 1f, 0.85f, 0.85f), 0.4f);
        return null;
    }

    public Unit Spawn(UnitData data, Vector2Int cell)
    {
        var go = new GameObject(data.name);
        var u = go.AddComponent<Unit>();
        u.Init(data);
        GM.Quests.OnHire(data);
        grid.Place(u, cell);
        u.PopIn();
        return u;
    }

    public int CountOf(string id)
    {
        int n = 0;
        foreach (var u in grid.All()) if (u.data.id == id) n++;
        return n;
    }

    // ---------- 3합성 ----------
    // 용병 3기 → 무작위 1차 장수, 1차 장수 3기 → 무작위 2차·개조·각성 장수
    public static bool Mergeable(UnitData d) => d.Tier == UnitTier.Mercenary || d.Tier == UnitTier.General;

    public bool CanMerge(Unit u) => u != null && Mergeable(u.data) && CountOf(u.data.id) >= 3;

    public Unit Merge(Unit u)
    {
        if (!CanMerge(u)) return null;
        var mats = new List<Unit> { u };
        foreach (var o in grid.All())
        {
            if (mats.Count >= 3) break;
            if (o != u && o.data.id == u.data.id) mats.Add(o);
        }
        var cell = u.cell;
        foreach (var m in mats) Consume(m);

        var nextTier = u.data.Tier == UnitTier.Mercenary ? UnitTier.General : UnitTier.Elite;
        var pool = GameDB.UnitsOfTier(nextTier, true);
        var result = Spawn(pool[Random.Range(0, pool.Count)], cell);
        GM.Quests.Merges++;
        Visuals.Burst(result.transform.position, 0.3f, 1.5f, new Color(0.6f, 0.85f, 1f, 0.8f), 0.45f);
        GM.FloatText(result.transform.position + Vector3.up * 0.6f, result.data.name + "!", Color.white);
        return result;
    }

    // ---------- 판매 ----------
    public int SellPrice(Unit u)
    {
        switch (u.data.Tier)
        {
            case UnitTier.Mercenary: return Mathf.RoundToInt(B.summonBaseCost * B.sellRefund);
            case UnitTier.General: return 30;
            case UnitTier.Elite: return 80;
            case UnitTier.Legendary: return 200;
            case UnitTier.Mythic: return 300;
            default: return 500;
        }
    }

    public void Sell(Unit u)
    {
        GM.Coins += SellPrice(u);
        Consume(u);
    }

    void Consume(Unit u)
    {
        grid.Remove(u);
        Object.Destroy(u.gameObject);
    }

    // ---------- 특수 조합 (신수 / 사천왕 / 흉수 / 명왕) ----------
    // 재료가 다 있으면 쓸 유닛 목록을, 없으면 null. missing에는 모자란 재료 이름이 담긴다.
    public List<Unit> FindMaterials(RecipeData r, List<string> missing = null)
    {
        var used = new List<Unit>();
        bool ok = true;
        // 이름이 정해진 재료 먼저
        foreach (var id in r.materials)
        {
            if (id == GameDB.AnyGeneral) continue;
            var found = Pick(u => u.data.id == id, used);
            if (found == null) { ok = false; missing?.Add(GameDB.Unit(id)?.name ?? id); }
            else used.Add(found);
        }
        // "아무 1차 장수"는 남은 것 중에서
        foreach (var id in r.materials)
        {
            if (id != GameDB.AnyGeneral) continue;
            var found = Pick(u => u.data.Tier == UnitTier.General, used);
            if (found == null) { ok = false; missing?.Add("아무 1차 장수"); }
            else used.Add(found);
        }
        return ok ? used : null;
    }

    Unit Pick(System.Predicate<Unit> match, List<Unit> exclude)
    {
        foreach (var u in grid.All())
            if (!exclude.Contains(u) && match(u)) return u;
        return null;
    }

    // 결과 유닛을 보유하면(뽑기로 얻으면) 조합창에 보인다. 재료가 미보유면 그 재료는 빨간색으로 표시
    public static bool Available(RecipeData r) => Meta.Owns(r.result);

    public static bool CreditOk(RecipeData r) => GM.Guild.Level("credit") >= r.credit;
    public bool CanCombine(RecipeData r) => Available(r) && CreditOk(r) && GM.Stones >= r.stones && FindMaterials(r) != null;

    public Unit Combine(RecipeData r)
    {
        var mats = FindMaterials(r);
        if (mats == null || GM.Stones < r.stones || !CreditOk(r)) return null;
        GM.Stones -= r.stones;
        var cell = mats[0].cell;
        foreach (var m in mats) Consume(m);
        var result = Spawn(GameDB.Unit(r.result), cell);
        Visuals.Burst(result.transform.position, 0.3f, 3.2f, new Color(1f, 0.9f, 0.5f, 0.9f), 0.7f);
        Visuals.Burst(result.transform.position, 0.2f, 2.0f, new Color(1f, 1f, 1f, 0.9f), 0.35f);
        GM.Toast(result.data.category + " 강림! [" + result.data.name + "]");
        return result;
    }

    // 지금 조합 가능한 레시피 수 (버튼 알림용)
    public int ReadyRecipeCount()
    {
        int n = 0;
        foreach (var r in GameDB.Recipes) if (CanCombine(r)) n++;
        return n;
    }
}
