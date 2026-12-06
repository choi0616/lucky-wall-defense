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
    int speed = 1;          // 게임 속도 1~3배
    Unit selected;          // 정보창에 보여줄 유닛
    bool showHelp;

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
    const float PathLeft = -3.8f, PathRight = 3.8f, PathBottom = -1.05f, PathTop = 3.05f;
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

    const float GridX0 = -(GameConfig.GridCols - 1) * GameConfig.Cell / 2f;   // 맨 왼쪽 칸 중심
    const float GridY0 = 1f - (GameConfig.GridRows - 1) * GameConfig.Cell / 2f; // 맨 아래 칸 중심
    public static Vector3 CellPos(Vector2Int c) => new Vector3(GridX0 + c.x * GameConfig.Cell, GridY0 + c.y * GameConfig.Cell, 0f);

    static bool WorldToCell(Vector3 w, out Vector2Int c)
    {
        float fx = (w.x - GridX0) / GameConfig.Cell, fy = (w.y - GridY0) / GameConfig.Cell;
        int x = Mathf.RoundToInt(fx), y = Mathf.RoundToInt(fy);
        c = new Vector2Int(x, y);
        return x >= 0 && x < GameConfig.GridCols && y >= 0 && y < GameConfig.GridRows
               && Mathf.Abs(fx - x) <= 0.5f && Mathf.Abs(fy - y) <= 0.5f;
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
        rangeRing = Visuals.MakeSprite("Range", null, IconFactory.RangeRing, Color.white, 1f, 9);
        rangeRing.enabled = false;
        NewGame();
    }

    void BuildBoard()
    {
        var board = new GameObject("Board").transform;
        // 길
        Color road = new Color(0.36f, 0.30f, 0.24f);
        const float RoadW = 0.6f;
        var top = Visuals.MakeSprite("RoadTop", board, Visuals.Square, road, 1f, 0);
        top.transform.position = new Vector3(0, PathTop, 0); top.transform.localScale = new Vector3(PathW + RoadW, RoadW, 1);
        var bottom = Visuals.MakeSprite("RoadBottom", board, Visuals.Square, road, 1f, 0);
        bottom.transform.position = new Vector3(0, PathBottom, 0); bottom.transform.localScale = new Vector3(PathW + RoadW, RoadW, 1);
        var left = Visuals.MakeSprite("RoadLeft", board, Visuals.Square, road, 1f, 0);
        left.transform.position = new Vector3(PathLeft, (PathTop + PathBottom) / 2f, 0); left.transform.localScale = new Vector3(RoadW, PathH, 1);
        var right = Visuals.MakeSprite("RoadRight", board, Visuals.Square, road, 1f, 0);
        right.transform.position = new Vector3(PathRight, (PathTop + PathBottom) / 2f, 0); right.transform.localScale = new Vector3(RoadW, PathH, 1);
        // 성벽 안 칸
        var wall = Visuals.MakeSprite("Wall", board, Visuals.Square, new Color(0.45f, 0.45f, 0.5f), 1f, 0);
        wall.transform.position = new Vector3(0, 1f, 0);
        wall.transform.localScale = new Vector3(GameConfig.GridCols * GameConfig.Cell + 0.25f, GameConfig.GridRows * GameConfig.Cell + 0.25f, 1);
        for (int x = 0; x < GameConfig.GridCols; x++)
        for (int y = 0; y < GameConfig.GridRows; y++)
        {
            var c = Visuals.MakeSprite("Cell", board, Visuals.Square, new Color(0.25f, 0.27f, 0.3f), GameConfig.Cell * 0.92f, 1);
            c.transform.position = CellPos(new Vector2Int(x, y));
        }
    }

    SpriteRenderer rangeRing;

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
        Time.timeScale = speed;
        selected = null; showHelp = false;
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
            ShowToast($"보스 {GameConfig.MobFor(wave).name} 등장! {GameConfig.BossWaveDuration:0}초 안에 잡으세요");
        }
        else ShowToast($"웨이브 {wave}: {GameConfig.MobFor(wave).name} (HP {GameConfig.EnemyHp(wave):N0})");
    }

    Enemy SpawnEnemy(float hp, float speed, bool isBoss)
    {
        var go = new GameObject(isBoss ? "Boss" : "Enemy");
        var e = go.AddComponent<Enemy>();
        e.Init(hp, speed, isBoss, GameConfig.MobFor(wave));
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
        Time.timeScale = speed;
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

        if (showHelp) return;
        if (Input.GetMouseButtonDown(0) && WorldToCell(w, out var c0) && grid[c0.x, c0.y] == null) Select(null);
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
        bool isTap = (w - pressPos).magnitude < 0.3f;
        if (isTap)
        {
            Select(u);
            u.transform.position = CellPos(u.cell);
            return;
        }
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

    void Select(Unit u)
    {
        if (selected != null) selected.SetSelected(false);
        selected = u;
        if (u != null) u.SetSelected(true);
    }

    void LateUpdate()
    {
        // 선택한 유닛의 사거리 원
        bool show = selected != null && selected.Def.range > 0f;
        rangeRing.enabled = show;
        if (show)
        {
            rangeRing.transform.position = selected.transform.position;
            rangeRing.transform.localScale = Vector3.one * selected.Def.range * 2f;
            var c = selected.Def.color; c.a = 0.9f; rangeRing.color = c;
        }
    }

    void Sell(Unit u)
    {
        int value = GameConfig.SellValue(u.grade);
        coins += value;
        floats.Add(new FloatText { pos = u.transform.position, text = "+" + value, until = Time.unscaledTime + 0.8f, color = new Color(1f, 0.85f, 0.2f) });
        grid[u.cell.x, u.cell.y] = null;
        Destroy(u.gameObject);
        selected = null;
    }

    void Merge(Unit a, Unit b, Vector2Int at)
    {
        if (selected == a || selected == b) selected = null;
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
        label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
        label.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        big = new GUIStyle(label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        cell = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 19, wordWrap = true };
        panel = new GUIStyle(label) { fontSize = 18, alignment = TextAnchor.UpperLeft, wordWrap = true };
    }

    GUIStyle panel;

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    static string GradeTag(int g) => $"<color=#{Hex(GameConfig.GradeColors[g])}>{GameConfig.GradeNames[g]}</color>";

    void OnGUI()
    {
        MakeStyles();
        float scale = Screen.height / 960f;
        float W = Screen.width / scale;   // 기준 해상도 기준 가로 폭
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float cx = W / 2f;

        floats.RemoveAll(f => Time.unscaledTime > f.until);
        foreach (var f in floats)
        {
            Vector2 p = ToGui(f.pos, scale);
            small.normal.textColor = f.color;
            GUI.Label(new Rect(p.x - 60, p.y - 40, 120, 30), f.text, small);
        }
        small.normal.textColor = Color.white;

        // 상단 정보
        GUI.Label(new Rect(cx - 250, 14, 250, 34), $"웨이브 {wave}/{GameConfig.TotalWaves}", label);
        GUI.Label(new Rect(cx + 20, 14, 240, 34), $"남은 시간 {Mathf.CeilToInt(Mathf.Max(0, waveTimeLeft))}초", label);
        GUI.Label(new Rect(cx - 250, 50, 250, 34), $"코인 {coins}", label);
        GUI.Label(new Rect(cx + 20, 50, 240, 34), $"적 {enemies.Count}/{enemyLimit}", label);
        Bar(new Rect(cx - 250, 90, 500, 10), (float)enemies.Count / enemyLimit, new Color(0.9f, 0.3f, 0.3f));
        float yTop = 108;
        if (boss != null)
        {
            GUI.Label(new Rect(cx - 250, yTop, 500, 24), $"{boss.mobName} 체력 {Mathf.CeilToInt(boss.hp):N0} / {boss.maxHp:N0}", small);
            Bar(new Rect(cx - 250, yTop + 24, 500, 12), boss.hp / boss.maxHp, new Color(0.6f, 0.2f, 0.8f));
            yTop += 42;
        }
        // 이번 웨이브 몹
        var mob = GameConfig.MobFor(wave);
        GUI.Label(new Rect(cx - 250, yTop, 500, 24),
            wave % 10 == 0 ? $"보스 웨이브: {mob.name}" : $"몹: {mob.name}  HP {GameConfig.EnemyHp(wave):N0}  속도 {GameConfig.EnemySpeed(wave) * EnemySpeedMultiplier:0.0}", small);
        yTop += 26;
        // 등급 안내
        small.richText = true;
        GUI.Label(new Rect(cx - 250, yTop, 500, 26),
            $"등급  {GradeTag(0)} ★ → {GradeTag(1)} ★★ → {GradeTag(2)} ★★★ → {GradeTag(3)} ★★★★", small);
        yTop += 28;
        if (chosenBuffs.Count > 0)
        {
            var names = new List<string>();
            foreach (var b in chosenBuffs) names.Add(BuffInfo.Short(b));
            string txt = "버프: " + string.Join(" · ", names);
            float h = small.CalcHeight(new GUIContent(txt), 500);
            GUI.Label(new Rect(cx - 250, yTop, 500, h), txt, small);
            yTop += h + 4;
        }
        if (Time.unscaledTime < toastUntil && state == State.Playing)
        {
            float h = big.CalcHeight(new GUIContent(toast), 500);
            GUI.Label(new Rect(cx - 250, Mathf.Max(yTop, 250 - h / 2f), 500, h), toast, big);
        }

        // 하단: 유닛 정보창 또는 버튼
        if (state == State.Playing && selected != null) DrawUnitPanel(cx);
        else if (state == State.Playing) DrawButtons(cx);

        if (showHelp) DrawHelp(W, cx);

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

    void DrawButtons(float cx)
    {
        if (GUI.Button(new Rect(cx - 250, 680, 500, 84), $"소환  ({SummonCost} 코인)", button)) Summon();

        int lowCost = GameConfig.UpgradeCost(lowUpgrade), highCost = GameConfig.UpgradeCost(highUpgrade), luckCost = GameConfig.LuckCost(luckLevel);
        if (GUI.Button(new Rect(cx - 250, 774, 160, 84), $"일반·희귀 피해\n+15%  Lv{lowUpgrade}\n({lowCost})", button) && Pay(lowCost)) lowUpgrade++;
        if (GUI.Button(new Rect(cx - 80, 774, 160, 84), $"영웅·전설 피해\n+15%  Lv{highUpgrade}\n({highCost})", button) && Pay(highCost)) highUpgrade++;
        int pct = Mathf.RoundToInt(rareChance * 100), next = Mathf.RoundToInt((rareChance + GameConfig.LuckStep) * 100);
        string luckText = luckLevel < 6 ? $"행운: 희귀 소환\n{pct}% → {next}%\n({luckCost})" : $"행운: 희귀 소환\n{pct}% (최대)";
        if (GUI.Button(new Rect(cx + 90, 774, 160, 84), luckText, button) && luckLevel < 6 && Pay(luckCost))
        {
            luckLevel++; rareChance += GameConfig.LuckStep;
        }
        if (GUI.Button(new Rect(cx - 250, 870, 110, 56), $"속도 x{speed}", button))
        {
            speed = speed % 3 + 1; Time.timeScale = speed;
        }
        if (GUI.Button(new Rect(cx - 130, 870, 110, 56), "도움말", button)) { showHelp = true; Time.timeScale = 0f; }
        GUI.Label(new Rect(cx - 10, 866, 260, 64), "같은 유닛 2개를 끌어 겹치면 합성\n유닛을 탭하면 정보·판매", small);
    }

    public float BaseDamage(Unit u) => u.Def.damage * Mathf.Pow(GameConfig.GradeMultiplier, u.grade);

    void DrawUnitPanel(float cx)
    {
        var u = selected;
        var d = u.Def;
        var prevColor = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.72f);
        GUI.DrawTexture(new Rect(cx - 262, 640, 524, 314), white);
        GUI.color = prevColor;

        panel.richText = true;
        panel.fontSize = 23;
        GUI.Label(new Rect(cx - 245, 648, 490, 32), $"{d.name}  {GradeTag(u.grade)} {new string('★', u.grade + 1)}", panel);
        panel.fontSize = 16;
        GUI.Label(new Rect(cx - 245, 680, 490, 44), d.desc, panel);

        // 능력치: "기본 + 강화·버프로 늘어난 양"
        const string G = "<color=#7CFF8A>";
        var lines = new List<string>();
        float cell = GameConfig.Cell;
        if (d.damage > 0f)
        {
            float baseDmg = BaseDamage(u), total = DamageFor(u);
            float baseCd = d.cooldown, cd = d.cooldown / AttackSpeedMultiplier;
            lines.Add($"공격력: {baseDmg:0.#} {G}+ {total - baseDmg:0.#}</color>   ({(d.physical ? "물리" : "마법")})");
            lines.Add($"공격 속도: 초당 {1f / baseCd:0.00}회 {G}+ {1f / cd - 1f / baseCd:0.00}</color>  (간격 {cd:0.00}초)");
            lines.Add($"사거리: {d.range / cell:0.#}칸");
            switch (u.kind)
            {
                case UnitKind.Archer: lines.Add("대상: 가장 앞서 간 적 1마리"); break;
                case UnitKind.Axe: lines.Add($"스플래시: 반경 {d.range / cell:0.#}칸 안의 모든 적에게 {total:0.#}"); break;
                case UnitKind.Fire: lines.Add($"화상: 3초 동안 초당 {total * 0.5f:0.#} (총 {total * 1.5f:0.#})"); break;
                case UnitKind.Ice: lines.Add($"둔화: 이동속도 -{35 + 5 * u.grade}%, 1.5초"); break;
                case UnitKind.Lightning: lines.Add($"연쇄: 최대 {3 + u.grade}마리, 2번째부터 {total * 0.7f:0.#} (튕김 {2.2f / cell:0.#}칸)"); break;
                case UnitKind.Sniper: lines.Add("대상: 사거리 안에서 체력이 가장 많은 적(보스 우선)"); break;
            }
            float dps = total / cd * (u.kind == UnitKind.Fire ? 2.5f : 1f);
            lines.Add($"초당 피해(1마리 기준): 약 {dps:0}");
        }
        else if (u.kind == UnitKind.Merchant)
        {
            lines.Add($"수입: 5초마다 코인 {Mathf.RoundToInt(3f * Mathf.Pow(2.5f, u.grade))}");
            lines.Add("공격하지 않아요. 칸을 차지하니 판매 타이밍을 잘 고르세요.");
        }
        else
        {
            lines.Add($"버프: 주변 8칸 유닛 공격력 +{Mathf.RoundToInt((0.15f + 0.1f * u.grade) * 100)}%");
            lines.Add($"범위: 바로 옆과 대각선 칸 (반경 약 {1.5f:0.#}칸)");
        }
        int up = u.grade <= 1 ? lowUpgrade : highUpgrade;
        lines.Add($"강화 Lv{up} (+{up * 15}%), 버프·드러머 효과는 {G}초록 숫자</color>에 포함");
        string mergeInfo = u.grade < GameConfig.MaxGrade
            ? $"같은 {d.name} {GradeTag(u.grade)} 2개 → 랜덤 {GradeTag(u.grade + 1)}"
            : "최고 등급이라 더 합성할 수 없어요.";
        lines.Add(mergeInfo);

        GUI.Label(new Rect(cx - 245, 724, 490, 160), string.Join("\n", lines), panel);

        int value = GameConfig.SellValue(u.grade);
        if (GUI.Button(new Rect(cx - 245, 890, 235, 56), $"판매 (+{value} 코인)", button)) Sell(u);
        if (GUI.Button(new Rect(cx + 10, 890, 235, 56), "닫기", button)) Select(null);
    }

    void DrawHelp(float W, float cx)
    {
        Dim(W);
        panel.richText = true;
        panel.fontSize = 19;
        string help =
            "<b>목표</b>  성벽 둘레를 도는 적이 100마리를 넘지 않게 막으면서 30웨이브를 버티세요. 10·20·30웨이브엔 보스가 나오고, 45초 안에 못 잡으면 져요.\n\n" +
            "<b>소환</b>  코인으로 랜덤 유닛을 뽑아요. 대부분 일반, 가끔 희귀가 나와요. 소환할수록 비용이 올라요.\n\n" +
            $"<b>합성과 등급</b>  같은 종류·같은 등급 유닛 2개를 끌어 겹치면 한 등급 위의 랜덤 유닛이 돼요. {GradeTag(0)} → {GradeTag(1)} → {GradeTag(2)} → {GradeTag(3)} 순서이고, 별 개수가 등급이에요. 등급이 하나 오를 때마다 피해가 약 2.4배가 돼요.\n\n" +
            "<b>강화</b>  일반·희귀 또는 영웅·전설 유닛 전체의 피해를 15%씩 올려요.\n\n" +
            "<b>행운</b>  소환할 때 희귀 유닛이 나올 확률을 5%씩 올려요(최대 6번).\n\n" +
            "<b>판매</b>  칸이 꽉 차면 유닛을 탭해서 팔고 자리를 비우세요.\n\n" +
            "<b>버프 카드</b>  5웨이브마다 3장 중 1장을 골라 이번 판을 강하게 만들어요.";
        float h = panel.CalcHeight(new GUIContent(help), 480);
        GUI.Label(new Rect(cx - 240, 60, 480, h), help, panel);
        if (GUI.Button(new Rect(cx - 120, Mathf.Min(860, 80 + h), 240, 70), "닫기", button)) { showHelp = false; Time.timeScale = speed; }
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
