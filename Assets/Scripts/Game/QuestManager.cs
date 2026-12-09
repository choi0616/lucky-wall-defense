using System.Collections.Generic;
using UnityEngine;

// 판 안의 퀘스트: 조건을 채우면 '받기'로 코인·신수석을 받는다. 판마다 새로 시작
public class QuestManager
{
    public class Quest
    {
        public string name, desc;
        public int coins, stones;
        public System.Func<int> progress;   // 지금 값
        public int goal;
        public bool claimed;
        public bool Done => progress() >= goal;
    }

    public readonly List<Quest> List = new List<Quest>();
    public readonly HashSet<string> Hired = new HashSet<string>();
    public int Merges, BossKills, BonusKills, StonePulls, Gambles;
    public int MaxTierHired = -1;

    static GameManager GM => GameManager.I;

    public void Reset()
    {
        Hired.Clear();
        Merges = BossKills = BonusKills = StonePulls = Gambles = 0;
        MaxTierHired = -1;
        List.Clear();
        AddHireAll(UnitTier.Mercenary, "일반 용병 모두 고용", 60, 1);
        AddHireAll(UnitTier.General, "희귀 용병 모두 고용", 150, 3);
        Add("첫 에픽 용병", "에픽 용병을 처음 고용하기", 100, 1, () => MaxTierHired >= 2 ? 1 : 0, 1);
        Add("첫 전설 강림", "전설 유닛을 처음 얻기", 150, 2, () => MaxTierHired >= 3 ? 1 : 0, 1);
        Add("첫 신화 강림", "신화 유닛을 처음 얻기", 300, 3, () => MaxTierHired >= 4 ? 1 : 0, 1);
        Add("첫 초월 강림", "초월 유닛을 처음 얻기", 600, 5, () => MaxTierHired >= 5 ? 1 : 0, 1);
        Add("합성 입문", "3합성 5번 하기", 60, 0, () => Merges, 5);
        Add("합성 장인", "3합성 20번 하기", 150, 1, () => Merges, 20);
        Add("사냥꾼", "몬스터 200마리 처치", 60, 0, () => GM.Waves.Kills, 200);
        Add("토벌대장", "몬스터 1000마리 처치", 150, 1, () => GM.Waves.Kills, 1000);
        Add("대학살", "몬스터 3000마리 처치", 300, 2, () => GM.Waves.Kills, 3000);
        Add("보스 사냥", "보스 2마리 처치", 100, 2, () => BossKills, 2);
        Add("보스 학살자", "보스 5마리 처치", 250, 3, () => BossKills, 5);
        Add("도깨비 사냥", "보물 도깨비 3번 잡기", 120, 1, () => BonusKills, 3);
        Add("운수 대통", "신수석 뽑기·도박 5번", 100, 0, () => StonePulls + Gambles, 5);
        Add("인구 확장", "유닛 20기 배치하기", 120, 1, () => GM.Grid.Population, 20);
        if (GM.InDungeon) Add("던전 돌파", Meta.DungeonWaves + "웨이브 도달", 150, 2, () => GM.Waves.Wave, Meta.DungeonWaves);
        else
        {
            Add("버티기 I", "20웨이브 도달", 120, 1, () => GM.Waves.Wave, 20);
            Add("버티기 II", "40웨이브 도달", 250, 2, () => GM.Waves.Wave, 40);
            Add("버티기 III", "60웨이브 도달", 400, 3, () => GM.Waves.Wave, 60);
        }
    }

    void Add(string name, string desc, int coins, int stones, System.Func<int> prog, int goal)
        => List.Add(new Quest { name = name, desc = desc, coins = coins, stones = stones, progress = prog, goal = goal });

    void AddHireAll(UnitTier t, string name, int coins, int stones)
    {
        var pool = GameDB.UnitsOfTier(t, true);
        Add(name, GameDB.TierName(t) + " 등급 " + pool.Count + "종을 한 번씩 고용", coins, stones, () =>
        {
            int n = 0;
            foreach (var u in pool) if (Hired.Contains(u.id)) n++;
            return n;
        }, pool.Count);
    }

    public void OnHire(UnitData d)
    {
        Hired.Add(d.id);
        if ((int)d.Tier > MaxTierHired) MaxTierHired = (int)d.Tier;
    }

    public int Claimable
    {
        get { int n = 0; foreach (var q in List) if (!q.claimed && q.Done) n++; return n; }
    }

    public bool Claim(Quest q)
    {
        if (q.claimed || !q.Done) return false;
        q.claimed = true;
        GM.Coins += q.coins;
        GM.Stones += q.stones;
        return true;
    }
}
