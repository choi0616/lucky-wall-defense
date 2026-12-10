using System.Collections.Generic;
using UnityEngine;

// 화면 UI (IMGUI). 가로 540 기준의 가상 좌표로 그리고 화면 크기에 맞게 늘린다.
public partial class Hud : MonoBehaviour
{
    public const float W = 540f;
    public const float TopBar = 150f;
    public static float H => W * Screen.height / Mathf.Max(1, Screen.width);
    static float S => Screen.width / W;
    public static float PanelTop => TopBar + (BoardView.TopWorld - BoardView.BottomWorld) * 60f;

    enum Modal { None, Recipes, Guild, Help, Codex, Units, Shop, Quit, Luck, Quest, Dungeon, Items, ItemCodex }
    Modal modal = Modal.None;
    Vector2 scroll;
    int codexTier;

    GameManager gm;
    Font font;
    Texture2D round, white, band;
    GUIStyle box, btn, txt, panel;
    readonly Dictionary<int, GUIStyle> sized = new Dictionary<int, GUIStyle>();

    static readonly Color Gold = new Color(1f, 0.84f, 0.35f);
    static readonly Color Jade = new Color(0.45f, 0.95f, 0.85f);
    static readonly Color Panel = new Color(0.1f, 0.09f, 0.08f, 0.92f);
    static readonly Color Ink = new Color(0.16f, 0.13f, 0.1f, 0.96f);
    static readonly Color Red = new Color(0.85f, 0.28f, 0.22f);
    static readonly Color Green = new Color(0.3f, 0.7f, 0.35f);
    static readonly Color Blue = new Color(0.25f, 0.5f, 0.85f);
    static readonly Color Purple = new Color(0.55f, 0.35f, 0.8f);
    // 일반·희귀·에픽·전설·신화·초월
    static readonly Color[] TierColor = { new Color(0.85f, 0.8f, 0.72f), new Color(0.45f, 0.75f, 1f), new Color(0.8f, 0.55f, 1f), new Color(1f, 0.82f, 0.3f), new Color(1f, 0.45f, 0.35f), new Color(0.6f, 1f, 0.95f) };

    void Awake()
    {
        gm = GetComponent<GameManager>();
        font = Resources.Load<Font>("GameFont");
        white = Texture2D.whiteTexture;
        round = MakeRound(32, 10);
        band = Art.Tex("ui_dancheong", true);
    }

