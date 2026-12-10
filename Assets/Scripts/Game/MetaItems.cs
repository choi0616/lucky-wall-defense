using System;
using System.Collections.Generic;
using UnityEngine;

// 아이템(등급별 공용 + 전설 이상 유닛의 전용 아이템), 뽑기 천장, 소환권, 일일 던전
public static partial class Meta
{
    // ---------- 뽑기 천장 ----------
    public const int PityLimit = 100;
    public static int UnitPity => S.unitPity;
    public static int ItemPity => S.itemPity;
    public static int UnitTickets => S.unitTickets;
    public static int ItemTickets => S.itemTickets;

    // 확률표로 등급을 뽑는다. 신화 이상 없이 99번 뽑았으면 100번째는 신화 이상 확정
    static int RollTier(float[] rates, ref int pity)
    {
        int tier;
        if (pity >= PityLimit - 1)
            tier = UnityEngine.Random.value < rates[5] / (rates[4] + rates[5]) ? 5 : 4;
        else
        {
            float r = UnityEngine.Random.value, acc = 0f;
            tier = 0;
            for (int t = 0; t < rates.Length; t++) { acc += rates[t]; tier = t; if (r <= acc) break; }
        }
        pity = tier >= 4 ? 0 : pity + 1;
        return tier;
    }

    // ---------- 아이템 ----------
    public class ItemData
    {
        public string id, name, slot;   // slot: 무기 / 신발 / 장신구 / 전용
        public int tier;
        public float atk, spd, skill;   // 공격력 +%, 공격 속도 +%, 스킬 발동 확률 +%
        public string owner;            // 전용 아이템이면 주인 유닛 id
        public SkillData skillData;     // 전용 스킬
        public string Desc
        {
            get
            {
                var parts = new List<string>();
                if (atk > 0) parts.Add("공격력 +" + Mathf.RoundToInt(atk * 100) + "%");
                if (spd > 0) parts.Add("공속 +" + Mathf.RoundToInt(spd * 100) + "%");
                if (skill > 0) parts.Add("스킬 확률 +" + Mathf.RoundToInt(skill * 100) + "%");
                return string.Join(" · ", parts);
            }
        }
        public string SkillDesc => skillData == null ? "" :
            "[전용 스킬] " + skillData.name + " · 공격의 " + Mathf.RoundToInt(skillData.chance * 100) + "% 확률, 공격력 x" + skillData.damageMul.ToString("0.#") +
            " 범위 · 방깎 " + Mathf.RoundToInt(skillData.armorBreak * 100) + "% · " + CCName(skillData.cc.Type) + " " + skillData.cc.duration.ToString("0.#") + "초";
    }

    public static readonly float[] ItemPullRate = { 0.45f, 0.30f, 0.17f, 0.06f, 0.017f, 0.003f };
    public const int ItemPullCost = 100, ItemPull10Cost = 900;

