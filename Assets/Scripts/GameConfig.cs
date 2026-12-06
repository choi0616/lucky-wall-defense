using UnityEngine;

// 게임 밸런스 수치를 모아둔 곳. 테스트 피드백을 받으면 주로 이 파일을 고친다.
public enum UnitKind { Archer, Axe, Fire, Ice, Lightning, Sniper, Merchant, Drummer }

public struct UnitDef
{
    public string name;
    public string letter;     // 칸 위에 표시할 글자
    public Color color;
    public float damage;      // 1등급(일반) 기준 피해
    public float cooldown;    // 공격 간격(초)
    public float range;       // 사거리(월드 단위)
    public bool physical;     // 물리(true) / 마법(false)
    public string desc;       // 정보창 설명
}

public static class GameConfig
{
    // 유닛 정의: UnitKind 순서와 같아야 한다.
    public static readonly UnitDef[] Units =
    {
        new UnitDef { name = "궁수",     letter = "궁", color = new Color(0.30f, 0.75f, 0.30f), damage = 6f,  cooldown = 0.55f, range = 4.5f, physical = true , desc = "빠르게 화살을 쏴서 가장 앞선 적 하나를 공격해요." },
        new UnitDef { name = "도끼병",   letter = "도", color = new Color(0.65f, 0.45f, 0.25f), damage = 7f,  cooldown = 0.9f,  range = 2.6f, physical = true , desc = "도끼를 휘둘러 주변의 모든 적에게 피해를 줘요. 사거리가 짧아요." },
        new UnitDef { name = "불 마법사", letter = "불", color = new Color(0.95f, 0.40f, 0.15f), damage = 5f,  cooldown = 0.8f,  range = 4.0f, physical = false, desc = "불덩이를 던져 피해를 주고, 3초 동안 불타게 만들어요(초당 피해의 50%)." },
        new UnitDef { name = "얼음 마법사", letter = "얼", color = new Color(0.40f, 0.80f, 1.00f), damage = 3f,  cooldown = 0.8f,  range = 4.0f, physical = false, desc = "얼음 구슬로 피해를 주고 1.5초 동안 이동속도를 늦춰요(35%, 등급마다 +5%)." },
        new UnitDef { name = "번개 정령", letter = "번", color = new Color(1.00f, 0.90f, 0.20f), damage = 4f,  cooldown = 1.0f,  range = 4.0f, physical = false, desc = "번개가 적 사이를 튀며 여러 마리를 맞혀요(3마리, 등급마다 +1)." },
        new UnitDef { name = "저격수",   letter = "저", color = new Color(0.55f, 0.55f, 0.60f), damage = 30f, cooldown = 2.2f,  range = 7.0f, physical = true , desc = "느리지만 사거리가 아주 길고, 체력이 가장 많은 적(보스)을 노려요." },
        new UnitDef { name = "상인",     letter = "상", color = new Color(1.00f, 0.80f, 0.45f), damage = 0f,  cooldown = 5.0f,  range = 0f,   physical = true , desc = "공격은 못 하지만 5초마다 코인을 벌어요(등급이 오를수록 많이)." },
        new UnitDef { name = "드러머",   letter = "드", color = new Color(0.80f, 0.40f, 0.85f), damage = 0f,  cooldown = 1.0f,  range = 1.5f, physical = true , desc = "공격은 못 하지만 주변 8칸 유닛의 피해를 올려줘요(+15%, 등급마다 +10%)." },
    };

    public static readonly string[] GradeNames = { "일반", "희귀", "영웅", "전설" };
    public static readonly Color[] GradeColors =
    {
        new Color(0.85f, 0.85f, 0.85f),
        new Color(0.30f, 0.55f, 1.00f),
        new Color(0.75f, 0.30f, 1.00f),
        new Color(1.00f, 0.75f, 0.10f),
    };
    public const int MaxGrade = 3;
    public const float GradeMultiplier = 2.4f;   // 등급이 하나 오를 때 피해 배수

    // 판 규칙
    public const int StartCoins = 100;
    public const int SummonBaseCost = 20;
    public const int SummonCostStep = 2;         // 소환할 때마다 오르는 비용
    public const int EnemyLimit = 100;
    public const int TotalWaves = 30;
    public const float WaveDuration = 30f;
    public const float BossWaveDuration = 45f;
    public const int EnemiesPerWave = 25;
    public const float SpawnWindow = 20f;        // 한 웨이브의 적이 나오는 시간
    public const float BaseRareChance = 0.10f;   // 소환 시 희귀 확률
    public const int BuffEveryWaves = 5;

    public const int GridCols = 10;
    public const int GridRows = 5;
    public const float Cell = 0.62f;           // 칸 한 변의 길이(월드 단위)

