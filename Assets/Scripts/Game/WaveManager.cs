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

    int toSpawn, spawned;
    float spawnInterval, spawnTimer;

    static GameManager GM => GameManager.I;
    static BalanceData B => GameDB.Balance;
    const int LastWave = 50;

    public void Reset()
    {
        Wave = 0; Data = null; Boss = null; Kills = 0;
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
        }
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

        // 패배 조건 1: 필드 몬스터 수 초과
        if (GM.Monsters.Count > diff.monsterLimit)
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