    static readonly float[] AtkByTier = { 0.08f, 0.15f, 0.25f, 0.40f, 0.60f, 0.90f };
    static readonly float[] SpdByTier = { 0.05f, 0.09f, 0.14f, 0.20f, 0.27f, 0.35f };
    static readonly float[] SklByTier = { 0.10f, 0.18f, 0.28f, 0.40f, 0.55f, 0.75f };
    static readonly string[,] CommonNames =
    {
        { "무쇠 칼날", "짚신", "무명 부적" },
        { "강철 환도", "사슴가죽 장화", "청동 방울" },
        { "명장의 장검", "비단 전포 신", "옥 노리개" },
        { "칠성검", "풍운 장화", "여의 구슬" },
        { "천하명검", "축지 신발", "천부인" },
        { "태극 신검", "비천 날개신", "혼원 보주" },
    };
    static readonly Dictionary<string, string> ExclusiveNames = new Dictionary<string, string>
    {
        { "qinglong", "청룡 여의주" }, { "zhuque", "주작의 불깃" }, { "hundun", "혼돈의 눈" }, { "taotie", "도철의 송곳니" },
        { "baekho", "백호의 발톱" }, { "hyeonmu", "현무 등껍질" }, { "gungi", "궁기의 날개" },
        { "jiguk", "지국천왕 비파" }, { "damun", "다문천왕 보탑" }, { "hangsamse", "항삼세 금강저" }, { "budong", "부동명왕 항마검" },
        { "jeungjang", "증장천왕 보검" }, { "gwangmok", "광목천왕 견삭" },
        { "a_jiguk", "각성 지국 천음비파" }, { "a_damun", "각성 다문 천보탑" }, { "a_jeungjang", "각성 증장 파사검" }, { "a_gwangmok", "각성 광목 천라견삭" },
    };
    static readonly Dictionary<string, string> ExclusiveSkills = new Dictionary<string, string>
    {
        { "qinglong", "창룡 승천" }, { "zhuque", "주작 염화" }, { "hundun", "혼돈 붕괴" }, { "taotie", "탐식" },
        { "baekho", "백호 질풍" }, { "hyeonmu", "현무 진격" }, { "gungi", "궁기 폭풍" },
        { "jiguk", "천음 진동" }, { "damun", "보탑 낙하" }, { "hangsamse", "금강 항마" }, { "budong", "부동 항마참" },
        { "jeungjang", "증장 일섬" }, { "gwangmok", "천라 포박" },
        { "a_jiguk", "천음 멸진" }, { "a_damun", "천보 강림" }, { "a_jeungjang", "파사 현정" }, { "a_gwangmok", "천라지망" },
    };

    static List<ItemData> items;
    static Dictionary<string, ItemData> itemMap;

    public static List<ItemData> Items { get { if (items == null) BuildItems(); return items; } }
    public static ItemData Item(string id) { if (items == null) BuildItems(); return id != null && itemMap.TryGetValue(id, out var it) ? it : null; }

    static void BuildItems()
    {
        items = new List<ItemData>();
        itemMap = new Dictionary<string, ItemData>();
        string[] slots = { "무기", "신발", "장신구" };
        for (int t = 0; t < 6; t++)
            for (int s = 0; s < 3; s++)
                items.Add(new ItemData
                {
                    id = "it_" + t + "_" + s, name = CommonNames[t, s], slot = slots[s], tier = t,
                    atk = s == 0 ? AtkByTier[t] : 0f, spd = s == 1 ? SpdByTier[t] : 0f, skill = s == 2 ? SklByTier[t] : 0f,
                });
        // 전용 아이템: 전설 이상 유닛마다 하나. 같은 등급 공용보다 훨씬 강하고 전용 스킬이 붙는다
        foreach (var d in GameDB.Units)
        {
            int t = (int)d.Tier;
            if (t < 3) continue;
            string nm = ExclusiveNames.TryGetValue(d.id, out var n) ? n : d.name + "의 신물";
            string sk = ExclusiveSkills.TryGetValue(d.id, out var k) ? k : d.name + " 비기";
            float mul = t == 3 ? 10f : t == 4 ? 16f : 24f;
            items.Add(new ItemData
            {
                id = "ex_" + d.id, name = nm, slot = "전용", tier = t, owner = d.id,
                atk = AtkByTier[t] * 1.5f, spd = SpdByTier[t] * 0.6f, skill = SklByTier[t] * 0.6f,
                skillData = MakeSkill(d, sk, 0.12f, mul, 2.2f, 0.25f, CCType.AreaStun, 1.3f, 0.6f),
            });
        }
        foreach (var it in items) itemMap[it.id] = it;
    }

    public static int ItemCount(string id) { foreach (var c in S.items) if (c.id == id) return c.count; return 0; }
    static void AddItem(string id)
    {
        foreach (var c in S.items) if (c.id == id) { c.count++; return; }
        S.items.Add(new ItemStack { id = id, count = 1 });
    }
    public static int EquippedCount(string itemId) { int n = 0; foreach (var e in S.equips) if (e.item == itemId) n++; return n; }
    public static int FreeCount(string itemId) => ItemCount(itemId) - EquippedCount(itemId);

    public static ItemData Equipped(string unitId)
    {
        foreach (var e in S.equips) if (e.unit == unitId) return Item(e.item);
        return null;
    }