    // 몹 이름: 3웨이브마다 새 몹, 10·20·30웨이브는 보스
    public struct Mob { public string name; public Color color; public float size; }
    static readonly Mob[] mobs =
    {
        new Mob { name = "초록 슬라임", color = new Color(0.45f, 0.85f, 0.35f), size = 0.40f },
        new Mob { name = "고블린",     color = new Color(0.55f, 0.7f, 0.25f),  size = 0.42f },
        new Mob { name = "해골 병사",   color = new Color(0.85f, 0.85f, 0.78f), size = 0.42f },
        new Mob { name = "늑대 기수",   color = new Color(0.55f, 0.5f, 0.45f),  size = 0.44f },
        new Mob { name = "오크 전사",   color = new Color(0.35f, 0.55f, 0.3f),  size = 0.47f },
        new Mob { name = "다크 엘프",   color = new Color(0.45f, 0.3f, 0.6f),   size = 0.44f },
        new Mob { name = "돌 골렘",     color = new Color(0.55f, 0.55f, 0.58f), size = 0.5f },
        new Mob { name = "리치 마법사", color = new Color(0.3f, 0.75f, 0.75f),  size = 0.46f },
        new Mob { name = "새끼 흑룡",   color = new Color(0.3f, 0.2f, 0.3f),    size = 0.5f },
    };
    static readonly Mob[] bosses =
    {
        new Mob { name = "슬라임 왕",   color = new Color(0.2f, 0.75f, 0.2f),  size = 0.9f },
        new Mob { name = "오크 대족장", color = new Color(0.25f, 0.45f, 0.15f), size = 0.95f },
        new Mob { name = "고대 흑룡",   color = new Color(0.35f, 0.08f, 0.25f), size = 1.0f },
    };
    public static Mob MobFor(int wave)
    {
        if (wave % 10 == 0) return bosses[Mathf.Clamp(wave / 10 - 1, 0, bosses.Length - 1)];
        int idx = (wave - 1 - (wave - 1) / 10) / 3;
        return mobs[Mathf.Clamp(idx, 0, mobs.Length - 1)];
    }

    public static float EnemyHp(int wave) => 12f * Mathf.Pow(1.19f, wave - 1);
    public static float BossHp(int wave) => EnemyHp(wave) * 60f;
    public static float EnemySpeed(int wave) => 1.6f + wave * 0.02f;
    public static int KillReward(int wave) => 1 + wave / 8;
    public const int BossReward = 60;

    public static int SellValue(int grade) => Mathf.RoundToInt(10f * Mathf.Pow(2.5f, grade));

    public static int UpgradeCost(int level) => 30 + level * 25;
    public const float UpgradeBonus = 0.15f;     // 강화 1단계당 피해 +15%
    public static int LuckCost(int level) => 60 + level * 40;
    public const float LuckStep = 0.05f;
}

public enum BuffKind
{
    PhysicalDamage, MagicDamage, AttackSpeed, CheaperSummon, LuckyMerge,
    MoreCoins, SlowEnemies, BossDamage, InstantCoins, BiggerLimit
}

public static class BuffInfo
{
    public static string Title(BuffKind b)
    {
        switch (b)
        {
            case BuffKind.PhysicalDamage: return "물리 유닛 피해 +30%";
            case BuffKind.MagicDamage:    return "마법 유닛 피해 +30%";
            case BuffKind.AttackSpeed:    return "모든 유닛 공격속도 +20%";
            case BuffKind.CheaperSummon:  return "소환 비용 -20%";
            case BuffKind.LuckyMerge:     return "합성 시 15% 확률로 2등급 상승";
            case BuffKind.MoreCoins:      return "처치 코인 +50%";
            case BuffKind.SlowEnemies:    return "적 이동속도 -15%";
            case BuffKind.BossDamage:     return "보스에게 주는 피해 +50%";
            case BuffKind.InstantCoins:   return "즉시 코인 +150";
            case BuffKind.BiggerLimit:    return "적 한도 +20";
        }
        return b.ToString();
    }

    // 상단에 짧게 보여줄 이름
    public static string Short(BuffKind b)
    {
        switch (b)
        {
            case BuffKind.PhysicalDamage: return "물리+30%";
            case BuffKind.MagicDamage:    return "마법+30%";
            case BuffKind.AttackSpeed:    return "공속+20%";
            case BuffKind.CheaperSummon:  return "소환-20%";
            case BuffKind.LuckyMerge:     return "행운합성";
            case BuffKind.MoreCoins:      return "코인+50%";
            case BuffKind.SlowEnemies:    return "적감속";
            case BuffKind.BossDamage:     return "보스+50%";
            case BuffKind.InstantCoins:   return "코인150";
            case BuffKind.BiggerLimit:    return "한도+20";
        }
        return b.ToString();
    }
}
