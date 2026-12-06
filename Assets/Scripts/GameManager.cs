using System.Collections.Generic;
using UnityEngine;

// 한 판의 전체 흐름(코인, 웨이브, 소환, 합성, 버프, 승패)과 화면 UI를 관리한다.
public class GameManager : MonoBehaviour
{
    public static GameManager I;

    enum State { Playing, ChoosingBuff, Won, Lost }
    State state = State.Playing;

    // 판 상태
    int coins;
    int summonCount;
    int wave;
    float waveTimeLeft;
    int spawnedThisWave;
    float spawnTimer;
    int kills;
    int enemyLimit;
    float rareChance;
    int lowUpgrade, highUpgrade, luckLevel;
    bool fast;

    // 버프
    float physicalBonus, magicBonus, attackSpeedBonus, summonDiscount, coinBonus, slowBonus, bossBonus, luckyMerge;
    readonly List<BuffKind> chosenBuffs = new List<BuffKind>();
    BuffKind[] offer;

    readonly List<Enemy> enemies = new List<Enemy>();
    Enemy boss;
    readonly Unit[,] grid = new Unit[GameConfig.GridCols, GameConfig.GridRows];

    public Unit dragged;
    Vector2Int dragFrom;
    Vector3 pressPos;

    string toast;
    float toastUntil;
    readonly List<FloatText> floats = new List<FloatText>();
    struct FloatText { public Vector3 pos; public string text; public float until; public Color color; }

    Camera cam;
    Font font;
    GUIStyle label, button, big, small, cell;
    Texture2D white;

    // ---------- 판 배치 ----------
    const float PathLeft = -3.6f, PathRight = 3.6f, PathBottom = -1.4f, PathTop = 3.4f;
    static readonly float PathW = PathRight - PathLeft, PathH = PathTop - PathBottom;
    static readonly float Perimeter = 2f * (PathW + PathH);

    public static Vector3 PathPoint(float d)
    {
        d = Mathf.Repeat(d, Perimeter);
        if (d < PathW) return new Vector3(PathLeft + d, PathBottom, 0f);
        d -= PathW;
        if (d < PathH) return new Vector3(PathRight, PathBottom + d, 0f);
        d -= PathH;
        if (d < PathW) return new Vector3(PathRight - d, PathTop, 0f);
        d -= PathW;
        return new Vector3(PathLeft, PathTop - d, 0f);
    }

    public static Vector3 CellPos(Vector2Int c) => new Vector3(-2.5f + c.x, 0f + c.y, 0f);

    static bool WorldToCell(Vector3 w, out Vector2Int c)
    {
        int x = Mathf.RoundToInt(w.x + 2.5f), y = Mathf.RoundToInt(w.y);
        c = new Vector2Int(x, y);
        return x >= 0 && x < GameConfig.GridCols && y >= 0 && y < GameConfig.GridRows
               && Mathf.Abs(w.x + 2.5f - x) < 0.5f && Mathf.Abs(w.y - y) < 0.5f;
    }

    // ---------- 수치 계산 ----------
    public float AttackSpeedMultiplier => 1f + attackSpeedBonus;
    public float EnemySpeedMultiplier => 1f - slowBonus;
    public float BossDamageMultiplier => 1f + bossBonus;
    int SummonCost => Mathf.RoundToInt((GameConfig.SummonBaseCost + summonCount * GameConfig.SummonCostStep) * (1f - summonDiscount));