    public static bool CanEquip(UnitData d, ItemData it) => it.owner == null || it.owner == d.id;

    // 이 유닛이 낄 수 있는 보유 아이템(남은 개수가 있는 것)
    public static List<ItemData> EquippableFor(UnitData d)
    {
        var res = new List<ItemData>();
        foreach (var it in Items) if (CanEquip(d, it) && FreeCount(it.id) > 0) res.Add(it);
        res.Sort((a, b) => b.tier != a.tier ? b.tier.CompareTo(a.tier) : (b.owner != null).CompareTo(a.owner != null));
        return res;
    }

    public static void EquipItem(string unitId, string itemId)
    {
        S.equips.RemoveAll(e => e.unit == unitId);
        if (itemId != null) S.equips.Add(new Equip { unit = unitId, item = itemId });
        Write();
    }

    public static float ItemAtkMul(string unitId) { var it = Equipped(unitId); return it == null ? 1f : 1f + it.atk; }
    public static float ItemSpdMul(string unitId) { var it = Equipped(unitId); return it == null ? 1f : 1f + it.spd; }
    public static float ItemSkillMul(string unitId) { var it = Equipped(unitId); return it == null ? 1f : 1f + it.skill; }

    public class ItemPullResult { public ItemData item; public bool isNew; }

    public static List<ItemPullResult> PullItems(int count, bool useTicket = false)
    {
        int cost = count >= 10 ? ItemPull10Cost : ItemPullCost * count;
        if (useTicket) { if (S.itemTickets < count) return null; S.itemTickets -= count; }
        else { if (Jade < cost) return null; S.jade -= cost; }
        var res = new List<ItemPullResult>();
        for (int i = 0; i < count; i++)
        {
            int tier = RollTier(ItemPullRate, ref save.itemPity);
            var pool = Items.FindAll(it => it.tier == tier);
            // 전설 이상은 절반 확률로 전용 아이템
            if (tier >= 3)
            {
                bool ex = UnityEngine.Random.value < 0.5f;
                var sub = pool.FindAll(it => (it.owner != null) == ex);
                if (sub.Count > 0) pool = sub;
            }
            var pick = pool[UnityEngine.Random.Range(0, pool.Count)];
            res.Add(new ItemPullResult { item = pick, isNew = ItemCount(pick.id) == 0 });
            AddItem(pick.id);
        }
        Write();
        return res;
    }

    // ---------- 일일 던전 ----------
    // 던전 4종 x 난이도 5단계. 30웨이브(10·20·30웨이브 보스). 난이도가 높을수록 보상이 커지고, 난이도마다 처음 돌파하면 추가 보상
    public const int DungeonCount = 4, DungeonWaves = 30, DungeonEntries = 2, DungeonLevels = 5;
    public static readonly string[] DungeonNames = { "도깨비 시장", "고분 보물창고", "옥광산", "금광" };
    public static readonly string[] DungeonDescs = { "용병 소환권을 얻어요", "아이템 소환권을 얻어요", "옥을 많이 얻어요", "금전을 많이 얻어요" };
    public static readonly float[] DungeonRewardMul = { 1f, 1.5f, 2.2f, 3f, 4f };

    public class DungeonPrize { public int tickets, jade, gold; public bool first; }

    static void DungeonDayCheck()
    {
        string day = DateTime.Now.ToString("yyyyMMdd");
        if (S.dungeonUsed == null || S.dungeonUsed.Length < DungeonCount) S.dungeonUsed = new int[DungeonCount];
        if (S.dungeonBest == null || S.dungeonBest.Length < DungeonCount)
        {
            var nb = new int[DungeonCount];
            if (S.dungeonBest != null) Array.Copy(S.dungeonBest, nb, S.dungeonBest.Length);
            S.dungeonBest = nb;
        }
        if (S.dungeonDay != day) { S.dungeonDay = day; S.dungeonUsed = new int[DungeonCount]; Write(); }
    }
    public static int DungeonLeft(int type) { DungeonDayCheck(); return DungeonEntries - S.dungeonUsed[type]; }
    // 돌파한 가장 높은 난이도(0 = 아직 없음). 다음 난이도는 바로 아래 난이도를 돌파해야 열림
    public static int DungeonBest(int type) { DungeonDayCheck(); return S.dungeonBest[type]; }
    public static bool DungeonUnlocked(int type, int level) => level <= DungeonBest(type) + 1;

