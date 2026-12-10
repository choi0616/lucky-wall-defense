using System.Collections.Generic;
using UnityEngine;

// 한 판의 상태(코인·신수석·난이도·승패)와 각 매니저를 묶고, 터치 입력을 처리한다.
public class GameManager : MonoBehaviour
{
    public static GameManager I;

    public enum State { Title, Playing, Trading, Won, Lost }
    public State state = State.Title;
    public bool IsPlaying => state == State.Playing;

    public int Coins;
    public int Stones;
    public DifficultyConfig Difficulty;
    public string EndReason;
    public int Speed = 1;
    public bool Paused;

    public readonly List<Monster> Monsters = new List<Monster>();
    public GridManager Grid;
    public UnitManager Units;
    public WaveManager Waves;
    public TradeManager Trade;
    public GuildManager Guild;
    public QuestManager Quests = new QuestManager();
    // 일일 던전: -1이면 일반 판
    public int DungeonType = -1, DungeonLevel = 1;
    public Meta.DungeonPrize DungeonPrize;
    public bool InDungeon => DungeonType >= 0;
    public int RewardTickets { get; private set; }

    public Unit Selected;
    public Unit Dragged;
    Vector3 pressWorld;
    bool pressing;
    Unit pressUnit;

    // 화면 글자
    public struct FloatMsg { public Vector3 pos; public string text; public Color color; public float born, life, scale; }
    public readonly List<FloatMsg> Floats = new List<FloatMsg>();
    public string ToastText;
    public float ToastUntil;

    Camera cam;
    SpriteRenderer rangeRing;
    public Hud Hud;

    void Awake()
    {
        I = this;
        GameDB.Load();
        cam = Camera.main;
        Grid = new GridManager();
        Units = new UnitManager(Grid);
        Waves = new WaveManager();
        Trade = new TradeManager();
        Guild = new GuildManager();
        Difficulty = GameDB.Difficulties[0];
        BoardView.Build();
        rangeRing = Visuals.MakeSprite("Range", null, IconFactory.RangeRing, new Color(1f, 1f, 0.8f, 0.8f), 1f, 9);
        rangeRing.enabled = false;
        Hud = gameObject.AddComponent<Hud>();
    }

    // ---------- 판 시작/끝 ----------
    public void NewGame(int difficultyIndex) => StartRun(difficultyIndex, -1);

    // 일일 던전 입장(하루 입장 횟수 차감)
    public bool EnterDungeon(int type, int level)
    {
        if (!Meta.DungeonUnlocked(type, level) || !Meta.UseDungeonEntry(type)) return false;
        DungeonLevel = level;
        StartRun(level - 1, type);
        return true;
    }

    void StartRun(int difficultyIndex, int dungeon)
    {
        DungeonType = dungeon;
        Difficulty = GameDB.Difficulties[Mathf.Clamp(difficultyIndex, 0, GameDB.Difficulties.Length - 1)];
        foreach (var m in Monsters) if (m != null) Destroy(m.gameObject);
        Monsters.Clear();
        Grid.Clear();
        Units.Reset(); Waves.Reset(); Trade.Reset(); Guild.Reset();
        Grid.Capacity = Guild.Capacity;
        Coins = GameDB.Balance.startCoins;
        Stones = GameDB.Balance.startStones;
        Selected = null; Dragged = null; Paused = false;
        LastInterest = 0; InterestAt = -10f;
        Quests.Reset();
        Floats.Clear();
        SetSpeed(1);
        state = State.Playing;
        Waves.StartNext();
    }

    // ---------- 코인 이자 ----------
    public int LastInterest;
    public float InterestAt = -10f;
    public int InterestCap(int wave) => GameDB.Balance.interestCapBase + Mathf.RoundToInt(wave * GameDB.Balance.interestCapPerWave);
    public int InterestPreview(int wave) => Mathf.Min(Mathf.FloorToInt(Coins * GameDB.Balance.interestRate), InterestCap(wave));
    public void PayInterest(int wave)
    {
        int n = InterestPreview(wave);
        if (n <= 0) return;
        Coins += n;
        LastInterest = n;
        InterestAt = Time.unscaledTime;
    }

    // 나가기(포기): 도달한 웨이브까지의 보상을 받고 끝낸다
    public void GiveUp() => Lose("게임을 포기했어요");

