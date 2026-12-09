using System;
using UnityEngine;

// =====================================================================
// 《운빨거상전》 데이터 모델
// 모든 수치는 Assets/Resources/Data/*.json 에 있고, 여기 클래스는 그 JSON의 모양이다.
// (씬/에디터 없이 자동 빌드하므로 ScriptableObject 대신 JSON + JsonUtility를 쓴다.
//  나중에 에디터에서 다루고 싶으면 같은 필드로 ScriptableObject를 만들면 된다.)
// 문자열로 적힌 분류값(tier, cc 등)은 GameDB가 읽을 때 enum으로 바꾼다.
// =====================================================================

// 유닛 등급(거상 기준): 일반(용병) → 희귀(1차 장수) → 에픽(2차·개량·각성 장수) → 전설(신수·흉수) → 신화(사천왕·명왕) → 초월(각성 사천왕)
public enum UnitTier { Mercenary = 0, General = 1, Elite = 2, Legendary = 3, Mythic = 4, Transcendent = 5 }

// 공격 방식
public enum AttackType { Single, Splash, Chain, Line }

// 타겟 고르는 방식
public enum Targeting { Front, Strongest, Random }

// CC 종류
public enum CCType { None, Slow, Knockback, Root, Stun, Freeze, AreaStun, Seal }

// CC 계열: 경(둔화·약넉백) / 중(포박·짧은 스턴) / 강(빙결·광역 스턴) / 특수·신화
public enum CCClass { None = -1, Light = 0, Medium = 1, Strong = 2, Special = 3 }

// 연계 특성: 특정 상태의 적을 칠 때 추가 효과
public enum ComboTag { None, Crit, Shatter, Crush, Execute, BossSlayer }

[Serializable]
public class CCEffect
{
    public string type = "None";      // CCType 이름
    public float chance;              // 0~1 발동 확률
    public float duration;            // 초
    public float power;               // 둔화: 감속 비율(0.3=30%), 넉백: 거리
    [NonSerialized] public CCType Type;
    public bool IsNone => Type == CCType.None || chance <= 0f;
}

[Serializable]
public class SkillData
{
    public string name = "";          // 스킬 이름 (화면에 뜸)
    public float chance;              // 공격마다 발동 확률
    public float damageMul = 1f;      // 기본 공격력 대비 배율
    public float radius;              // 0이면 대상 하나
    public float armorBreak;          // 방어력 감소(0~1)
    public CCEffect cc = new CCEffect();
}

[Serializable]
public class UnitData
{
    public string id;
    public string name;
    public string tier;               // Mercenary / General / Elite / Mythic
    public string category;           // 표시용 분류: 용병, 1차 장수, 개조 장수, 각성 장수, 신수, 사천왕, 흉수, 명왕
    public string nation;             // 조선 / 일본 / 중국 / 대만 / 천계
    public string icon;               // IconFactory 그림 이름
    public string color;              // "#RRGGBB"
    public float attack;
    public float interval;            // 공격 간격(초)
    public float range;
    public string attackType = "Single";
    public string targeting = "Front";
    public float splash;              // 범위/관통 반경
    public int chain;                 // 연쇄 대상 수
    public float armorBreak;          // 맞힐 때 방깎(0~1, 4초)
    public string combo = "None";
    public float aura;                // 주변 8칸 아군 공격력 증가(0.2=20%)
    public CCEffect cc = new CCEffect();
    public SkillData skill = new SkillData();
    public string desc;
    public bool gacha;                // true: 뽑기로 얻어야 쓸 수 있는 신규 유닛

    [NonSerialized] public UnitTier Tier;
    [NonSerialized] public AttackType Attack;
    [NonSerialized] public Targeting Target;
    [NonSerialized] public ComboTag Combo;
    [NonSerialized] public Color Tint;
    [NonSerialized] public int Index;
}

// 특수 조합 레시피: 재료 유닛 + 신수석 → 신화 유닛
[Serializable]
public class RecipeData
{
    public string result;             // 결과 유닛 id
    public string[] materials;        // 재료 유닛 id. "ANY_GENERAL" = 아무 1차 장수
    public int stones;                // 필요한 신수석
    public int credit;                // 필요한 신용등급(상단 강화). 거상의 '요구 신용도'를 본뜸
}

// 몬스터 등급(1~10)별 CC 효율·저항 규칙
[Serializable]
public class MonsterGradeCCRule
{
    public int grade;
    public string label;              // 초급, 중급, 보스급 ...
    public float light = 1f;          // 경 CC 효율(0=면역). 지속시간과 둔화량에 곱한다
    public float medium = 1f;         // 중 CC 효율
    public float strong = 1f;         // 강 CC 효율
    public float special = 1f;        // 특수·신화 CC 효율
    public float resistCooldown;      // 하드 CC가 끝난 뒤 다시 걸리지 않는 시간(초)
    public float armor;               // 피해 감소(0~1)
    public string color;              // 몬스터 색
    public string note;               // 화면 설명

    [NonSerialized] public Color Tint;

    public float Efficiency(CCClass c)
    {
        switch (c)
        {
            case CCClass.Light: return light;
            case CCClass.Medium: return medium;
            case CCClass.Strong: return strong;
            case CCClass.Special: return special;
        }
        return 0f;
    }
}

