using System;
using System.Collections.Generic;
using UnityEngine;

// Resources/Data 의 JSON을 읽어 한 곳에 모아 두는 데이터베이스.
public static class GameDB
{
    public static UnitData[] Units;
    public static RecipeData[] Recipes;
    public static MonsterGradeCCRule[] Grades;     // index 0 = 1등급
    public static WaveData[] Waves;                // index 0 = 1웨이브
    public static DifficultyConfig[] Difficulties; // index 0 = 1단계
    public static TradeGoodData[] Goods;
    public static GuildUpgradeData[] Upgrades;
    public static BalanceData Balance;

    static readonly Dictionary<string, UnitData> byId = new Dictionary<string, UnitData>();
    public const string AnyGeneral = "ANY_GENERAL";

    public static bool Loaded { get; private set; }

    public static void Load()
    {
        if (Loaded) return;
        Units = Read<UnitTable>("units").units;
        Recipes = Read<RecipeTable>("recipes").recipes;
        Grades = Read<GradeTable>("monster_grades").grades;
        Waves = Read<WaveTable>("waves").waves;
        Difficulties = Read<DifficultyTable>("difficulties").difficulties;
        Goods = Read<TradeTable>("trade_goods").goods;
        Upgrades = Read<GuildTable>("guild").upgrades;
        Balance = Read<BalanceData>("balance");

        byId.Clear();
        for (int i = 0; i < Units.Length; i++)
        {
            var u = Units[i];
            u.Index = i;
            u.Tier = Parse(u.tier, UnitTier.Mercenary);
            u.Attack = Parse(u.attackType, AttackType.Single);
            u.Target = Parse(u.targeting, Targeting.Front);
            u.Combo = Parse(u.combo, ComboTag.None);
            u.Tint = Hex(u.color);
            FixCC(u.cc);
            if (u.skill == null) u.skill = new SkillData();
            FixCC(u.skill.cc);
            byId[u.id] = u;
        }
        foreach (var g in Grades) g.Tint = Hex(g.color);
        foreach (var t in Goods) t.Tint = Hex(t.color);
        Loaded = true;
    }

    static void FixCC(CCEffect c)
    {
        if (c == null) return;
        c.Type = Parse(c.type, CCType.None);
    }

    static T Read<T>(string name)
    {
        var asset = Resources.Load<TextAsset>("Data/" + name);
        if (asset == null) throw new Exception("데이터 파일이 없습니다: Resources/Data/" + name + ".json");
        return JsonUtility.FromJson<T>(asset.text);
    }

    static TEnum Parse<TEnum>(string s, TEnum fallback) where TEnum : struct
    {
        if (!string.IsNullOrEmpty(s) && Enum.TryParse(s, true, out TEnum v)) return v;
        return fallback;
    }

    public static Color Hex(string hex)
    {
        if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c)) return c;
        return Color.gray;
    }

    // ---------- 조회 도우미 ----------
    public static UnitData Unit(string id) => byId.TryGetValue(id, out var u) ? u : null;

    public static List<UnitData> UnitsOfTier(UnitTier t, bool ownedOnly = false)
    {
        var list = new List<UnitData>();
        foreach (var u in Units) if (u.Tier == t && (!ownedOnly || Meta.Owns(u.id))) list.Add(u);
        return list;
    }

    public static readonly string[] TierNames = { "일반", "희귀", "에픽", "전설", "신화", "초월" };
    public static string TierName(UnitTier t) => TierNames[(int)t];

    public static MonsterGradeCCRule Grade(int grade) => Grades[Mathf.Clamp(grade, 1, Grades.Length) - 1];

    public static WaveData Wave(int wave) => Waves[Mathf.Clamp(wave, 1, Waves.Length) - 1];

    public static GuildUpgradeData Upgrade(string id)
    {
        foreach (var u in Upgrades) if (u.id == id) return u;
        return null;
    }

    public static RecipeData RecipeFor(string resultId)
    {
        foreach (var r in Recipes) if (r.result == resultId) return r;
        return null;
    }

    // CC 종류 → 계열
    public static CCClass ClassOf(CCType t)
    {
        switch (t)
        {
            case CCType.Slow:
            case CCType.Knockback: return CCClass.Light;
            case CCType.Root:
            case CCType.Stun: return CCClass.Medium;
            case CCType.Freeze:
            case CCType.AreaStun: return CCClass.Strong;
            case CCType.Seal: return CCClass.Special;
        }
        return CCClass.None;
    }

    public static string CCName(CCType t)
    {
        switch (t)
        {
            case CCType.Slow: return "둔화";
            case CCType.Knockback: return "넉백";
            case CCType.Root: return "포박";
            case CCType.Stun: return "기절";
            case CCType.Freeze: return "빙결";
            case CCType.AreaStun: return "광역 기절";
            case CCType.Seal: return "봉인";
        }
        return "";
    }

    public static string ClassName(CCClass c)
    {
        switch (c)
        {
            case CCClass.Light: return "경";
            case CCClass.Medium: return "중";
            case CCClass.Strong: return "강";
            case CCClass.Special: return "특수";
        }
        return "";
    }
}