    public void Lose(string reason)
    {
        if (state != State.Playing) return;
        state = State.Lost;
        EndReason = reason;
        SaveBest();
        GiveReward(false);
        Time.timeScale = 1f;
    }

    public void Win()
    {
        state = State.Won;
        EndReason = InDungeon ? Meta.DungeonNames[DungeonType] + " " + DungeonLevel + "단계 돌파!" : WaveManager.FinalWave + "웨이브 최종 보스를 쓰러뜨렸어요!";
        SaveBest();
        GiveReward(true);
        Time.timeScale = 1f;
    }

    void SaveBest()
    {
        if (InDungeon) return;
        string key = "best_" + Difficulty.level;
        int reached = state == State.Won ? WaveManager.FinalWave + 1 : Waves.Wave;
        if (reached > PlayerPrefs.GetInt(key, 0)) { PlayerPrefs.SetInt(key, reached); PlayerPrefs.Save(); }
    }

    // 판이 끝나면 금전(조각 구매·레벨업)과 옥(뽑기)을 준다
    public int RewardGold { get; private set; }
    public int RewardJade { get; private set; }
    void GiveReward(bool won)
    {
        RewardTickets = 0;
        if (InDungeon)
        {
            // 던전은 버틴 웨이브만큼 소환권·옥
            int cleared = won ? Meta.DungeonWaves : Mathf.Max(0, Waves.Wave - 1);
            DungeonPrize = Meta.GrantDungeon(DungeonType, DungeonLevel, cleared, won);
            RewardGold = DungeonPrize.gold; RewardJade = DungeonPrize.jade; RewardTickets = DungeonPrize.tickets;
            return;
        }
        var r = Meta.RunReward(won ? WaveManager.FinalWave : Waves.Wave, Difficulty.level, won);
        RewardGold = r.gold; RewardJade = r.jade;
        Meta.Grant(r.gold, r.jade);
    }

    public int Best(int level) => PlayerPrefs.GetInt("best_" + level, 0);

    public void ToTitle()
    {
        foreach (var m in Monsters) if (m != null) Destroy(m.gameObject);
        Monsters.Clear();
        Grid.Clear();
        state = State.Title;
        Time.timeScale = 1f;
    }

    // ---------- 보부상 ----------
    public void OpenTrade(bool settleOnly)
    {
        state = State.Trading;
        Trade.OpenVisit(settleOnly);
        Time.timeScale = 1f;
    }

    public void CloseTrade()
    {
        Trade.Close();
        if (state != State.Trading) return;
        state = State.Playing;
        SetSpeed(Speed);
        Waves.StartNext();
    }

    public void SetSpeed(int s)
    {
        Speed = Mathf.Clamp(s, 1, 3);
        Time.timeScale = Paused ? 0f : Speed;
    }

    public void TogglePause()
    {
        Paused = !Paused;
        SetSpeed(Speed);
    }

    // ---------- 매 프레임 ----------
    void Update()
    {
        Monsters.RemoveAll(m => m == null || !m.Alive);
        FitCamera();

        if (state == State.Trading)
        {
            if (Trade.Tick(Time.unscaledDeltaTime)) CloseTrade();
        }
        if (state == State.Playing) Waves.Update(Time.deltaTime);
        if (state == State.Playing || state == State.Trading) HandleInput();

        for (int i = Floats.Count - 1; i >= 0; i--)
            if (Time.unscaledTime - Floats[i].born > Floats[i].life) Floats.RemoveAt(i);

        if (Selected != null)
        {
            rangeRing.enabled = true;
            rangeRing.transform.position = Selected.transform.position;
            rangeRing.transform.localScale = Vector3.one * Selected.data.range * 2f;
        }
        else rangeRing.enabled = false;
        UpdateAuraFields();
    }