[Serializable]
public class WaveData
{
    public int wave;
    public int count;                 // 일반 몬스터 수
    public float hp;                  // 일반 몬스터 체력(1단계 기준)
    public float speed;               // 이동 속도
    public int grade;                 // 일반 몬스터 기본 등급
    public float spawnTime;           // 이 시간 동안 나눠서 등장
    public float duration;            // 웨이브 길이(초)
    public int clearReward;           // 웨이브 시작 시 받는 코인
    public bool boss;
    public string bossName;
    public float bossHp;
    public int bossGrade;
    public float bossTime;            // 보스 제한 시간
    public int bossStones;            // 보스 처치 시 신수석
}

[Serializable]
public class DifficultyConfig
{
    public int level;                 // 1~5
    public string name;
    public string desc;
    public float hpMul = 1f;
    public float speedMul = 1f;
    public float densityMul = 1f;     // 몬스터 수 배율
    public float highGradeChance;     // 일반 몬스터가 한 등급 높게 나올 확률
    public int gradeShift;            // 기본 등급 자체를 올리는 값
    public float bossTimeMul = 1f;
    public int monsterLimit = 40;
    public float coinMul = 1f;
    public string color;
}

[Serializable]
public class TradeOutcome
{
    public string label;              // 폭락 / 본전 / 폭등
    public float multiplier;
    public float weight;
}

[Serializable]
public class TradeGoodData
{
    public string id;
    public string name;               // 조선 인삼, 명나라 비단, 대만 진주
    public string origin;
    public string icon;
    public string color;
    public int price;                 // 1개 가격(코인)
    public int maxBuy;                // 한 번에 살 수 있는 최대 개수
    public string risk;               // 화면 설명
    public TradeOutcome[] outcomes;
    [NonSerialized] public Color Tint;
}

// 상단(본거지) 업그레이드
[Serializable]
public class GuildUpgradeData
{
    public string id;                 // train_merc, train_general, train_mythic, credit, inn
    public string name;
    public string desc;
    public int maxLevel;
    public int baseCost;
    public int costStep;
    public float valuePerLevel;       // 레벨당 효과
}

// 경제·판 규칙 같은 기본값
[Serializable]
public class BalanceData
{
    public int startCoins;
    public int startStones;
    public int summonBaseCost;
    public int summonCostStep;
    public int summonCostMax;
    public float sellRefund;          // 판매 시 돌려받는 비율(소환비 기준)
    public int basePopulation;
    public float highSummonBase;      // 소환 시 1차 장수가 바로 나올 기본 확률
    public float eliteSummonBase = 0.005f;   // 소환 시 2차 장수(에픽)가 바로 나올 기본 확률
    public float eliteCreditRatio = 0.2f;    // 신용등급으로 오르는 희귀 확률 중 에픽에도 붙는 비율
    public int[] killCoinByGrade;     // 등급 1~10 처치 코인
    public int stoneEveryWaves;       // 이 웨이브마다 신수석 +1
    public float tradeSeconds;        // 보부상 체류 시간
    public int[] tradeWaves;          // 보부상 등장 웨이브
    public int[] settleOnlyWaves;     // 정산만 하는 웨이브
    public float ccResistBase;        // 저항 쿨타임 기본값
    public float vulnerablePerStack;  // CC 무효 시 대체 시너지: 스택당 추가 피해
    public int vulnerableMaxStack;
    public float bonusVsSlow;
    public float bonusVsStun;
    public float bonusVsFreeze;
    public float bonusVsBroken;
    public float critChance;
    public float critMul;
    public float shatterMul;
    // 보물 도깨비(보너스 사냥): bonusFirstWave부터 소환 버튼. 잡으면 bonusCooldown초 뒤 다음 단계(체력 +bonusLevelHp배씩, 보상 단계배)
    public int bonusFirstWave = 5;
    public float bonusCooldown = 300f;
    public float bonusLevelHp = 0.8f;
    public float bonusTime = 25f;
    public float bonusHpMul = 14.4f;
    public int bonusStones = 1;
    public int bonusCoins = 20;
    // 코인 이자: 웨이브가 시작될 때 보유 코인 x interestRate (최대 interestCapBase + 웨이브 x interestCapPerWave)
    public float interestRate = 0.05f;
    public int interestCapBase = 10;
    public float interestCapPerWave = 1f;
    // 신수석 뽑기·도박
    public int stonePullCost = 1;
    public float[] stonePullRates = { 0.7f, 0.3f };          // 희귀, 에픽
    public int stonePremiumCost = 3;
    public float[] stonePremiumRates = { 0.75f, 0.25f };     // 에픽, 전설
    public float gambleWinChance = 0.48f;                   // 홀짝: 신수석 1개 → 2개
    public float[] pouchChances = { 0.55f, 0.3f, 0.12f, 0.03f };
    public int[] pouchCoins = { 25, 60, 150, 0 };            // 마지막 = 신수석 3개
}

// ---------- JsonUtility는 최상위 배열을 못 읽어서 감싸는 클래스 ----------
[Serializable] public class UnitTable { public UnitData[] units; }
[Serializable] public class RecipeTable { public RecipeData[] recipes; }
[Serializable] public class GradeTable { public MonsterGradeCCRule[] grades; }
[Serializable] public class WaveTable { public WaveData[] waves; }
[Serializable] public class DifficultyTable { public DifficultyConfig[] difficulties; }
[Serializable] public class TradeTable { public TradeGoodData[] goods; }
[Serializable] public class GuildTable { public GuildUpgradeData[] upgrades; }
