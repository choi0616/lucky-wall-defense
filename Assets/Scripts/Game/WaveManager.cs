using UnityEngine;

// 50웨이브 진행: 일반 웨이브 스폰, 10웨이브마다 보스전(제한 시간), 패배 조건, 보부상 호출.
public class WaveManager
{
    public int Wave { get; private set; }
    public WaveData Data { get; private set; }
    public float TimeLeft { get; private set; }     // 일반: 다음 웨이브까지 / 보스: 제한 시간
    public Monster Boss { get; private set; }
    public bool BossWave => Data != null && Data.boss;
    public int Kills { get; private set; }
    public Monster Bonus { get; private set; }        // 보물 도깨비(보너스 사냥)
    public float BonusLeft { get; private set; }
    public const string BonusName = "보물 도깨비";

    int toSpawn, spawned;
    float spawnInterval, spawnTimer;

    static GameManager GM => GameManager.I;
    static BalanceData B => GameDB.Balance;
    const int LastWave = 50;

    public void Reset()
    {
        Wave = 0; Data = null; Boss = null; Kills = 0; Bonus = null;
    }

    public void StartNext()
    {
        Wave++;
        Data = GameDB.Wave(Wave);
        var diff = GM.Difficulty;
        GM.Coins += Mathf.RoundToInt(Data.clearReward * diff.coinMul);
        if (B.stoneEveryWaves > 0 && Wave % B.stoneEveryWaves == 0 && !Data.boss)
        {
            GM.Stones++;
            GM.Toast("신수석 +1 (" + Wave + "웨이브 도달)");
        }

        if (Data.boss)
        {
            toSpawn = 0;
            TimeLeft = Data.bossTime * diff.bossTimeMul;
            Boss = SpawnMonster(Data.bossGrade, Data.bossHp * diff.hpMul, Data.speed, true, Data.bossName);
            Boss.stoneReward = Data.bossStones;
            GM.Toast("보스 등장! [" + Data.bossName + "] " + Mathf.RoundToInt(TimeLeft) + "초 안에 처치하세요");
        }
        else
        {
            Boss = null;
            toSpawn = Mathf.Max(1, Mathf.RoundToInt(Data.count * diff.densityMul));
            spawned = 0;
            spawnInterval = Data.spawnTime / toSpawn;
            spawnTimer = 0f;
            TimeLeft = Data.duration;
            if (B.bonusEveryWaves > 0 && Wave >= B.bonusFirstWave && (Wave - B.bonusFirstWave) % B.bonusEveryWaves == 0 && Bonus == null)
                SpawnBonus();
        }
    }

    // 보물 도깨비: 단단하지만 제한 시간 안에 잡으면 신수석. 놓쳐도 벌칙 없음(도망감)
    void SpawnBonus()
    {
        var diff = GM.Difficulty;
        float hp = Data.hp * diff.hpMul * B.bonusHpMul;
        var go = new GameObject("Bonus");
        var m = go.AddComponent<Monster>();
        m.Init(Mathf.Min(Data.grade + 1, 10), hp, Data.speed * 0.85f, false, BonusName, true);
        m.stoneReward = B.bonusStones + Wave / 20;
        GM.Monsters.Add(m);
        Bonus = m;
        BonusLeft = B.bonusTime;
        GM.Toast(BonusName + " 출현! " + Mathf.RoundToInt(B.bonusTime) + "초 안에 잡으면 신수석 +" + m.stoneReward);
    }

    public void Update(float dt)
    {
        if (Data == null) return;
        var diff = GM.Difficulty;

        if (spawned < toSpawn)
        {
            spawnTimer -= dt;
            while (spawnTimer <= 0f && spawned < toSpawn)
            {
                spawnTimer += spawnInterval;
                spawned++;
                int grade = Data.grade + diff.gradeShift;
                float hp = Data.hp * diff.hpMul;
                if (Random.value < diff.highGradeChance) { grade++; hp *= 1.3f; } // 고등급 조기 등장
                SpawnMonster(Mathf.Min(grade, 9), hp, Data.speed, false, null);
            }
        }

        TimeLeft -= dt;

        if (Bonus != null)
        {
            BonusLeft -= dt;
            if (BonusLeft <= 0f && Bonus.Alive)
            {
                GM.Monsters.Remove(Bonus);
                Visuals.Puff(Bonus.transform.position, new Color(1f, 0.9f, 0.5f, 0.7f), 0.4f, 1.2f, 0.5f);
                Object.Destroy(Bonus.gameObject);
                Bonus = null;
                GM.Toast(BonusName + "가 보물을 들고 도망갔어요");
            }
        }

        // 패배 조건 1: 필드 몬스터 수 초과 (보물 도깨비는 세지 않음)
        if (GM.Monsters.Count - (Bonus != null ? 1 : 0) > diff.monsterLimit)
        {
            GM.Lose("몬스터가 " + diff.monsterLimit + "마리를 넘었어요");
            return;
        }

        if (Data.boss)
        {
            // 패배 조건 2: 보스 제한 시간 초과
            if (TimeLeft <= 0f && Boss != null && Boss.Alive) GM.Lose("보스 제한 시간 안에 처치하지 못했어요");
        }
        else if (TimeLeft <= 0f)
        {
            if (IsSettleWave(Wave) && GM.Trade.holdings.Count > 0) GM.OpenTrade(true);
            else StartNext();
        }
    }

    Monster SpawnMonster(int grade, float hp, float speed, bool boss, string name)
    {
        var go = new GameObject(boss ? "Boss" : "Monster");
        var m = go.AddComponent<Monster>();
        m.Init(grade, hp, speed, boss, name);
        GM.Monsters.Add(m);
        return m;
    }

    public void OnMonsterKilled(Monster m)
    {
        Kills++;
        GM.Coins += Mathf.RoundToInt(m.coinReward * GM.Difficulty.coinMul);
        Visuals.Burst(m.transform.position, 0.1f, m.boss ? 2f : 0.6f, new Color(1f, 0.9f, 0.6f, 0.7f), 0.25f);
        Object.Destroy(m.gameObject);

        if (m.bonus)
        {
            if (m == Bonus) Bonus = null;
            GM.Stones += m.stoneReward;
            GM.Coins += B.bonusCoins;
            GM.FloatText(m.transform.position + Vector3.up * 0.8f, "신수석 +" + m.stoneReward, new Color(0.6f, 1f, 0.9f), 1.3f);
            GM.Toast(BonusName + " 사냥 성공! 신수석 +" + m.stoneReward + " · 코인 +" + B.bonusCoins);
            Visuals.Burst(m.transform.position, 0.2f, 1.6f, new Color(1f, 0.85f, 0.3f, 0.8f), 0.4f);
            return;
        }

        if (m.boss && m == Boss)
        {
            Boss = null;
            GM.Stones += m.stoneReward;
            GM.FloatText(m.transform.position + Vector3.up * 0.8f, "신수석 +" + m.stoneReward, new Color(0.6f, 1f, 0.9f));
            if (Wave >= LastWave) { GM.Win(); return; }
            if (IsTradeWave(Wave)) GM.OpenTrade(false);
            else StartNext();
        }
    }

    static bool IsTradeWave(int w) => System.Array.IndexOf(B.tradeWaves, w) >= 0;
    static bool IsSettleWave(int w) => System.Array.IndexOf(B.settleOnlyWaves, w) >= 0;
}