    public static bool UseDungeonEntry(int type)
    {
        if (DungeonLeft(type) <= 0) return false;
        S.dungeonUsed[type]++;
        Write();
        return true;
    }

    // 버틴 웨이브 수 x 난이도 배율. 끝까지 버티면 추가 보상
    public static DungeonPrize DungeonReward(int type, int level, int cleared, bool won)
    {
        cleared = Mathf.Clamp(cleared, 0, DungeonWaves);
        float k = DungeonRewardMul[Mathf.Clamp(level - 1, 0, DungeonLevels - 1)];
        var p = new DungeonPrize();
        switch (type)
        {
            case 0: case 1: p.tickets = Mathf.RoundToInt((cleared / 5 + (won ? 4 : 0)) * k); p.jade = Mathf.RoundToInt(cleared * 3 * k); break;
            case 2: p.jade = Mathf.RoundToInt((cleared * 20 + (won ? 300 : 0)) * k); break;
            default: p.gold = Mathf.RoundToInt((cleared * 100 + (won ? 1500 : 0)) * k); break;
        }
        return p;
    }

    // 난이도별 최초 돌파 추가 보상
    public static DungeonPrize DungeonFirstBonus(int type, int level)
    {
        var p = new DungeonPrize { first = true, jade = 200 * level, gold = 1000 * level };
        if (type <= 1) p.tickets = 2 * level;
        return p;
    }

    public static string DungeonRewardText(int type, DungeonPrize p)
    {
        var parts = new List<string>();
        if (p.tickets > 0) parts.Add((type == 0 ? "용병 소환권 " : "아이템 소환권 ") + p.tickets + "장");
        if (p.jade > 0) parts.Add("옥 " + p.jade);
        if (p.gold > 0) parts.Add("금전 " + p.gold);
        return parts.Count == 0 ? "없음" : string.Join(" · ", parts);
    }

    // 보상 지급. 이기면 최초 돌파 여부를 확인해 추가 보상까지 더해서 돌려준다
    public static DungeonPrize GrantDungeon(int type, int level, int cleared, bool won)
    {
        DungeonDayCheck();
        var p = DungeonReward(type, level, cleared, won);
        if (won && level > S.dungeonBest[type])
        {
            var f = DungeonFirstBonus(type, level);
            p.tickets += f.tickets; p.jade += f.jade; p.gold += f.gold; p.first = true;
            S.dungeonBest[type] = level;
        }
        if (type == 0) S.unitTickets += p.tickets;
        else if (type == 1) S.itemTickets += p.tickets;
        S.jade += p.jade;
        S.gold += p.gold;
        Write();
        return p;
    }

    // ---------- 자동 장착 ----------
    // 높은 등급 유닛부터: 전용 아이템이 있으면 그것, 없으면 남은 공용 아이템 중 등급이 가장 높은 것
    public static int AutoEquip()
    {
        S.equips.Clear();
        var units = new List<UnitData>();
        foreach (var d in GameDB.Units) if (Owns(d.id)) units.Add(d);
        units.Sort((a, b) => a.Tier != b.Tier ? b.Tier.CompareTo(a.Tier) : Level(b.id).CompareTo(Level(a.id)));
        int n = 0;
        foreach (var d in units)
        {
            ItemData best = null;
            var ex = Item("ex_" + d.id);
            if (ex != null && FreeCount(ex.id) > 0) best = ex;
            else
                foreach (var it in Items)
                {
                    if (it.owner != null || FreeCount(it.id) <= 0) continue;
                    if (best == null || it.tier > best.tier || (it.tier == best.tier && it.atk > best.atk)) best = it;
                }
            if (best != null) { S.equips.Add(new Equip { unit = d.id, item = best.id }); n++; }
        }
        Write();
        return n;
    }
}