    static Texture2D MakeRound(int size, float r)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (size - r)));
            float dy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (size - r)));
            float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
            float a = Mathf.Clamp01(0.5f - d);
            // 위쪽이 약간 밝은 그라데이션
            float g = Mathf.Lerp(0.82f, 1f, y / (float)size);
            px[y * size + x] = new Color(g, g, g, a);
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    void InitStyles()
    {
        if (box != null) return;
        // 그림(Resources/Art/ui_*)이 있으면 쓰고, 없으면 코드로 만든 둥근 상자를 쓴다
        var boxTex = Art.Tex("ui_box") ?? round;
        var btnTex = Art.Tex("ui_button") ?? round;
        var panelTex = Art.Tex("ui_panel");
        box = new GUIStyle { normal = { background = boxTex }, border = boxTex == round ? new RectOffset(11, 11, 11, 11) : new RectOffset(9, 9, 9, 9) };
        btn = new GUIStyle { normal = { background = btnTex }, border = btnTex == round ? new RectOffset(11, 11, 11, 11) : new RectOffset(18, 18, 18, 18),
            font = font, fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true, padding = new RectOffset(4, 4, 2, 4) };
        btn.normal.textColor = btn.hover.textColor = btn.active.textColor = Color.white;
        btn.hover.background = btnTex; btn.active.background = btnTex;
        if (panelTex != null) panel = new GUIStyle { normal = { background = panelTex }, border = new RectOffset(32, 32, 32, 32) };
        txt = new GUIStyle { font = font, fontSize = 18, richText = true, wordWrap = true, alignment = TextAnchor.UpperLeft };
        txt.normal.textColor = Color.white;
    }

    // 글자가 상자 안에 다 들어가는 가장 큰 글자 크기
    int Fit(string text, float width, int max, int min = 8, bool bold = true)
    {
        var gc = new GUIContent(text);
        for (int s = max; s > min; s--)
            if (T(s, TextAnchor.MiddleCenter, bold).CalcSize(gc).x <= width) return s;
        return min;
    }

    // 창 안을 손가락(마우스)으로 끌어서 스크롤. 스크롤바는 숨긴다
    bool dragging, dragMoved;
    Vector2 dragStart; float dragScroll0;
    Vector2 BeginScroll(Rect view, Vector2 sc, Rect content)
    {
        var e = Event.current;
        float max = Mathf.Max(0f, content.height - view.height);
        if (e.type == EventType.MouseDown && view.Contains(e.mousePosition)) { dragging = true; dragMoved = false; dragStart = e.mousePosition; dragScroll0 = sc.y; }
        else if (e.type == EventType.MouseDrag && dragging)
        {
            float dy = e.mousePosition.y - dragStart.y;
            if (Mathf.Abs(dy) > 8f) dragMoved = true;
            if (dragMoved) sc.y = Mathf.Clamp(dragScroll0 - dy, 0f, max);
        }
        else if (e.type == EventType.MouseUp) dragging = false;
        sc.y = Mathf.Clamp(sc.y, 0f, max);
        return GUI.BeginScrollView(view, sc, content, false, false, GUIStyle.none, GUIStyle.none);
    }

    GUIStyle T(int size, TextAnchor a = TextAnchor.UpperLeft, bool bold = false)
    {
        int key = size * 100 + (int)a * 2 + (bold ? 1 : 0);
        if (!sized.TryGetValue(key, out var s))
        {
            s = new GUIStyle(txt) { fontSize = size, alignment = a, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            sized[key] = s;
        }
        return s;
    }

    // ---------- 좌표 변환 ----------
    public static Vector2 ScreenToVirtual(Vector3 screen) => new Vector2(screen.x / S, (Screen.height - screen.y) / S);

    Vector2 WorldToVirtual(Vector3 w)
    {
        var sp = Camera.main.WorldToScreenPoint(w);
        return ScreenToVirtual(sp);
    }

    public bool BlocksPointer(Vector2 gp)
    {
        if (modal != Modal.None || gm.state != GameManager.State.Playing) return true;
        if (QuestBtnRect.Contains(gp)) return true;
        return gp.y < TopBar || gp.y > PanelTop;
    }

    // ---------- 그리기 도구 ----------
    void Box(Rect r, Color c)
    {
        var old = GUI.backgroundColor;
        // 크고 어두운 상자(창·정보판)는 옻칠 + 금테 판넬로 그린다
        if (panel != null && r.width >= 180f && r.height >= 90f && c.r + c.g + c.b < 0.75f)
        {
            GUI.backgroundColor = new Color(1f, 1f, 1f, c.a);
            GUI.Box(r, GUIContent.none, panel);
        }
        else
        {
            GUI.backgroundColor = c;
            GUI.Box(r, GUIContent.none, box);
        }
        GUI.backgroundColor = old;
    }

    // 위·아래 바 배경: 판넬 + 단청 띠
    void BarBack(Rect r, float bandY)
    {
        if (panel == null)
        {
            Fill(new Rect(0, Mathf.Max(0, r.y), W, r.height), new Color(0.07f, 0.06f, 0.05f, 0.94f));
            Fill(new Rect(0, bandY, W, 3), new Color(0.55f, 0.4f, 0.2f));
            return;
        }
        var old = GUI.backgroundColor;
        GUI.backgroundColor = Color.white;
        GUI.Box(r, GUIContent.none, panel);
        GUI.backgroundColor = old;
        if (band != null)
        {
            var br = new Rect(0, bandY - 7, W, 14);
            Fill(new Rect(br.x, br.y - 1, br.width, br.height + 2), new Color(0.05f, 0.04f, 0.03f));
            GUI.DrawTextureWithTexCoords(br, band, new Rect(0, 0, br.width / (band.width * br.height / band.height), 1));
        }
    }

    void Fill(Rect r, Color c)
    {
        var old = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    bool Button(Rect r, string text, Color c, bool enabled = true, int size = 20)
    {
        var old = GUI.backgroundColor;
        bool oldEnabled = GUI.enabled;
        GUI.backgroundColor = enabled ? c : new Color(0.3f, 0.3f, 0.3f, 0.9f);
        GUI.enabled = enabled && oldEnabled;
        btn.fontSize = size;
        bool hit = GUI.Button(r, text, btn);
        GUI.enabled = oldEnabled;
        GUI.backgroundColor = old;
        return hit && enabled && !dragMoved;   // 끌어서 스크롤한 손가락을 뗄 때는 버튼이 눌리지 않게
    }

    void Label(Rect r, string text, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, bool bold = false, bool shadow = false)
    {
        var st = T(size, a, bold);
        if (shadow)
        {
            st.normal.textColor = new Color(0, 0, 0, 0.85f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, st);
        }
        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    void Bar(Rect r, float k, Color c)
    {
        Box(r, new Color(0, 0, 0, 0.6f));
        if (k > 0f) Box(new Rect(r.x + 2, r.y + 2, Mathf.Max(r.height - 4, (r.width - 4) * Mathf.Clamp01(k)), r.height - 4), c);
    }

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    static string Col(string s, Color c) => "<color=#" + Hex(c) + ">" + s + "</color>";

    // ---------- 메인 ----------
    void OnGUI()
    {
        if (!GameDB.Loaded) return;
        // 새로 누르기 시작하면 '끌어서 스크롤 중' 표시를 지운다(창을 닫은 뒤 버튼이 안 눌리던 문제)
        if (Event.current.type == EventType.MouseDown) { dragMoved = false; dragging = false; }
        InitStyles();
        GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1f));

        if (gm.state == GameManager.State.Title)
        {
            DrawTitle();
            if (modal == Modal.Help) DrawHelp();
            else if (modal == Modal.Codex) DrawCodex();
            else if (modal == Modal.Units) DrawUnits();
            else if (modal == Modal.Shop) DrawShop();
            else if (modal == Modal.Dungeon) DrawDungeon();
            else if (modal == Modal.Items) DrawItems();
            else if (modal == Modal.ItemCodex) DrawItemCodex();
            return;
        }

        DrawWorldLabels();
        bool hudEn = GUI.enabled;
        GUI.enabled = modal == Modal.None;   // 창이 떠 있으면 뒤 버튼은 눌리지 않게(바깥 누르면 창 닫힘)
        DrawTop();
        DrawBottom();
        GUI.enabled = hudEn;
        DrawToast();

        if (gm.state == GameManager.State.Trading) DrawTrade();
        else if (modal == Modal.Recipes) DrawRecipes();
        else if (modal == Modal.Guild) DrawGuild();
        else if (modal == Modal.Help) DrawHelp();
        else if (modal == Modal.Codex) DrawCodex();
        else if (modal == Modal.Quit) DrawQuit();
        else if (modal == Modal.Luck) DrawLuck();
        else if (modal == Modal.Quest) DrawQuests();

        if (gm.state == GameManager.State.Won || gm.state == GameManager.State.Lost) DrawResult();
    }

    // ---------- 판 위 글자 ----------
    void DrawWorldLabels()
    {
        foreach (var u in gm.Grid.All())
        {
            var p = WorldToVirtual(u.transform.position + new Vector3(0, -0.4f, 0));
            bool merge = gm.Units.CanMerge(u);
            // 칸 너비에 맞춰 이름표 크기와 글자 크기를 정한다(긴 이름도 칸을 넘지 않게)
            float cellW = Mathf.Abs(WorldToVirtual(u.transform.position + Vector3.right * BoardLayout.Cell * 0.5f).x - p.x) * 2f;
            string n = u.data.name.Replace("각성 ", "각").Replace("개량된 ", "").Replace("신수", "").Replace("고용", "");
            float boxW = Mathf.Min(cellW * 0.94f, 68f);
            int fs = Fit(n, boxW - 8f, 13);
            var r = new Rect(p.x - boxW / 2f, p.y - 9, boxW, 18);
            Box(r, merge ? new Color(0.2f, 0.6f, 0.25f, 0.9f) : new Color(0, 0, 0, 0.6f));
            Label(r, n, fs, TierColor[(int)u.data.Tier], TextAnchor.MiddleCenter, true);
        }

        foreach (var m in gm.Monsters)
        {
            if (m == null || !m.Alive) continue;
            var p = WorldToVirtual(m.transform.position);
            float off = m.boss ? 52 : 24;
            Label(new Rect(p.x - 30, p.y - off - 16, 26, 16), m.grade.ToString(), 13, Color.white, TextAnchor.MiddleCenter, true, true);
            if (m.boss) Label(new Rect(p.x - 100, p.y + 34, 200, 20), m.bossName, 15, Gold, TextAnchor.MiddleCenter, true, true);
            if (m.bonus) Label(new Rect(p.x - 100, p.y + 26, 200, 20), m.bossName + " " + Mathf.CeilToInt(gm.Waves.BonusLeft) + "초", 14, Gold, TextAnchor.MiddleCenter, true, true);
        }

        float now = Time.unscaledTime;
        foreach (var f in gm.Floats)
        {
            float k = (now - f.born) / f.life;
            var p = WorldToVirtual(f.pos + Vector3.up * k * 0.6f);
            var c = f.color; c.a = 1f - k * k;
            Label(new Rect(p.x - 100, p.y - 12, 200, 24), f.text, Mathf.RoundToInt(17 * f.scale), c, TextAnchor.MiddleCenter, true, true);
        }
    }

    // ---------- 위쪽 정보 ----------
    void DrawTop()
    {
        BarBack(new Rect(-40, -40, W + 80, TopBar + 36), TopBar - 4);
        var w = gm.Waves;
        var diffC = GameDB.Hex(gm.Difficulty.color);

        Label(new Rect(14, 8, 200, 34), "웨이브 " + w.Wave + Col("/" + WaveManager.LastWave, new Color(0.7f, 0.7f, 0.7f)), 26, Color.white, TextAnchor.MiddleLeft, true);
        Label(new Rect(14, 40, 200, 20), gm.InDungeon ? "던전 · " + Meta.DungeonNames[gm.DungeonType] + " " + gm.DungeonLevel + "단계" : gm.Difficulty.level + "단계 " + gm.Difficulty.name, 14, gm.InDungeon ? Jade : diffC, TextAnchor.MiddleLeft, true);

        string timer = w.BossWave ? Col("보스 제한 " + Mathf.CeilToInt(Mathf.Max(0, w.TimeLeft)) + "초", new Color(1f, 0.5f, 0.4f))
                                  : "다음 웨이브 " + Mathf.CeilToInt(Mathf.Max(0, w.TimeLeft)) + "초";
        Label(new Rect(160, 8, 150, 34), timer, 17, Color.white, TextAnchor.MiddleCenter, true);

        if (Button(new Rect(W - 228, 10, 52, 44), "나가기", new Color(0.55f, 0.22f, 0.18f), true, 14)) modal = Modal.Quit;
        if (Button(new Rect(W - 172, 10, 52, 44), gm.Paused ? "계속" : "멈춤", new Color(0.35f, 0.3f, 0.25f), true, 15)) gm.TogglePause();
        if (Button(new Rect(W - 114, 10, 50, 44), "x" + gm.Speed, new Color(0.35f, 0.3f, 0.25f), true, 18)) gm.SetSpeed(gm.Speed % 3 + 1);
        if (Button(new Rect(W - 58, 10, 46, 44), "?", new Color(0.35f, 0.3f, 0.25f), true, 20)) modal = Modal.Help;

        // 몬스터 수
        int limit = gm.Difficulty.monsterLimit;
        float k = gm.Monsters.Count / (float)limit;
        Color mc = k < 0.5f ? Green : k < 0.8f ? new Color(0.9f, 0.7f, 0.2f) : Red;
        Bar(new Rect(14, 64, W - 28, 26), k, mc);
        Label(new Rect(14, 64, W - 28, 26), "몬스터 " + (gm.Monsters.Count - (gm.Waves.Bonus != null ? 1 : 0)) + " / " + limit, 15, Color.white, TextAnchor.MiddleCenter, true, true);

        // 자원
        Chip(new Rect(14, 98, 160, 42), "코인", gm.Coins.ToString(), Gold);
        if (Time.unscaledTime - gm.InterestAt < 2.5f)
            Label(new Rect(14, 138, 160, 20), "이자 +" + gm.LastInterest, 14, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleCenter, true, true);
        Chip(new Rect(182, 98, 130, 42), "신수석", gm.Stones.ToString(), Jade);
        Chip(new Rect(320, 98, 206, 42), "인구", gm.Grid.Population + " / " + gm.Grid.Capacity, new Color(0.8f, 0.85f, 1f));

        // 보스 체력
        var b = w.Boss;
        bool bossBar = b != null && b.Alive;
        if (bossBar)
        {
            Box(new Rect(40, TopBar + 6, W - 80, 30), new Color(0, 0, 0, 0.7f));
            Bar(new Rect(44, TopBar + 10, W - 88, 22), b.hp / b.maxHp, new Color(0.85f, 0.2f, 0.2f));
            Label(new Rect(44, TopBar + 10, W - 88, 22), b.bossName + " (" + b.grade + "등급)  " + CombatSystem.Fmt(b.hp), 14, Color.white, TextAnchor.MiddleCenter, true, true);
        }

        DrawQuestButton(bossBar);

        // 보물 도깨비 소환 버튼 (5웨이브부터)
        if (w.BonusUnlocked)
        {
            var br = new Rect(W - 156, TopBar + (bossBar ? 42 : 8), 144, 50);
            string lv = "Lv." + w.BonusLevel;
            if (w.Bonus != null)
                Button(br, "보물 도깨비 " + lv + "\n" + Col("사냥 중 " + Mathf.CeilToInt(w.BonusLeft) + "초", Gold), new Color(0.5f, 0.4f, 0.15f), false, 14);
            else if (w.BonusCooldown > 0f)
            {
                int sec = Mathf.CeilToInt(w.BonusCooldown);
                Button(br, "다음 도깨비 " + lv + "\n" + (sec / 60) + ":" + (sec % 60).ToString("00"), new Color(0.3f, 0.3f, 0.3f), false, 14);
            }
            else
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
                if (Button(br, "보물 도깨비 " + lv + "\n" + Col("소환 · 신수석 +" + w.BonusStonesFor(w.BonusLevel), new Color(0.75f, 1f, 0.9f)),
                           new Color(0.85f * pulse, 0.65f * pulse, 0.15f), true, 14))
                    w.SummonBonus();
            }
        }
    }

    void Chip(Rect r, string name, string value, Color c)
    {
        Box(r, new Color(0.2f, 0.17f, 0.13f, 0.95f));
        Label(new Rect(r.x + 10, r.y, 70, r.height), name, 14, new Color(0.8f, 0.75f, 0.65f), TextAnchor.MiddleLeft);
        Label(new Rect(r.x, r.y, r.width - 12, r.height), value, 21, c, TextAnchor.MiddleRight, true);
    }

    // ---------- 아래쪽: 선택 정보 + 버튼 ----------
    void DrawBottom()
    {
        float top = PanelTop;
        float h = H;
        BarBack(new Rect(-40, top + 4, W + 80, h - top + 40), top + 4);

        float btnH = 84f;
        float by = h - btnH - 14f;
        var infoRect = new Rect(12, top + 10, W - 24, by - top - 20);
        if (gm.Selected != null) DrawUnitInfo(gm.Selected, infoRect);
        else DrawHint(infoRect);

        // 조합
        int ready = gm.Units.ReadyRecipeCount();
        if (Button(new Rect(12, by, 104, btnH), "조합" + (ready > 0 ? "\n" + Col(ready + "개 가능", Gold) : "\n" + Col("신화 강림", new Color(0.8f, 0.8f, 0.8f))), ready > 0 ? Purple : new Color(0.32f, 0.25f, 0.4f), true, 18))
        { modal = Modal.Recipes; scroll = Vector2.zero; }

        // 소환
        int cost = gm.Units.SummonCost;
        bool can = gm.Coins >= cost && !gm.Grid.IsFull;
        if (Button(new Rect(124, by, 176, btnH), "소환\n" + Col("코인 " + cost, Gold), can ? new Color(0.8f, 0.45f, 0.15f) : new Color(0.45f, 0.32f, 0.2f), true, 24))
        {
            var err = gm.Units.Summon();
            if (err != null) gm.Toast(err);
        }

        // 상단
        // 운수(신수석 뽑기·도박)
        if (Button(new Rect(308, by, 106, btnH), "운수\n" + Col("신수석", new Color(0.75f, 1f, 0.9f)), new Color(0.18f, 0.45f, 0.38f), true, 18)) { modal = Modal.Luck; luckMsg = null; }

        if (Button(new Rect(422, by, 106, btnH), "상단\n" + Col("강화", new Color(0.8f, 0.8f, 0.8f)), Blue, true, 18)) { modal = Modal.Guild; scroll = Vector2.zero; }
    }

    void DrawHint(Rect r)
    {
        Box(r, Ink);
        string s = "유닛을 누르면 정보·합성·판매, 끌면 자리 이동.\n" +
                   "같은 유닛 3기 → 상위 장수로 " + Col("합성", Gold) + "!\n" +
                   "재료와 신수석이 모이면 " + Col("조합", new Color(0.85f, 0.6f, 1f)) + "으로 신수 강림.\n" +
                   "소환 확률 희귀 " + (gm.Units.HighSummonChance * 100).ToString("0.#") + "% · 에픽 " + (gm.Units.EliteSummonChance * 100).ToString("0.#") + "%  ·  처치 " + gm.Waves.Kills;
        Label(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20), s, 16, new Color(0.9f, 0.86f, 0.78f));
        if (Button(new Rect(r.xMax - 96, r.yMax - 44, 86, 36), "도감", new Color(0.35f, 0.3f, 0.25f), true, 16)) { modal = Modal.Codex; scroll = Vector2.zero; }
    }

    void DrawUnitInfo(Unit u, Rect r)
    {
        var d = u.data;
        Box(r, Ink);
        Color tc = TierColor[(int)d.Tier];
        Label(new Rect(r.x + 18, r.y + 12, 300, 30), d.name, 24, tc, TextAnchor.MiddleLeft, true);
        Label(new Rect(r.x + 18, r.y + 42, 330, 20), GameDB.TierName(d.Tier) + " · " + d.category + " · " + d.nation + " · Lv." + Meta.Level(d.id), 14, new Color(0.75f, 0.7f, 0.62f), TextAnchor.MiddleLeft);

        float dmg = gm.DamageFor(u);
        string lines = "공격 " + Col(CombatSystem.Fmt(dmg), Gold) + "  ·  " + d.interval.ToString("0.0#") + "초  ·  사거리 " + d.range.ToString("0.0") + "\n" +
                       AttackText(d) + CCText(d.cc) + "\n";
        if (d.skill != null && d.skill.chance > 0f)
            lines += Col("스킬 ", new Color(1f, 0.85f, 0.5f)) + d.skill.name + " (" + Mathf.RoundToInt(d.skill.chance * 100) + "%)" + SkillText(d.skill) + "\n";
        lines += Col(d.desc, new Color(0.78f, 0.78f, 0.78f));
        string uses = UsedIn(d.id);
        if (uses != null) lines += "\n" + Col("조합 재료: " + uses, new Color(0.85f, 0.65f, 1f));
        Label(new Rect(r.x + 18, r.y + 64, r.width - 154, r.height - 72), lines, 14, Color.white);

        float bx = r.xMax - 128;
        if (UnitManager.Mergeable(d))
        {
            int n = gm.Units.CountOf(d.id);
            if (Button(new Rect(bx, r.y + 12, 116, 60), "합성\n" + Col(n + "/3", n >= 3 ? Gold : new Color(0.75f, 0.75f, 0.75f)), Green, n >= 3, 18))
            {
                gm.Selected = gm.Units.Merge(u);
                return;
            }
        }
        else Label(new Rect(bx, r.y + 12, 116, 60), "합성 불가\n(조합 재료)", 13, new Color(0.7f, 0.7f, 0.7f), TextAnchor.MiddleCenter);

        if (Button(new Rect(bx, r.y + 80, 116, 48), "판매 +" + gm.Units.SellPrice(u), new Color(0.5f, 0.3f, 0.25f), true, 15))
        {
            gm.Units.Sell(u);
            gm.Selected = null;
            return;
        }
        if (Button(new Rect(bx, r.y + 136, 116, 40), "닫기", new Color(0.3f, 0.28f, 0.25f), true, 15)) gm.Selected = null;
    }

    static string AttackText(UnitData d)
    {
        switch (d.Attack)
        {
            case AttackType.Splash: return "범위 공격";
            case AttackType.Chain: return d.chain + "연쇄 공격";
            case AttackType.Line: return "직선 관통";
        }
        return d.Target == Targeting.Strongest ? "강한 적 저격" : "단일 공격";
    }

    static string CCText(CCEffect c)
    {
        if (c == null || c.IsNone) return "";
        return " · " + GameDB.CCName(c.Type) + " " + Mathf.RoundToInt(c.chance * 100) + "% (" + GameDB.ClassName(GameDB.ClassOf(c.Type)) + " CC)";
    }

    static string SkillText(SkillData s)
    {
        string t = "";
        if (s.radius > 0f) t += " 광역";
        t += " x" + s.damageMul.ToString("0.#");
        if (s.cc != null && !s.cc.IsNone) t += " " + GameDB.CCName(s.cc.Type);
        if (s.armorBreak > 0f) t += " 방깎";
        return t;
    }

    static string UsedIn(string id)
    {
        var list = new List<string>();
        var d = GameDB.Unit(id);
        foreach (var r in GameDB.Recipes)
            foreach (var m in r.materials)
                if (m == id || (m == GameDB.AnyGeneral && d.Tier == UnitTier.General))
                {
                    string n = GameDB.Unit(r.result).name;
                    if (!list.Contains(n)) list.Add(n);
                }
        return list.Count == 0 ? null : string.Join(", ", list);
    }

    void DrawToast()
    {
        if (string.IsNullOrEmpty(gm.ToastText) || Time.unscaledTime > gm.ToastUntil) return;
        var r = new Rect(30, TopBar + 44, W - 60, 44);
        Box(r, new Color(0, 0, 0, 0.8f));
        Label(r, gm.ToastText, 17, Color.white, TextAnchor.MiddleCenter, true);
    }

    // ---------- 창 공통 ----------
    Rect Window(string title, out bool close)
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
        var r = new Rect(16, 70, W - 32, H - 140);
        // 창 바깥을 누르면 닫힘
        var ev = Event.current;
        bool outside = ev.type == EventType.MouseDown && !r.Contains(ev.mousePosition);
        if (outside) ev.Use();
        Box(r, new Color(0.17f, 0.14f, 0.11f, 0.98f));
        Box(new Rect(r.x, r.y, r.width, 56), new Color(0.45f, 0.32f, 0.17f));
        Label(new Rect(r.x + 18, r.y, r.width, 56), title, 22, Color.white, TextAnchor.MiddleLeft, true);
        close = Button(new Rect(r.xMax - 64, r.y + 8, 54, 40), "닫기", new Color(0.3f, 0.22f, 0.15f), true, 15) || outside;
        return new Rect(r.x + 10, r.y + 64, r.width - 20, r.height - 74);
    }

    // ---------- 조합 ----------
    void DrawRecipes()
    {
        var area = Window("조합 · 신수석 " + gm.Stones + "개", out bool close);
        if (close) { modal = Modal.None; return; }
        const float rowH = 114f;
        var avail = new List<RecipeData>();
        foreach (var rc in GameDB.Recipes) if (UnitManager.Available(rc)) avail.Add(rc);
        scroll = BeginScroll(area, scroll, new Rect(0, 0, area.width - 20, rowH * avail.Count + 40));
        float y = 0;
        Label(new Rect(8, 0, area.width - 36, 34), "보유한 유닛의 조합만 보여요. 새 신수·사천왕은 홈 화면 상점의 뽑기로 얻어요.", 13, new Color(0.8f, 0.75f, 0.65f), TextAnchor.MiddleLeft);
        y += 40;
        foreach (var rcp in avail)
        {
            var res = GameDB.Unit(rcp.result);
            var row = new Rect(0, y, area.width - 20, rowH - 8);
            bool ok = gm.Units.CanCombine(rcp);
            Box(row, ok ? new Color(0.3f, 0.22f, 0.38f) : new Color(0.12f, 0.1f, 0.09f));
            Label(new Rect(18, y + 12, 320, 28), res.name + "  " + Col(res.category, new Color(0.8f, 0.7f, 1f)), 20, TierColor[(int)res.Tier], TextAnchor.MiddleLeft, true);

            var mats = new List<string>();
            var have = new List<Unit>();
            foreach (var id in rcp.materials)
            {
                if (id == GameDB.AnyGeneral) continue;
                var mu = Find(u => u.data.id == id, have);
                if (mu != null) have.Add(mu);
                bool own = Meta.Owns(id);
                mats.Add(Col(GameDB.Unit(id).name + (own ? "" : "(미보유)"), mu != null ? new Color(0.5f, 1f, 0.5f) : own ? new Color(0.65f, 0.6f, 0.55f) : new Color(1f, 0.45f, 0.4f)));
            }
            foreach (var id in rcp.materials)
            {
                if (id != GameDB.AnyGeneral) continue;
                var mu = Find(u => u.data.Tier == UnitTier.General, have);
                if (mu != null) have.Add(mu);
                mats.Add(Col("아무 1차 장수", mu != null ? new Color(0.5f, 1f, 0.5f) : new Color(0.65f, 0.6f, 0.55f)));
            }
            string stones = Col("신수석 " + rcp.stones, gm.Stones >= rcp.stones ? Jade : new Color(0.65f, 0.6f, 0.55f));
            string credit = rcp.credit > 0 ? "  ·  " + Col("신용등급 " + rcp.credit + " 이상", UnitManager.CreditOk(rcp) ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.55f, 0.45f)) : "";
            Label(new Rect(18, y + 42, row.width - 140, 64), string.Join(" + ", mats) + " + " + stones + credit, 15, Color.white);
            if (Button(new Rect(row.width - 120, y + 26, 100, 58), "강림", Gold * 0.85f, ok, 20))
            {
                var made = gm.Units.Combine(rcp);
                if (made != null) { gm.Selected = made; modal = Modal.None; }
            }
            y += rowH;
        }
        GUI.EndScrollView();
    }

    Unit Find(System.Predicate<Unit> match, List<Unit> exclude)
    {
        foreach (var u in gm.Grid.All()) if (!exclude.Contains(u) && match(u)) return u;
        return null;
    }

    // ---------- 상단 ----------
    void DrawGuild()
    {
        var area = Window("상단 본거지 · 코인 " + gm.Coins, out bool close);
        if (close) { modal = Modal.None; return; }
        float y = area.y;
        foreach (var up in GameDB.Upgrades)
        {
            var row = new Rect(area.x, y, area.width, 104);
            Box(row, new Color(0.12f, 0.1f, 0.09f));
            int lv = gm.Guild.Level(up.id);
            Label(new Rect(row.x + 18, y + 12, 300, 28), up.name + "  " + Col("Lv " + lv + "/" + up.maxLevel, Gold), 20, Color.white, TextAnchor.MiddleLeft, true);
            Label(new Rect(row.x + 18, y + 42, row.width - 164, 56), up.desc + "\n" + Col(GuildNow(up.id), new Color(0.7f, 0.9f, 1f)), 15, new Color(0.85f, 0.82f, 0.75f));
            bool max = gm.Guild.IsMax(up);
            int cost = gm.Guild.Cost(up);
            if (Button(new Rect(row.xMax - 136, y + 22, 124, 60), max ? "최고" : "강화\n" + Col("코인 " + cost, Gold), Blue, !max && gm.Coins >= cost, 18))
            {
                var err = gm.Guild.TryUpgrade(up);
                if (err != null) gm.Toast(err);
            }
            y += 112;
        }
    }

    string GuildNow(string id)
    {
        switch (id)
        {
            case "train_merc": return "현재 용병 공격력 x" + gm.Guild.DamageMul(UnitTier.Mercenary).ToString("0.00");
            case "train_general": return "현재 장수 공격력 x" + gm.Guild.DamageMul(UnitTier.General).ToString("0.00");
            case "train_mythic": return "현재 신화 공격력 x" + gm.Guild.DamageMul(UnitTier.Mythic).ToString("0.00");
            case "credit": return "현재 소환 확률 희귀 " + (gm.Units.HighSummonChance * 100f).ToString("0.#") + "% · 에픽 " + (gm.Units.EliteSummonChance * 100f).ToString("0.#") + "%";
            case "inn": return "현재 최대 인구 " + gm.Guild.Capacity;
        }
        return "";
    }

    // ---------- 보부상 ----------
    void DrawTrade()
    {
        var t = gm.Trade;
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
        var r = new Rect(16, 60, W - 32, H - 120);
        Box(r, new Color(0.2f, 0.15f, 0.1f, 0.98f));
        Box(new Rect(r.x, r.y, r.width, 60), new Color(0.6f, 0.4f, 0.15f));
        Label(new Rect(r.x + 18, r.y, r.width, 60), t.SettleOnly ? "보부상의 마지막 정산" : "보부상 도착!", 24, Color.white, TextAnchor.MiddleLeft, true);
        Label(new Rect(r.x, r.y, r.width - 18, 60), Mathf.CeilToInt(Mathf.Max(0, t.TimeLeft)) + "초", 22, Gold, TextAnchor.MiddleRight, true);

        float y = r.y + 70;
        Label(new Rect(r.x + 16, y, r.width - 32, 24), "코인 " + Col(gm.Coins.ToString(), Gold) + "   ·   누적 무역 손익 " + Col((t.TotalProfit >= 0 ? "+" : "") + t.TotalProfit, t.TotalProfit >= 0 ? Green * 1.4f : Red * 1.3f), 17, Color.white, TextAnchor.MiddleLeft, true);
        y += 32;

        // 정산 결과
        if (t.lastResults.Count > 0)
        {
            Label(new Rect(r.x + 16, y, 300, 24), "지난 물건 시세 정산", 17, new Color(1f, 0.85f, 0.6f), TextAnchor.MiddleLeft, true);
            y += 28;
            foreach (var s in t.lastResults)
            {
                Color oc = s.outcome.multiplier > 1.01f ? new Color(1f, 0.4f, 0.3f) : s.outcome.multiplier < 0.99f ? new Color(0.45f, 0.65f, 1f) : Color.white;
                Label(new Rect(r.x + 24, y, r.width - 48, 26), s.good.name + " " + s.qty + "개  " + Col(s.outcome.label + " x" + s.outcome.multiplier.ToString("0.#"), oc) + "   " + s.paid + " → " + Col(s.payout.ToString(), Gold), 16, Color.white, TextAnchor.MiddleLeft, true);
                y += 28;
            }
            y += 6;
        }
        else if (!t.SettleOnly)
        {
            Label(new Rect(r.x + 16, y, r.width - 32, 44), "특산물을 사 두면 다음 보부상이 올 때 시세대로 팔아 줍니다. (보스 처치 후 10웨이브마다)", 15, new Color(0.85f, 0.8f, 0.7f));
            y += 50;
        }

        if (!t.SettleOnly)
        {
            foreach (var g in GameDB.Goods)
            {
                var row = new Rect(r.x + 10, y, r.width - 20, 116);
                Box(row, new Color(0.12f, 0.1f, 0.08f));
                Label(new Rect(row.x + 14, y + 6, 300, 28), g.name + "  " + Col("개당 " + g.price, Gold), 20, g.Tint, TextAnchor.MiddleLeft, true);
                Label(new Rect(row.x + 14, y + 34, row.width - 170, 22), g.risk, 14, new Color(0.85f, 0.8f, 0.7f), TextAnchor.MiddleLeft);
                string odds = "";
                float total = 0f; foreach (var o in g.outcomes) total += o.weight;
                foreach (var o in g.outcomes) odds += o.label + " x" + o.multiplier.ToString("0.#") + " (" + Mathf.RoundToInt(o.weight / total * 100) + "%)  ";
                Label(new Rect(row.x + 14, y + 58, row.width - 170, 22), odds, 13, new Color(0.7f, 0.85f, 1f), TextAnchor.MiddleLeft);
                Label(new Rect(row.x + 14, y + 84, 200, 22), "실은 수량 " + t.Owned(g) + "/" + g.maxBuy, 14, Color.white, TextAnchor.MiddleLeft, true);
                bool room = t.Owned(g) < g.maxBuy;
                if (Button(new Rect(row.xMax - 150, y + 12, 66, 92), "1개", new Color(0.55f, 0.4f, 0.15f), room && gm.Coins >= g.price, 16))
                { var e = t.Buy(g, 1); if (e != null) gm.Toast(e); }
                int canQty = Mathf.Min(g.maxBuy - t.Owned(g), gm.Coins / Mathf.Max(1, g.price));
                if (Button(new Rect(row.xMax - 78, y + 12, 66, 92), "최대\n" + Mathf.Max(0, canQty), new Color(0.7f, 0.3f, 0.15f), room && canQty > 0, 15))
                { var e = t.Buy(g, canQty); if (e != null) gm.Toast(e); }
                y += 124;
            }
        }

        if (Button(new Rect(r.x + 60, r.yMax - 74, r.width - 120, 60), t.SettleOnly ? "계속하기" : "출발하기 (다음 웨이브)", Green, true, 20)) gm.CloseTrade();
    }

    // ---------- 도움말 ----------
    void DrawHelp()
    {
        var area = Window("게임 방법", out bool close);
        if (close) { modal = Modal.None; return; }
        string s =
            Col("목표", Gold) + "  80웨이브 버티기. 10웨이브마다 보스.\n" +
            Col("패배", Red * 1.4f) + "  필드 몬스터가 " + gm.Difficulty.monsterLimit + "마리를 넘거나 보스 제한 시간 초과.\n\n" +
            Col("소환", Gold) + "  코인으로 용병 8종 중 하나. 신용등급이 높으면 1차 장수가 바로 나오기도 해요.\n" +
            Col("합성", Gold) + "  같은 유닛 3기 → 상위 장수 (용병→1차 장수→2차·개조·각성 장수). 이름표가 초록이면 합성 가능.\n" +
            Col("조합", Gold) + "  레시피 재료 + 신수석으로 신수·사천왕·흉수·명왕 강림. 신수석은 보스 처치(+3), 5의 배수 웨이브(+1), 보물 도깨비 사냥(5웨이브부터 위쪽 버튼으로 소환, 30초 안에 잡으면 단계만큼. 잡은 뒤 5분이 지나면 더 강한 다음 단계).\n\n" +
            Col("몬스터 등급 1~10", Gold) + "  등급이 높을수록 CC가 덜 통해요. 6등급부터 포박·기절 면역, 9등급부터 빙결 면역. 면역·저항이 뜨면 대신 '취약'(받는 피해 증가)과 방깎이 쌓여요.\n" +
            Col("연계", Gold) + "  둔화·기절·빙결·방깎 상태의 적은 더 아프게 맞아요. 치명타 유닛은 묶인 적에게, 쇄빙 유닛은 얼은 적에게 강해요.\n\n" +
            Col("보부상", Gold) + "  10~70웨이브 보스 뒤 15초. 인삼(안전)·비단(균형)·진주(도박)를 사 두면 다음 방문 때 시세대로 정산.\n" +
            Col("상단", Gold) + "  용병·장수·신화 훈련(공격력), 신용등급(고급 소환), 객잔 증축(인구수).\n\n" +
            Col("등급", Gold) + "  일반(용병) · 희귀(1차 장수) · 에픽(2차·개량·각성 장수) · 전설(신수·흉수) · 신화(사천왕·명왕) · 초월(각성 사천왕).\n" +
            Col("용병 창·상점", Gold) + "  게임이 끝나면 금전·옥을 받아요. 상점에서 조각을 사거나 옥으로 뽑기(새 유닛 획득). 용병 창에서 조각으로 레벨업하면 공격력이 오르고 5레벨마다 특수 능력(스킬 강화, 영웅·전설·신화 스킬)을 얻어요.\n\n" +
            Col("그림 실루엣: game-icons.net (CC BY 3.0) · 글꼴: Noto Sans KR (OFL)", new Color(0.6f, 0.6f, 0.6f));
        GUI.Label(new Rect(area.x + 8, area.y + 4, area.width - 16, area.height), s, T(16));
    }

    // ---------- 도감 ----------
    void DrawCodex()
    {
        var area = Window("유닛 도감", out bool close);
        if (close) { modal = Modal.None; return; }
        TierTabs(area);
        var list = GameDB.UnitsOfTier((UnitTier)codexTier);
        var view = new Rect(area.x, area.y + 48, area.width, area.height - 48);
        const float rowH = 124f;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, rowH * list.Count));
        float y = 0;
        foreach (var d in list)
        {
            Box(new Rect(0, y, view.width - 20, rowH - 6), new Color(0.12f, 0.1f, 0.09f));
            Label(new Rect(18, y + 12, view.width - 52, 26), d.name + "  " + Col(d.category + " · " + d.nation, new Color(0.75f, 0.7f, 0.62f)) + (Meta.Owns(d.id) ? "  Lv." + Meta.Level(d.id) : "  " + Col("미보유(뽑기)", Red)), 18, TierColor[(int)d.Tier], TextAnchor.MiddleLeft, true);
            string line = "공격 " + d.attack + " · " + AttackText(d) + CCText(d.cc);
            if (d.skill != null && d.skill.chance > 0f) line += "\n스킬 " + d.skill.name + SkillText(d.skill);
            var r = GameDB.RecipeFor(d.id);
            if (r != null)
            {
                var names = new List<string>();
                foreach (var m in r.materials) names.Add(m == GameDB.AnyGeneral ? "아무 1차 장수" : GameDB.Unit(m).name);
                line += "\n" + Col("레시피: " + string.Join(" + ", names) + " + 신수석 " + r.stones + (r.credit > 0 ? " · 신용등급 " + r.credit : ""), new Color(0.85f, 0.65f, 1f));
            }
            else line += "\n" + Col(d.desc, new Color(0.75f, 0.75f, 0.75f));
            Label(new Rect(18, y + 38, view.width - 56, rowH - 46), line, 13, Color.white);
            y += rowH;
        }
        GUI.EndScrollView();
    }

    // ---------- 첫 화면 ----------
    void DrawTitle()
    {
        Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.04f, 0.03f, 0.72f));
        float y = Mathf.Max(60f, H * 0.08f);
        Label(new Rect(0, y, W, 70), "운빨거상전", 56, Gold, TextAnchor.MiddleCenter, true, true);
        Label(new Rect(0, y + 72, W, 30), "소환 · 합성 · 조합 랜덤 디펜스", 18, new Color(0.9f, 0.85f, 0.75f), TextAnchor.MiddleCenter, false, true);
        y += 120;
        bool oldEn = GUI.enabled;
        GUI.enabled = modal == Modal.None;   // 창이 열려 있으면 뒤의 버튼은 눌리지 않게
        Label(new Rect(0, y, W, 28), "난이도를 고르세요", 18, Color.white, TextAnchor.MiddleCenter, true);
        y += 34;
        foreach (var d in GameDB.Difficulties)
        {
            var r = new Rect(40, y, W - 80, 80);
            int best = gm.Best(d.level);
            string bestText = best == 0 ? "" : best > 50 ? "  " + Col("클리어!", Gold) : "  최고 " + best + "웨이브";
            if (Button(r, "", GameDB.Hex(d.color) * 0.75f)) { modal = Modal.None; gm.NewGame(d.level - 1); }
            Label(new Rect(r.x + 18, r.y + 8, r.width - 36, 34), d.level + "단계  " + d.name + Col(bestText, new Color(1f, 1f, 0.8f)), 22, Color.white, TextAnchor.MiddleLeft, true, true);
            Label(new Rect(r.x + 18, r.y + 42, r.width - 36, 30), d.desc + "  (체력 x" + d.hpMul.ToString("0.#") + ")", 14, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleLeft, false, true);
            y += 88;
        }
        y += 6;
        float bw = (W - 90) / 2f;
        float tw3 = (W - 100) / 3f;
        if (Button(new Rect(40, y, tw3, 64), "용병\n" + Col("레벨업 · 장비", new Color(0.85f, 0.85f, 0.85f)), Blue, true, 19)) { modal = Modal.Units; scroll = Vector2.zero; selUnit = null; equipPick = false; }
        if (Button(new Rect(50 + tw3, y, tw3, 64), "아이템\n" + Col("보유 · 장착", new Color(0.85f, 0.85f, 0.85f)), new Color(0.6f, 0.42f, 0.12f), true, 19)) { modal = Modal.Items; scroll = Vector2.zero; selItem = null; }
        if (Button(new Rect(60 + 2 * tw3, y, tw3, 64), "상점\n" + Col("조각 · 뽑기", new Color(0.85f, 0.85f, 0.85f)), new Color(0.8f, 0.45f, 0.15f), true, 19)) { modal = Modal.Shop; scroll = Vector2.zero; pullShow = null; itemPullShow = null; }
        y += 72;
        if (Button(new Rect(40, y, tw3, 50), "게임 방법", new Color(0.35f, 0.3f, 0.25f), true, 17)) modal = Modal.Help;
        if (Button(new Rect(50 + tw3, y, tw3, 50), "유닛 도감", new Color(0.35f, 0.3f, 0.25f), true, 17)) { modal = Modal.Codex; scroll = Vector2.zero; }
        if (Button(new Rect(60 + 2 * tw3, y, tw3, 50), "아이템 도감", new Color(0.35f, 0.3f, 0.25f), true, 17)) { modal = Modal.ItemCodex; scroll = Vector2.zero; }
        y += 58;
        int left = 0;
        for (int i = 0; i < Meta.DungeonCount; i++) left += Meta.DungeonLeft(i);
        if (Button(new Rect(40, y, W - 80, 56), "일일 던전  " + Col("소환권 · 옥 · 금전  (남은 입장 " + left + ")", new Color(0.75f, 1f, 0.9f)), new Color(0.18f, 0.45f, 0.38f), true, 19)) modal = Modal.Dungeon;
        GUI.enabled = oldEn;
        Wallet(new Rect(W - 250, 10, 240, 34));
    }

    // ---------- 결과 ----------
    void DrawResult()
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.7f));
        var r = new Rect(40, H * 0.22f, W - 80, 400);
        bool win = gm.state == GameManager.State.Won;
        Box(r, new Color(0.18f, 0.14f, 0.1f, 0.98f));
        Label(new Rect(r.x, r.y + 20, r.width, 60), win ? "천하제일 거상!" : "상단 패배", 40, win ? Gold : new Color(1f, 0.5f, 0.4f), TextAnchor.MiddleCenter, true, true);
        string s = gm.EndReason + "\n\n" + gm.Difficulty.level + "단계 " + gm.Difficulty.name + "\n" +
                   "도달 웨이브 " + Col(gm.Waves.Wave.ToString(), Gold) + "  ·  처치 " + gm.Waves.Kills + "\n" +
                   "무역 손익 " + (gm.Trade.TotalProfit >= 0 ? "+" : "") + gm.Trade.TotalProfit + "\n\n" +
                   (gm.InDungeon ? "보상  " + Col(Meta.DungeonRewardText(gm.DungeonType, gm.DungeonPrize), Jade) + (gm.DungeonPrize != null && gm.DungeonPrize.first ? "\n" + Col("최초 돌파 보상 포함!", Gold) : "")
                                 : "보상  " + Col("금전 +" + gm.RewardGold, Gold) + "  ·  " + Col("옥 +" + gm.RewardJade, Jade));
        Label(new Rect(r.x + 20, r.y + 90, r.width - 40, 190), s, 18, Color.white, TextAnchor.UpperCenter);
        if (Button(new Rect(r.x + 20, r.yMax - 84, (r.width - 50) / 2f, 64), gm.InDungeon ? "던전 목록" : "다시 하기", Green, true, 20))
        {
            if (gm.InDungeon) { gm.ToTitle(); modal = Modal.Dungeon; }
            else gm.NewGame(gm.Difficulty.level - 1);
        }
        if (Button(new Rect(r.x + 30 + (r.width - 50) / 2f, r.yMax - 84, (r.width - 50) / 2f, 64), "처음으로", new Color(0.4f, 0.32f, 0.24f), true, 20)) gm.ToTitle();
    }
}