    // 주변 유닛에게 공격력 버프를 주는 유닛: 버프 범위(주변 8칸)를 판 위에 표시
    readonly List<SpriteRenderer> auraFields = new List<SpriteRenderer>();
    void UpdateAuraFields()
    {
        int n = 0;
        if (state == State.Playing || state == State.Trading)
            foreach (var u in Grid.All())
            {
                if (u.data.aura <= 0f) continue;
                if (n >= auraFields.Count)
                {
                    var s = Visuals.MakeSprite("AuraField", null, Visuals.Square, Color.white, 1f, -1);
                    auraFields.Add(s);
                }
                var f = auraFields[n++];
                f.enabled = true;
                bool sel = Selected == u;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
                f.color = new Color(1f, 0.82f, 0.3f, sel ? 0.22f + 0.08f * pulse : 0.09f + 0.04f * pulse);
                f.transform.position = BoardLayout.CellPos(u.cell) + new Vector3(0, 0, 0.1f);
                f.transform.localScale = Vector3.one * BoardLayout.Cell * 3f;
            }
        for (int i = n; i < auraFields.Count; i++) auraFields[i].enabled = false;
    }

    // 화면 비율이 달라도 판 전체가 보이도록 카메라를 맞춘다 (Hud와 같은 기준: 가로 540, 1월드=60)
    void FitCamera()
    {
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float virtH = 540f / aspect;
        cam.orthographicSize = virtH / 60f / 2f;
        float top = BoardView.TopWorld + Hud.TopBar / 60f;
        cam.transform.position = new Vector3(0f, top - cam.orthographicSize, -10f);
    }

    // ---------- 터치 ----------
    void HandleInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Vector2 gp = Hud.ScreenToVirtual(Input.mousePosition);
            if (Hud.BlocksPointer(gp)) return;
            pressWorld = cam.ScreenToWorldPoint(Input.mousePosition); pressWorld.z = 0;
            pressing = true;
            pressUnit = BoardLayout.WorldToCell(pressWorld, out var c) ? Grid.At(c) : null;
        }
        if (!pressing) return;

        Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition); w.z = 0;
        if (Input.GetMouseButton(0))
        {
            if (pressUnit != null && Dragged == null && (w - pressWorld).magnitude > 0.25f)
            {
                Dragged = pressUnit;
                Selected = pressUnit;
            }
            if (Dragged != null) Dragged.transform.position = w + new Vector3(0, 0.3f, 0);
        }
        if (Input.GetMouseButtonUp(0))
        {
            pressing = false;
            if (Dragged != null)
            {
                if (BoardLayout.WorldToCell(w + new Vector3(0, 0.3f, 0), out var to)) Grid.MoveOrSwap(Dragged, to);
                else Dragged.transform.position = BoardLayout.CellPos(Dragged.cell);
                Dragged = null;
            }
            else Selected = (pressUnit == null || Selected == pressUnit) ? null : pressUnit;
            pressUnit = null;
        }
    }

    // ---------- 전투 도우미 ----------
    public float DamageFor(Unit u)
    {
        float dmg = u.data.attack * Guild.DamageMul(u.data.Tier) * Meta.AttackMul(u.data.id);
        float aura = 0f;
        foreach (var n in Grid.Neighbors(u.cell)) aura += n.data.aura;
        return dmg * (1f + aura);
    }

    public List<Monster> MonstersInRange(Vector3 p, float r)
    {
        var list = new List<Monster>(); float r2 = r * r;
        foreach (var m in Monsters)
            if (m.Alive && (m.transform.position - p).sqrMagnitude <= r2) list.Add(m);
        return list;
    }

    public Monster NearestMonster(Vector3 p, float r, HashSet<Monster> exclude)
    {
        Monster best = null; float bestD = r * r;
        foreach (var m in Monsters)
        {
            if (!m.Alive || exclude.Contains(m)) continue;
            float d = (m.transform.position - p).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = m; }
        }
        return best;
    }

    public List<Monster> MonstersNearSegment(Vector3 a, Vector3 b, float r)
    {
        var list = new List<Monster>();
        Vector3 ab = b - a;
        float len2 = Mathf.Max(0.0001f, ab.sqrMagnitude);
        foreach (var m in Monsters)
        {
            if (!m.Alive) continue;
            Vector3 p = m.transform.position;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            if ((a + ab * t - p).sqrMagnitude <= r * r) list.Add(m);
        }
        return list;
    }

    // ---------- 글자 ----------
    public void FloatText(Vector3 pos, string text, Color color, float scale = 1f)
    {
        if (Floats.Count > 60) return;
        Floats.Add(new FloatMsg { pos = pos, text = text, color = color, born = Time.unscaledTime, life = 0.9f, scale = scale });
    }

    public void Toast(string text)
    {
        ToastText = text;
        ToastUntil = Time.unscaledTime + 2.6f;
    }
}
