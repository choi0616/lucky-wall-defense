using System;
using System.Collections.Generic;
using UnityEngine;

// 게임 밖 성장(저장됨): 금전·옥, 보유 유닛, 유닛 레벨·조각, 상점 진열, 뽑기.
// 레벨: 공격력이 레벨마다 늘고, 5레벨마다 특수 능력(스킬 강화 / 영웅·전설·신화 스킬)을 얻는다.
public static partial class Meta
{
    [Serializable] public class UnitProg { public string id; public int level = 1; public int shards; }
    [Serializable] public class ShopSlot { public string id; public int shards; public int price; public bool sold; }
    [Serializable]
    class Save
    {
        public int gold, jade;
        public List<UnitProg> units = new List<UnitProg>();
        public string shopDay = "";
        public List<ShopSlot> shop = new List<ShopSlot>();
        public int pulls;
        // 뽑기 천장: 신화 이상이 안 나온 채 뽑은 횟수(100번째는 신화 이상 확정)
        public int unitPity, itemPity;
        // 소환권(일일 던전 보상)
        public int unitTickets, itemTickets;
        // 아이템: 보유 개수, 장착(유닛 id → 아이템 id)
        public List<ItemStack> items = new List<ItemStack>();
        public List<Equip> equips = new List<Equip>();
        // 일일 던전 입장 기록
        public string dungeonDay = "";
        public int[] dungeonUsed = new int[3];
        public bool gift3000;
    }
    [Serializable] public class ItemStack { public string id; public int count; }
    [Serializable] public class Equip { public string unit, item; }

    public const int MaxLevel = 30;
    public const int PullCost = 100, Pull10Cost = 900, RefreshCost = 50;
    const string Key = "meta_v1";
    static Save save;
    static readonly Dictionary<string, UnitProg> map = new Dictionary<string, UnitProg>();

    // 뽑기 확률(일반~초월)
    public static readonly float[] PullRate = { 0.48f, 0.30f, 0.15f, 0.055f, 0.013f, 0.002f };
    // 이미 가진 유닛이 나오면 주는 조각 수, 상점 조각 묶음 가격(10개)
    static readonly int[] DupShards = { 10, 8, 6, 5, 4, 3 };
    static readonly int[] ShopPrice = { 150, 300, 600, 1200, 2400, 4000 };

    public static int Gold => S.gold;
    public static int Jade => S.jade;

    static Save S { get { if (save == null) Load(); return save; } }

    static void Load()
    {
        string json = PlayerPrefs.GetString(Key, "");
        save = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Save>(json);
        if (save == null) save = new Save { gold = 3000, jade = 1000 };  // 처음 시작 선물(시험용 넉넉히)
        // 초반을 위해 옥 3000 추가 지급(기존 저장에도 한 번)
        if (!save.gift3000) { save.gift3000 = true; save.jade += 3000; }
        if (save.dungeonUsed == null || save.dungeonUsed.Length < 3) save.dungeonUsed = new int[3];
        map.Clear();
        foreach (var u in save.units) map[u.id] = u;
        // 기존(뽑기 아님) 유닛은 처음부터 보유
        foreach (var d in GameDB.Units)
            if (!d.gacha && !map.ContainsKey(d.id)) Add(d.id);
        Write();
    }

    static UnitProg Add(string id)
    {
        var p = new UnitProg { id = id };
        save.units.Add(p); map[id] = p;
        return p;
    }