    public float DamageFor(Unit u)
    {
        var def = u.Def;
        float dmg = def.damage * Mathf.Pow(GameConfig.GradeMultiplier, u.grade);
        int up = u.grade <= 1 ? lowUpgrade : highUpgrade;
        dmg *= 1f + up * GameConfig.UpgradeBonus;
        dmg *= 1f + (def.physical ? physicalBonus : magicBonus);
        // 주변 8칸의 드러머 효과
        float aura = 0f;
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            if (dx == 0 && dy == 0) continue;
            int x = u.cell.x + dx, y = u.cell.y + dy;
            if (x < 0 || y < 0 || x >= GameConfig.GridCols || y >= GameConfig.GridRows) continue;
            var n = grid[x, y];
            if (n != null && n.kind == UnitKind.Drummer) aura += 0.15f + 0.1f * n.grade;
        }
        return dmg * (1f + aura);
    }

    // ---------- 적 찾기 ----------
    public Enemy FrontmostInRange(Vector3 p, float r)
    {
        Enemy best = null; float r2 = r * r;
        foreach (var e in enemies)
            if ((e.transform.position - p).sqrMagnitude <= r2 && (best == null || e.distance > best.distance)) best = e;
        return best;
    }

    public Enemy StrongestInRange(Vector3 p, float r)
    {
        Enemy best = null; float r2 = r * r;
        foreach (var e in enemies)
            if ((e.transform.position - p).sqrMagnitude <= r2 && (best == null || e.hp > best.hp)) best = e;
        return best;
    }

    public List<Enemy> EnemiesInRange(Vector3 p, float r)
    {
        var list = new List<Enemy>(); float r2 = r * r;
        foreach (var e in enemies)
            if ((e.transform.position - p).sqrMagnitude <= r2) list.Add(e);
        return list;
    }

    public Enemy NearestEnemy(Vector3 p, float r, HashSet<Enemy> exclude)
    {
        Enemy best = null; float bestD = r * r;
        foreach (var e in enemies)
        {
            if (exclude.Contains(e) || e.hp <= 0f) continue;
            float d = (e.transform.position - p).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = e; }
        }
        return best;
    }

    // ---------- 시작 ----------
    void Awake()
    {
        I = this;
        cam = Camera.main;
        font = Resources.Load<Font>("GameFont");
        white = Texture2D.whiteTexture;
        BuildBoard();
        NewGame();
    }

    void BuildBoard()
    {
        var board = new GameObject("Board").transform;
        // 길
        Color road = new Color(0.36f, 0.30f, 0.24f);
        var top = Visuals.MakeSprite("RoadTop", board, Visuals.Square, road, 1f, 0);
        top.transform.position = new Vector3(0, PathTop, 0); top.transform.localScale = new Vector3(PathW + 0.7f, 0.7f, 1);
        var bottom = Visuals.MakeSprite("RoadBottom", board, Visuals.Square, road, 1f, 0);
        bottom.transform.position = new Vector3(0, PathBottom, 0); bottom.transform.localScale = new Vector3(PathW + 0.7f, 0.7f, 1);
        var left = Visuals.MakeSprite("RoadLeft", board, Visuals.Square, road, 1f, 0);
        left.transform.position = new Vector3(PathLeft, (PathTop + PathBottom) / 2f, 0); left.transform.localScale = new Vector3(0.7f, PathH, 1);
        var right = Visuals.MakeSprite("RoadRight", board, Visuals.Square, road, 1f, 0);
        right.transform.position = new Vector3(PathRight, (PathTop + PathBottom) / 2f, 0); right.transform.localScale = new Vector3(0.7f, PathH, 1);
        // 성벽 안 칸
        var wall = Visuals.MakeSprite("Wall", board, Visuals.Square, new Color(0.45f, 0.45f, 0.5f), 1f, 0);
        wall.transform.position = new Vector3(0, 1f, 0); wall.transform.localScale = new Vector3(6.4f, 3.4f, 1);
        for (int x = 0; x < GameConfig.GridCols; x++)
        for (int y = 0; y < GameConfig.GridRows; y++)
        {
            var c = Visuals.MakeSprite("Cell", board, Visuals.Square, new Color(0.25f, 0.27f, 0.3f), 0.94f, 1);
            c.transform.position = CellPos(new Vector2Int(x, y));
        }
    }

    void NewGame()
    {
        foreach (var e in enemies) if (e != null) Destroy(e.gameObject);
        enemies.Clear();
        for (int x = 0; x < GameConfig.GridCols; x++)
        for (int y = 0; y < GameConfig.GridRows; y++)
            if (grid[x, y] != null) { Destroy(grid[x, y].gameObject); grid[x, y] = null; }

        coins = GameConfig.StartCoins;
        summonCount = 0; kills = 0; wave = 0; boss = null;
        enemyLimit = GameConfig.EnemyLimit;
        rareChance = GameConfig.BaseRareChance;
        lowUpgrade = highUpgrade = luckLevel = 0;
        physicalBonus = magicBonus = attackSpeedBonus = summonDiscount = coinBonus = slowBonus = bossBonus = luckyMerge = 0f;
        chosenBuffs.Clear();
        dragged = null;
        state = State.Playing;
        Time.timeScale = fast ? 2f : 1f;
        StartWave(1);
    }

    void StartWave(int w)
    {
        wave = w;
        spawnedThisWave = 0;
        spawnTimer = 0f;
        bool bossWave = wave % 10 == 0;
        waveTimeLeft = bossWave ? GameConfig.BossWaveDuration : GameConfig.WaveDuration;
        if (bossWave)
        {
            boss = SpawnEnemy(GameConfig.BossHp(wave), GameConfig.EnemySpeed(wave) * 0.6f, true);
            ShowToast($"보스 등장! {GameConfig.BossWaveDuration:0}초 안에 잡으세요");
        }
        else ShowToast($"웨이브 {wave}");
    }

    Enemy SpawnEnemy(float hp, float speed, bool isBoss)
    {
        var go = new GameObject(isBoss ? "Boss" : "Enemy");
        var e = go.AddComponent<Enemy>();
        e.Init(hp, speed, isBoss);
        enemies.Add(e);
        return e;
    }

    // ---------- 매 프레임 ----------
    void Update()
    {
        FitCamera();
        if (state != State.Playing) return;

        HandleInput();

        bool bossWave = wave % 10 == 0;
        if (!bossWave && spawnedThisWave < GameConfig.EnemiesPerWave)
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnEnemy(GameConfig.EnemyHp(wave), GameConfig.EnemySpeed(wave), false);
                spawnedThisWave++;
                spawnTimer = GameConfig.SpawnWindow / GameConfig.EnemiesPerWave;
            }
        }

        if (enemies.Count > enemyLimit) { Lose("적이 너무 많아졌어요"); return; }

        waveTimeLeft -= Time.deltaTime;
        if (waveTimeLeft <= 0f) EndWave();
    }

    void EndWave()
    {
        if (wave % 10 == 0 && boss != null) { Lose("보스를 시간 안에 잡지 못했어요"); return; }
        if (wave >= GameConfig.TotalWaves) { Win(); return; }
        if (wave % GameConfig.BuffEveryWaves == 0) OfferBuffs();
        StartWave(wave + 1);
    }

    void OfferBuffs()
    {
        var all = new List<BuffKind>((BuffKind[])System.Enum.GetValues(typeof(BuffKind)));
        offer = new BuffKind[3];
        for (int i = 0; i < 3; i++)
        {
            int k = Random.Range(0, all.Count);
            offer[i] = all[k];
            all.RemoveAt(k);
        }
        state = State.ChoosingBuff;
        Time.timeScale = 0f;
    }

    void ChooseBuff(BuffKind b)
    {
        chosenBuffs.Add(b);
        switch (b)
        {
            case BuffKind.PhysicalDamage: physicalBonus += 0.3f; break;
            case BuffKind.MagicDamage: magicBonus += 0.3f; break;
            case BuffKind.AttackSpeed: attackSpeedBonus += 0.2f; break;
            case BuffKind.CheaperSummon: summonDiscount = Mathf.Min(0.6f, summonDiscount + 0.2f); break;
            case BuffKind.LuckyMerge: luckyMerge += 0.15f; break;
            case BuffKind.MoreCoins: coinBonus += 0.5f; break;
            case BuffKind.SlowEnemies: slowBonus = Mathf.Min(0.5f, slowBonus + 0.15f); break;
            case BuffKind.BossDamage: bossBonus += 0.5f; break;
            case BuffKind.InstantCoins: coins += 150; break;
            case BuffKind.BiggerLimit: enemyLimit += 20; break;
        }
        state = State.Playing;
        Time.timeScale = fast ? 2f : 1f;
    }

    void Win() { state = State.Won; Time.timeScale = 0f; }
    void Lose(string why) { state = State.Lost; toast = why; Time.timeScale = 0f; }

    public void OnEnemyKilled(Enemy e)
    {
        enemies.Remove(e);
        kills++;
        int reward = e.isBoss ? GameConfig.BossReward : GameConfig.KillReward(wave);
        AddCoins(Mathf.RoundToInt(reward * (1f + coinBonus)), e.isBoss ? e.transform.position : (Vector3?)null);
        if (e == boss)
        {
            boss = null;
            ShowToast("보스 처치!");
            waveTimeLeft = Mathf.Min(waveTimeLeft, 3f);
        }
        Destroy(e.gameObject);
    }

    public void AddCoins(int amount, Vector3? at)
    {
        coins += amount;
        if (at.HasValue)
            floats.Add(new FloatText { pos = at.Value, text = "+" + amount, until = Time.unscaledTime + 0.8f, color = new Color(1f, 0.85f, 0.2f) });
    }

    // ---------- 소환과 합성 ----------
    void Summon()
    {
        int cost = SummonCost;
        if (coins < cost) { ShowToast("코인이 부족해요"); return; }
        var empty = new List<Vector2Int>();
        for (int x = 0; x < GameConfig.GridCols; x++)
        for (int y = 0; y < GameConfig.GridRows; y++)
            if (grid[x, y] == null) empty.Add(new Vector2Int(x, y));
        if (empty.Count == 0) { ShowToast("빈 칸이 없어요. 같은 유닛끼리 합쳐보세요"); return; }

        coins -= cost;
        summonCount++;
        int grade = Random.value < rareChance ? 1 : 0;
        PlaceUnit(RandomKind(), grade, empty[Random.Range(0, empty.Count)]);
    }

    static UnitKind RandomKind() => (UnitKind)Random.Range(0, GameConfig.Units.Length);

    void PlaceUnit(UnitKind kind, int grade, Vector2Int c)
    {
        var go = new GameObject("Unit");
        var u = go.AddComponent<Unit>();
        u.Init(kind, grade, c);
        grid[c.x, c.y] = u;
    }

    void HandleInput()
    {
        Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition); w.z = 0f;

        if (Input.GetMouseButtonDown(0) && WorldToCell(w, out var c) && grid[c.x, c.y] != null)
        {
            dragged = grid[c.x, c.y];
            dragFrom = c;
            pressPos = w;
            dragged.SetDragging(true);
        }

        if (dragged == null) return;

        if (Input.GetMouseButton(0))
        {
            dragged.transform.position = w;
            return;
        }

        // 손을 뗐을 때
        var u = dragged;
        dragged = null;
        u.SetDragging(false);
        if (WorldToCell(w, out var to) && to != dragFrom)
        {
            var other = grid[to.x, to.y];
            if (other != null && other.kind == u.kind && other.grade == u.grade && u.grade < GameConfig.MaxGrade)
            {
                Merge(u, other, to);
                return;
            }
            // 빈 칸이면 이동, 다른 유닛이면 자리 바꾸기
            grid[dragFrom.x, dragFrom.y] = other;
            if (other != null) { other.cell = dragFrom; other.transform.position = CellPos(dragFrom); }
            grid[to.x, to.y] = u;
            u.cell = to;
        }
        u.transform.position = CellPos(u.cell);
    }

    void Merge(Unit a, Unit b, Vector2Int at)
    {
        int newGrade = a.grade + 1;
        if (newGrade < GameConfig.MaxGrade && Random.value < luckyMerge) { newGrade++; ShowToast("행운! 2등급 상승"); }
        grid[a.cell.x, a.cell.y] = null;
        grid[at.x, at.y] = null;
        Destroy(a.gameObject);
        Destroy(b.gameObject);
        PlaceUnit(RandomKind(), newGrade, at);
        floats.Add(new FloatText { pos = CellPos(at), text = GameConfig.GradeNames[newGrade] + "!", until = Time.unscaledTime + 0.9f, color = GameConfig.GradeColors[newGrade] });
    }

    void ShowToast(string t) { toast = t; toastUntil = Time.unscaledTime + 2f; }

    // ---------- 카메라 ----------
    void FitCamera()
    {
        // 판 전체(가로 9, 세로 16)가 어떤 화면 비율에서도 보이게 맞춘다.
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        cam.orthographicSize = Mathf.Max(8f, 4.6f / aspect);
        cam.transform.position = new Vector3(0f, 1f, -10f);
    }

    // ---------- 화면 UI ----------
    void MakeStyles()
    {
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, alignment = TextAnchor.MiddleLeft };
        label.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        big = new GUIStyle(label) { fontSize = 40, alignment = TextAnchor.MiddleCenter };
        cell = new GUIStyle(label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 20, wordWrap = true };
    }

    void OnGUI()
    {
        MakeStyles();
        float scale = Screen.height / 960f;
        float W = Screen.width / scale;   // 기준 해상도 기준 가로 폭
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        // 유닛 글자와 떠오르는 숫자 (월드 좌표 → 화면)
        for (int x = 0; x < GameConfig.GridCols; x++)
        for (int y = 0; y < GameConfig.GridRows; y++)
        {
            var u = grid[x, y];
            if (u == null) continue;
            Vector2 p = ToGui(u.transform.position, scale);
            cell.normal.textColor = Color.black;
            GUI.Label(new Rect(p.x - 30, p.y - 30, 60, 60), u.Def.letter + "\n" + (u.grade + 1), cell);
        }
        floats.RemoveAll(f => Time.unscaledTime > f.until);
        foreach (var f in floats)
        {
            Vector2 p = ToGui(f.pos, scale);
            small.normal.textColor = f.color;
            GUI.Label(new Rect(p.x - 60, p.y - 40, 120, 30), f.text, small);
        }
        small.normal.textColor = Color.white;

        // 상단 정보
        float cx = W / 2f;
        GUI.Label(new Rect(cx - 250, 20, 250, 36), $"웨이브 {wave}/{GameConfig.TotalWaves}", label);
        GUI.Label(new Rect(cx + 20, 20, 240, 36), $"남은 시간 {Mathf.CeilToInt(Mathf.Max(0, waveTimeLeft))}초", label);
        GUI.Label(new Rect(cx - 250, 60, 250, 36), $"코인 {coins}", label);
        GUI.Label(new Rect(cx + 20, 60, 240, 36), $"적 {enemies.Count}/{enemyLimit}", label);
        Bar(new Rect(cx - 250, 104, 500, 10), (float)enemies.Count / enemyLimit, new Color(0.9f, 0.3f, 0.3f));
        if (boss != null)
        {
            GUI.Label(new Rect(cx - 250, 122, 500, 30), "보스 체력", small);
            Bar(new Rect(cx - 250, 152, 500, 14), boss.hp / boss.maxHp, new Color(0.6f, 0.2f, 0.8f));
        }
        if (chosenBuffs.Count > 0)
        {
            var names = new List<string>();
            foreach (var b in chosenBuffs) names.Add(BuffInfo.Title(b));
            GUI.Label(new Rect(cx - 250, 180, 500, 60), "버프: " + string.Join(", ", names), small);
        }
        if (Time.unscaledTime < toastUntil && state == State.Playing)
            GUI.Label(new Rect(cx - 250, 250, 500, 50), toast, big);

        // 하단 버튼
        if (state == State.Playing)
        {
            if (GUI.Button(new Rect(cx - 250, 690, 500, 90), $"소환  ({SummonCost} 코인)", button)) Summon();

            int lowCost = GameConfig.UpgradeCost(lowUpgrade), highCost = GameConfig.UpgradeCost(highUpgrade), luckCost = GameConfig.LuckCost(luckLevel);
            if (GUI.Button(new Rect(cx - 250, 795, 160, 80), $"일반·희귀 강화\nLv{lowUpgrade} ({lowCost})", button) && Pay(lowCost)) lowUpgrade++;
            if (GUI.Button(new Rect(cx - 80, 795, 160, 80), $"영웅·전설 강화\nLv{highUpgrade} ({highCost})", button) && Pay(highCost)) highUpgrade++;
            if (GUI.Button(new Rect(cx + 90, 795, 160, 80), $"행운 {Mathf.RoundToInt(rareChance * 100)}%\n({luckCost})", button) && luckLevel < 6 && Pay(luckCost))
            {
                luckLevel++; rareChance += GameConfig.LuckStep;
            }
            if (GUI.Button(new Rect(cx - 250, 890, 160, 50), fast ? "속도 x2" : "속도 x1", button))
            {
                fast = !fast; Time.timeScale = fast ? 2f : 1f;
            }
            GUI.Label(new Rect(cx - 80, 890, 330, 50), "같은 유닛 2개를 끌어서 겹치면 합성!", small);
        }

        // 버프 선택
        if (state == State.ChoosingBuff)
        {
            Dim(W);
            GUI.Label(new Rect(cx - 250, 220, 500, 60), "버프 카드를 하나 고르세요", big);
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(cx - 220, 320 + i * 130, 440, 110), BuffInfo.Title(offer[i]), button)) ChooseBuff(offer[i]);
        }

        if (state == State.Won || state == State.Lost)
        {
            Dim(W);
            GUI.Label(new Rect(cx - 250, 280, 500, 70), state == State.Won ? "승리!" : "패배", big);
            string detail = state == State.Won ? "30웨이브를 모두 막아냈어요" : toast;
            GUI.Label(new Rect(cx - 250, 360, 500, 90), $"{detail}\n도달 웨이브 {wave} · 처치 {kills}", small);
            if (GUI.Button(new Rect(cx - 150, 480, 300, 90), "다시 하기", button)) NewGame();
        }

        GUI.matrix = old;
    }

    bool Pay(int cost)
    {
        if (coins < cost) { ShowToast("코인이 부족해요"); return false; }
        coins -= cost;
        return true;
    }

    Vector2 ToGui(Vector3 world, float scale)
    {
        Vector3 s = cam.WorldToScreenPoint(world);
        return new Vector2(s.x / scale, (Screen.height - s.y) / scale);
    }

    void Bar(Rect r, float t, Color c)
    {
        var prev = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(r, white);
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), white);
        GUI.color = prev;
    }

    void Dim(float W)
    {
        var prev = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.7f);
        GUI.DrawTexture(new Rect(0, 0, W, 960), white);
        GUI.color = prev;
    }
}