    static void Write()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(save));
        PlayerPrefs.Save();
    }

    public static bool Owns(string id) { _ = S; return map.ContainsKey(id); }
    public static int Level(string id) { _ = S; return map.TryGetValue(id, out var p) ? p.level : 1; }
    public static int Shards(string id) { _ = S; return map.TryGetValue(id, out var p) ? p.shards : 0; }

    // ---------- 레벨 ----------
    public static float AttackMul(string id) => (1f + 0.06f * (Level(id) - 1)) * ItemAtkMul(id);
    public static int ShardsToLevel(int lv) => 3 + lv;              // lv → lv+1에 필요한 조각
    public static int GoldToLevel(int lv) => 60 * lv;
    public static bool CanLevelUp(string id)
    {
        int lv = Level(id);
        return Owns(id) && lv < MaxLevel && Shards(id) >= ShardsToLevel(lv) && Gold >= GoldToLevel(lv);
    }
    public static bool LevelUp(string id)
    {
        if (!CanLevelUp(id)) return false;
        var p = map[id];
        p.shards -= ShardsToLevel(p.level);
        save.gold -= GoldToLevel(p.level);
        p.level++;
        Write();
        return true;
    }

    // 여러 유닛을 한 번에: 낮은 레벨부터 한 단계씩 돌아가며 올려 금전을 고르게 쓴다. 올린 횟수를 돌려준다
    public static int LevelUpMany(ICollection<string> ids)
    {
        int n = 0;
        while (true)
        {
            string best = null;
            foreach (var id in ids)
                if (CanLevelUp(id) && (best == null || Level(id) < Level(best))) best = id;
            if (best == null) break;
            LevelUp(best);
            n++;
        }
        return n;
    }

    // ---------- 특수 능력 ----------
    public class Perk
    {
        public int level;
        public string grade;          // 강화 / 영웅 / 전설 / 신화
        public string name;
        public SkillData skill;       // 신규 스킬(강화는 null)
        public string desc;
    }

    static readonly Dictionary<string, List<Perk>> perkCache = new Dictionary<string, List<Perk>>();

    public static List<Perk> Perks(UnitData d)
    {
        if (perkCache.TryGetValue(d.id, out var list)) return list;
        list = new List<Perk>();
        var n = SkillNames(d.icon);
        list.Add(new Perk { level = 5, grade = "강화", name = "스킬 강화 I", desc = "모든 스킬 발동 확률 x1.2, 피해 x1.3" });
        list.Add(new Perk { level = 10, grade = "영웅", name = n[0], skill = MakeSkill(d, n[0], 0.12f, 3f, Mathf.Max(d.splash, 0f), 0f, CCType.Stun, 0.7f, 0.6f), desc = "" });
        list.Add(new Perk { level = 15, grade = "강화", name = "스킬 강화 II", desc = "모든 스킬 발동 확률 x1.2, 피해 x1.3" });
        list.Add(new Perk { level = 20, grade = "전설", name = n[1], skill = MakeSkill(d, n[1], 0.1f, 6f, 1.5f, 0.15f, CCType.Freeze, 1f, 0.5f), desc = "" });
        list.Add(new Perk { level = 25, grade = "강화", name = "스킬 강화 III", desc = "모든 스킬 발동 확률 x1.2, 피해 x1.3" });
        list.Add(new Perk { level = 30, grade = "신화", name = n[2], skill = MakeSkill(d, n[2], 0.08f, 12f, 2.2f, 0.3f, CCType.AreaStun, 1.2f, 0.6f), desc = "" });
        foreach (var p in list)
            if (p.skill != null)
                p.desc = "공격의 " + Mathf.RoundToInt(p.skill.chance * 100) + "% 확률 · 공격력 x" + p.skill.damageMul +
                         (p.skill.radius > 0 ? " 범위" : " 단일") + (p.skill.armorBreak > 0 ? " · 방깎 " + Mathf.RoundToInt(p.skill.armorBreak * 100) + "%" : "") +
                         " · " + CCName(p.skill.cc.Type) + " " + p.skill.cc.duration.ToString("0.#") + "초";
        perkCache[d.id] = list;
        return list;
    }

    static SkillData MakeSkill(UnitData d, string name, float chance, float mul, float radius, float ab, CCType cc, float dur, float ccChance)
    {
        // 근접 유닛은 사거리가 짧은 대신 스킬이 더 세고 범위가 넓다
        if (Unit.IsMelee(d)) { mul *= 1.4f; chance += 0.02f; radius = Mathf.Max(radius, 1.0f) * 1.2f; }
        return new SkillData
        {
            name = name, chance = chance, damageMul = mul, radius = radius, armorBreak = ab,
            cc = new CCEffect { type = cc.ToString(), Type = cc, chance = ccChance, duration = dur }
        };
    }

    public static string CCName(CCType t)
    {
        switch (t)
        {
            case CCType.Slow: return "둔화"; case CCType.Knockback: return "넉백"; case CCType.Root: return "포박";
            case CCType.Stun: return "기절"; case CCType.Freeze: return "빙결"; case CCType.AreaStun: return "광역 기절";
            case CCType.Seal: return "봉인";
        }
        return "";
    }

    static string[] SkillNames(string icon)
    {
        switch (icon)
        {
            case "spear": return new[] { "섬광 찌르기", "연환 창격", "천룡 관통창" };
            case "bow": return new[] { "연사", "화살비", "천궁 일섬" };
            case "katana": return new[] { "발도 일섬", "질풍 연참", "명경지수 참" };
            case "musket": return new[] { "저격", "일제 사격", "천둥 포화" };
            case "cannon": case "turtle": case "firecart": case "ship": return new[] { "집중 포격", "화염 포탄", "천지개벽 포" };
            case "claw": case "beast": case "dragon": return new[] { "맹수 할퀴기", "맹수 포효", "신수 강림" };
            case "thunder": return new[] { "낙뢰", "뇌신 강림", "천벌 뇌격" };
            case "wing": return new[] { "불꽃 깃", "화염 폭풍", "불사조 비상" };
            case "guardian": case "wrath": return new[] { "수호 일격", "천왕 법력", "대법륜" };
            case "halberd": case "twinblade": case "flag": case "staff": return new[] { "회전 베기", "진격 돌파", "패왕 일격" };
        }
        return new[] { "부적 폭발", "오행 술진", "천라지망" };
    }

    public static int EnhanceCount(string id)
    {
        int lv = Level(id);
        return (lv >= 5 ? 1 : 0) + (lv >= 15 ? 1 : 0) + (lv >= 25 ? 1 : 0);
    }
    public static float SkillChanceMul(string id) => Mathf.Pow(1.2f, EnhanceCount(id)) * ItemSkillMul(id);
    public static float SkillDamageMul(string id) => Mathf.Pow(1.3f, EnhanceCount(id));

    // 게임에 들고 들어가는 스킬 목록: 기본 스킬 + 레벨로 얻은 신규 스킬
    public static List<(SkillData skill, string grade)> ActiveSkills(UnitData d)
    {
        var res = new List<(SkillData, string)>();
        if (d.skill != null && d.skill.chance > 0f) res.Add((d.skill, ""));
        int lv = Level(d.id);
        foreach (var p in Perks(d)) if (p.skill != null && lv >= p.level) res.Add((p.skill, p.grade));
        var it = Equipped(d.id);
        if (it != null && it.skillData != null) res.Add((it.skillData, "전용"));
        return res;
    }

    // ---------- 보상 ----------
    public static (int gold, int jade) RunReward(int wave, int difficulty, bool won)
    {
        float k = 1f + 0.3f * (difficulty - 1);
        int g = Mathf.RoundToInt(wave * 20 * k) + (won ? 1000 : 0);
        int j = Mathf.RoundToInt((wave / 5) * 15 * k) + (won ? 300 : 0);
        return (g, j);
    }
    public static void Grant(int gold, int jade) { S.gold += gold; S.jade += jade; Write(); }

    // ---------- 뽑기 ----------
    public class PullResult { public UnitData unit; public bool isNew; public int shards; }

    public static List<PullResult> Pull(int count, bool useTicket = false)
    {
        int cost = count >= 10 ? Pull10Cost : PullCost * count;
        if (useTicket) { if (S.unitTickets < count) return null; S.unitTickets -= count; }
        else { if (Jade < cost) return null; S.jade -= cost; }
        var res = new List<PullResult>();
        for (int i = 0; i < count; i++)
        {
            int tier = RollTier(PullRate, ref save.unitPity);
            var pool = GameDB.UnitsOfTier((UnitTier)tier);
            // 아직 없는 신규 유닛이 조금 더 잘 나오게
            var fresh = pool.FindAll(u => !Owns(u.id));
            var d = fresh.Count > 0 && UnityEngine.Random.value < 0.5f ? fresh[UnityEngine.Random.Range(0, fresh.Count)] : pool[UnityEngine.Random.Range(0, pool.Count)];
            var pr = new PullResult { unit = d };
            if (!Owns(d.id)) { Add(d.id); pr.isNew = true; }
            else { pr.shards = DupShards[tier]; map[d.id].shards += pr.shards; }
            res.Add(pr);
        }
        save.pulls += count;
        Write();
        return res;
    }

    // ---------- 상점(하루 한 번 진열이 바뀜, 옥으로 새로고침) ----------
    public static List<ShopSlot> Shop
    {
        get
        {
            string day = DateTime.Now.ToString("yyyyMMdd");
            if (S.shopDay != day || S.shop.Count == 0) { S.shopDay = day; Restock(); }
            return S.shop;
        }
    }

    static void Restock()
    {
        save.shop.Clear();
        var owned = new List<UnitData>();
        foreach (var d in GameDB.Units) if (Owns(d.id)) owned.Add(d);
        for (int i = 0; i < 6 && owned.Count > 0; i++)
        {
            // 낮은 등급이 더 자주 진열
            UnitData d = null;
            for (int tries = 0; tries < 6; tries++)
            {
                var c = owned[UnityEngine.Random.Range(0, owned.Count)];
                if (d == null || (int)c.Tier < (int)d.Tier) d = c;
                if (UnityEngine.Random.value < 0.5f) break;
            }
            owned.Remove(d);   // 같은 유닛이 두 칸에 나오지 않게
            save.shop.Add(new ShopSlot { id = d.id, shards = 10, price = ShopPrice[(int)d.Tier] });
        }
        Write();
    }

    public static bool Refresh()
    {
        if (Jade < RefreshCost) return false;
        S.jade -= RefreshCost;
        Restock();
        return true;
    }

    public static bool Buy(ShopSlot s)
    {
        if (s.sold || Gold < s.price || !Owns(s.id)) return false;
        S.gold -= s.price;
        map[s.id].shards += s.shards;
        s.sold = true;
        Write();
        return true;
    }
}
