using System.Collections.Generic;
using UnityEngine;

// 홈 화면의 용병 창(레벨업·특수 능력)과 상점(조각 판매·뽑기)
public partial class Hud
{
    UnitData selUnit;
    List<Meta.PullResult> pullShow;
    string metaMsg; float metaMsgUntil;

    void MetaToast(string s) { metaMsg = s; metaMsgUntil = Time.unscaledTime + 2.2f; }

    void Wallet(Rect r)
    {
        Box(r, new Color(0, 0, 0, 0.55f));
        Label(new Rect(r.x + 10, r.y, r.width - 20, r.height), Col("금전 ", new Color(0.85f, 0.8f, 0.7f)) + Col(Meta.Gold.ToString(), Gold) +
              "    " + Col("옥 ", new Color(0.85f, 0.8f, 0.7f)) + Col(Meta.Jade.ToString(), Jade), 16, Color.white, TextAnchor.MiddleRight, true);
    }

    void TierTabs(Rect area)
    {
        float w = area.width / 6f;
        for (int i = 0; i < 6; i++)
            if (Button(new Rect(area.x + i * w, area.y, w - 4, 40), GameDB.TierNames[i], codexTier == i ? TierColor[i] * 0.7f : new Color(0.3f, 0.25f, 0.2f), true, 15))
            { codexTier = i; scroll = Vector2.zero; }
    }

    // 용병 창: 전체 + 등급별 탭 (unitTab -1 = 전체)
    int unitTab = -1;
    bool pickMode;
    readonly HashSet<string> picked = new HashSet<string>();

    void UnitTabs(Rect area)
    {
        float w = area.width / 7f;
        for (int i = -1; i < 6; i++)
        {
            string name = i < 0 ? "전체" : GameDB.TierNames[i];
            Color c = unitTab == i ? (i < 0 ? new Color(0.6f, 0.45f, 0.2f) : TierColor[i] * 0.7f) : new Color(0.3f, 0.25f, 0.2f);
            if (Button(new Rect(area.x + (i + 1) * w, area.y, w - 4, 40), name, c, true, 15)) { unitTab = i; scroll = Vector2.zero; }
        }
    }

    List<UnitData> UnitTabList()
    {
        if (unitTab >= 0) return GameDB.UnitsOfTier((UnitTier)unitTab);
        var all = new List<UnitData>();
        for (int t = 5; t >= 0; t--) all.AddRange(GameDB.UnitsOfTier((UnitTier)t));
        // 보유한 유닛을 앞으로
        all.Sort((a, b) => (Meta.Owns(b.id) ? 1 : 0).CompareTo(Meta.Owns(a.id) ? 1 : 0));
        return all;
    }

    void Portrait(Rect r, UnitData d, bool dim)
    {
        var t = Art.Tex("unit_" + d.id);
        if (t == null) return;
        var old = GUI.color;
        GUI.color = dim ? new Color(0.15f, 0.15f, 0.18f, 1f) : Color.white;
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        GUI.color = old;
    }

    void MetaMessage(Rect area)
    {
        if (metaMsg == null || Time.unscaledTime > metaMsgUntil) return;
        var r = new Rect(area.x + 20, area.yMax - 60, area.width - 40, 44);
        Box(r, new Color(0, 0, 0, 0.85f));
        Label(r, metaMsg, 16, Color.white, TextAnchor.MiddleCenter, true);
    }

    // ---------- 용병 창 ----------
    void DrawUnits()
    {
        var area = Window("용병", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; pickMode = false; picked.Clear(); return; }
        if (selUnit != null) { DrawUnitDetail(area); MetaMessage(area); return; }
        UnitTabs(area);
        var list = UnitTabList();

        // 선택 일괄 레벨업
        float ay = area.y + 46;
        if (!pickMode)
        {
            int ready = 0;
            foreach (var d in GameDB.Units) if (Meta.CanLevelUp(d.id)) ready++;
            Label(new Rect(area.x + 4, ay, area.width - 300, 40), "레벨업 가능 " + Col(ready + "종", ready > 0 ? new Color(0.5f, 1f, 0.5f) : Color.white), 14, Color.white, TextAnchor.MiddleLeft, true);
            if (Button(new Rect(area.xMax - 290, ay, 136, 40), "자동 장착", new Color(0.6f, 0.42f, 0.12f), true, 16))
            {
                int n = Meta.AutoEquip();
                MetaToast(n > 0 ? n + "기 유닛에 아이템 자동 장착!" : "장착할 아이템이 없어요");
            }
            if (Button(new Rect(area.xMax - 148, ay, 148, 40), "선택 레벨업", Green, true, 16)) { pickMode = true; picked.Clear(); }
        }
        else
        {
            float bw = (area.width - 16) / 4f;
            if (Button(new Rect(area.x, ay, bw, 40), "가능한 것\n모두 선택", new Color(0.35f, 0.3f, 0.25f), true, 12))
            { foreach (var d in list) if (Meta.CanLevelUp(d.id)) picked.Add(d.id); }
            if (Button(new Rect(area.x + bw + 4, ay, bw, 40), "선택 해제", new Color(0.35f, 0.3f, 0.25f), picked.Count > 0, 14)) picked.Clear();
            if (Button(new Rect(area.x + 2 * (bw + 4), ay, bw + bw * 0.4f, 40), "일괄 레벨업 (" + picked.Count + ")", Green, picked.Count > 0, 14))
            {
                int n = Meta.LevelUpMany(picked);
                MetaToast(n > 0 ? picked.Count + "종 유닛, 총 " + n + "레벨 올렸어요!" : "조각이나 금전이 부족해요");
                if (n > 0) { picked.Clear(); pickMode = false; }
            }
            if (Button(new Rect(area.xMax - bw * 0.6f + 4, ay, bw * 0.6f - 4, 40), "취소", new Color(0.4f, 0.22f, 0.18f), true, 14)) { pickMode = false; picked.Clear(); }
        }

        var view = new Rect(area.x, area.y + 94, area.width, area.height - 94);
        const int cols = 3;
        float cw = (view.width - 20) / cols, ch = 176f;
        int rows = (list.Count + cols - 1) / cols;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, rows * ch + 8));
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            var c = new Rect((i % cols) * cw, (i / cols) * ch, cw - 6, ch - 6);
            bool own = Meta.Owns(d.id);
            bool sel = picked.Contains(d.id);
            if (Button(c, "", sel ? new Color(0.2f, 0.42f, 0.2f) : own ? new Color(0.22f, 0.18f, 0.14f) : new Color(0.12f, 0.11f, 0.1f), true, 14))
            {
                if (!pickMode) { selUnit = d; equipPick = false; }
                else if (own && Meta.Level(d.id) < Meta.MaxLevel) { if (sel) picked.Remove(d.id); else picked.Add(d.id); }
            }
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[(int)d.Tier]);
            Portrait(new Rect(c.x + 6, c.y + 6, c.width - 12, 104), d, !own);
            if (pickMode && own)
            {
                var cb = new Rect(c.x + 8, c.y + 10, 26, 26);
                Box(cb, sel ? new Color(0.3f, 0.8f, 0.3f) : new Color(0, 0, 0, 0.6f));
                if (sel) Label(cb, "V", 16, Color.white, TextAnchor.MiddleCenter, true);
            }
            Label(new Rect(c.x + 4, c.y + 110, c.width - 8, 24), d.name, Fit(d.name, c.width - 14, 16), TierColor[(int)d.Tier], TextAnchor.MiddleCenter, true, true);
            if (own)
            {
                int lv = Meta.Level(d.id), need = Meta.ShardsToLevel(lv), have = Meta.Shards(d.id);
                Label(new Rect(c.x + 6, c.y + 134, 50, 18), "Lv." + lv, 14, Color.white, TextAnchor.MiddleLeft, true);
                if (lv < Meta.MaxLevel)
                {
                    Bar(new Rect(c.x + 54, c.y + 136, c.width - 62, 16), have / (float)need, Meta.CanLevelUp(d.id) ? Green : Blue);
                    Label(new Rect(c.x + 54, c.y + 136, c.width - 62, 16), have + "/" + need, 11, Color.white, TextAnchor.MiddleCenter, true, true);
                }
                else Label(new Rect(c.x + 54, c.y + 134, c.width - 62, 18), "최고 레벨", 12, Gold, TextAnchor.MiddleCenter, true);
                if (Meta.CanLevelUp(d.id)) Label(new Rect(c.x, c.y + 150, c.width, 18), "레벨업 가능!", 12, new Color(0.5f, 1f, 0.5f), TextAnchor.MiddleCenter, true);
            }
            else Label(new Rect(c.x, c.y + 136, c.width, 30), "미보유\n상점 뽑기로 획득", 12, new Color(0.75f, 0.6f, 0.55f), TextAnchor.MiddleCenter, true);
        }
        GUI.EndScrollView();
        MetaMessage(area);
    }

    void DrawUnitDetail(Rect area)
    {
        var d = selUnit;
        bool own = Meta.Owns(d.id);
        int lv = Meta.Level(d.id);
        if (equipPick) { DrawEquipPicker(area, d); return; }
        if (Button(new Rect(area.x, area.y, 90, 40), "목록", new Color(0.35f, 0.3f, 0.25f), true, 15)) { selUnit = null; return; }
        Label(new Rect(area.x + 100, area.y, area.width - 100, 40), d.name + "  " + Col(GameDB.TierName(d.Tier) + " · " + d.category + " · " + d.nation, new Color(0.8f, 0.75f, 0.65f)),
              20, TierColor[(int)d.Tier], TextAnchor.MiddleLeft, true);
        float y = area.y + 48;
        Box(new Rect(area.x, y, 170, 200), new Color(0.12f, 0.1f, 0.09f));
        Portrait(new Rect(area.x + 5, y + 5, 160, 190), d, !own);

        float x = area.x + 182, w = area.width - 182;
        float atk = d.attack * Meta.AttackMul(d.id);
        string st = own ? "레벨 " + Col(lv + " / " + Meta.MaxLevel, Gold) : Col("미보유 · 상점 뽑기로 획득", Red);
        st += "\n공격력 " + Col(CombatSystem.Fmt(atk), Gold);
        if (own && lv < Meta.MaxLevel)
        {
            float next = d.attack * (1f + 0.06f * lv);
            st += Col("  → " + CombatSystem.Fmt(next), new Color(0.5f, 1f, 0.5f));
        }
        st += "\n" + d.interval.ToString("0.0#") + "초 · 사거리 " + d.range.ToString("0.0") + "\n" + AttackText(d) + CCText(d.cc);
        if (d.skill != null && d.skill.chance > 0f)
            st += "\n" + Col("기본 스킬 ", new Color(1f, 0.85f, 0.5f)) + d.skill.name + " " +
                  Mathf.RoundToInt(Mathf.Min(1f, d.skill.chance * Meta.SkillChanceMul(d.id)) * 100) + "%";
        Label(new Rect(x, y, w, 150), st, 15, Color.white);

        if (own && lv < Meta.MaxLevel)
        {
            int need = Meta.ShardsToLevel(lv), have = Meta.Shards(d.id), gold = Meta.GoldToLevel(lv);
            Bar(new Rect(x, y + 150, w, 18), have / (float)need, Blue);
            Label(new Rect(x, y + 150, w, 18), "조각 " + have + " / " + need, 12, Color.white, TextAnchor.MiddleCenter, true, true);
            bool can = Meta.CanLevelUp(d.id);
            if (Button(new Rect(x, y + 172, w, 40), "레벨업  " + Col("조각 " + need + " · 금전 " + gold, can ? Gold : new Color(0.8f, 0.8f, 0.8f)), Green, can, 16))
            {
                Meta.LevelUp(d.id);
                var p = Meta.Perks(d).Find(k => k.level == lv + 1);
                MetaToast(p != null ? "Lv." + (lv + 1) + " 특수 능력 획득! " + p.name : d.name + " Lv." + (lv + 1) + "!");
            }
        }

        // 장비
        y += 222;
        {
            var er = new Rect(area.x, y, area.width, 74);
            var eq = Meta.Equipped(d.id);
            Box(er, new Color(0.14f, 0.12f, 0.1f));
            if (eq != null)
            {
                ItemIcon(new Rect(er.x + 6, er.y + 6, 62, 62), eq);
                Label(new Rect(er.x + 76, er.y + 6, er.width - 210, 22), eq.name, Fit(eq.name, er.width - 216, 16), TierColor[eq.tier], TextAnchor.MiddleLeft, true);
                Label(new Rect(er.x + 76, er.y + 28, er.width - 210, 44), eq.Desc + (eq.skillData != null ? "\n" + Col("[전용 스킬] " + eq.skillData.name, new Color(0.5f, 1f, 0.95f)) : ""), 12, Color.white, TextAnchor.UpperLeft);
            }
            else Label(new Rect(er.x + 16, er.y, er.width - 160, er.height), "장비 없음  " + Col("(아이템은 상점 뽑기로)", new Color(0.7f, 0.65f, 0.6f)), 15, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleLeft);
            int avail = Meta.EquippableFor(d).Count;
            if (Button(new Rect(er.xMax - 126, er.y + 12, 116, 50), (eq != null ? "변경" : "장착") + "\n" + Col("가능 " + avail, new Color(0.85f, 0.85f, 0.85f)), new Color(0.6f, 0.42f, 0.12f), own && (avail > 0 || eq != null), 15))
            { equipPick = true; scroll = Vector2.zero; }
        }

        // 특수 능력(5레벨마다)
        y += 82;
        Label(new Rect(area.x, y, area.width, 26), "특수 능력 (5레벨마다)", 17, Gold, TextAnchor.MiddleLeft, true);
        y += 30;
        foreach (var p in Meta.Perks(d))
        {
            bool got = own && lv >= p.level;
            Color gc = p.grade == "신화" ? TierColor[4] : p.grade == "전설" ? TierColor[3] : p.grade == "영웅" ? TierColor[2] : new Color(0.6f, 0.85f, 1f);
            var r = new Rect(area.x, y, area.width, 58);
            Box(r, got ? new Color(0.25f, 0.2f, 0.14f) : new Color(0.12f, 0.1f, 0.09f));
            Label(new Rect(r.x + 16, r.y + 4, 70, 50), "Lv." + p.level, 16, got ? Color.white : new Color(0.55f, 0.55f, 0.55f), TextAnchor.MiddleLeft, true);
            string head = (p.grade == "강화" ? "" : "[" + p.grade + " 스킬] ") + p.name;
            Label(new Rect(r.x + 80, r.y + 8, r.width - 96, 22), head, 15, got ? gc : gc * 0.6f, TextAnchor.MiddleLeft, true);
            Label(new Rect(r.x + 80, r.y + 30, r.width - 96, 24), p.desc, 12, got ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.55f, 0.55f, 0.55f), TextAnchor.MiddleLeft);
            y += 62;
        }
    }

    // ---------- 장비 고르기 ----------
    bool equipPick;

    void DrawEquipPicker(Rect area, UnitData d)
    {
        if (Button(new Rect(area.x, area.y, 90, 40), "뒤로", new Color(0.35f, 0.3f, 0.25f), true, 15)) { equipPick = false; return; }
        Label(new Rect(area.x + 100, area.y, area.width - 230, 40), d.name + " 장비", 19, TierColor[(int)d.Tier], TextAnchor.MiddleLeft, true);
        var cur = Meta.Equipped(d.id);
        if (cur != null && Button(new Rect(area.xMax - 120, area.y, 120, 40), "해제", new Color(0.5f, 0.22f, 0.18f), true, 15))
        { Meta.EquipItem(d.id, null); equipPick = false; return; }
        var list = Meta.EquippableFor(d);
        var view = new Rect(area.x, area.y + 50, area.width, area.height - 50);
        const float rowH = 96f;
        if (list.Count == 0) { Label(view, "낄 수 있는 아이템이 없어요.\n상점에서 아이템 뽑기로 얻어요.", 16, new Color(0.8f, 0.8f, 0.8f), TextAnchor.UpperCenter); return; }
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, list.Count * rowH));
        float y = 0;
        foreach (var it in list)
        {
            var r = new Rect(0, y, view.width - 24, rowH - 6);
            if (Button(r, "", new Color(0.2f, 0.16f, 0.12f), true, 14)) { Meta.EquipItem(d.id, it.id); equipPick = false; MetaToast(it.name + " 장착!"); }
            ItemIcon(new Rect(r.x + 6, r.y + 6, r.height - 12, r.height - 12), it);
            float x = r.x + r.height + 2;
            Label(new Rect(x, r.y + 6, r.width - x - 90, 22), it.name + "  " + Col(GameDB.TierNames[it.tier] + " " + it.slot, new Color(0.75f, 0.7f, 0.65f)), 16, TierColor[it.tier], TextAnchor.MiddleLeft, true);
            Label(new Rect(x, r.y + 30, r.width - x - 10, 54), it.Desc + (it.skillData != null ? "\n" + Col(it.SkillDesc, new Color(0.5f, 1f, 0.95f)) : ""), 12, Color.white, TextAnchor.UpperLeft);
            Label(new Rect(r.xMax - 90, r.y + 6, 80, 22), "x" + Meta.FreeCount(it.id), 15, Color.white, TextAnchor.MiddleRight, true);
            y += rowH;
        }
        GUI.EndScrollView();
    }

    // ---------- 상점 ----------
    List<Meta.ItemPullResult> itemPullShow;

    void DrawShop()
    {
        var area = Window("상점", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; return; }

        if (pullShow != null || itemPullShow != null)
        {
            if (pullShow != null) DrawPullResult(area);
            else DrawItemPullResult(area);
            return;
        }

        const float boxH = 176f;
        float cw = (area.width - 32) / 3f, ch = 186f;
        float contentH = 2 * (boxH + 10) + 40 + 2 * (ch + 6) + 70;
        scroll = BeginScroll(area, scroll, new Rect(0, 0, area.width - 20, contentH));
        float W0 = area.width - 20;
        float y = 0;

        // 용병 뽑기
        DrawGachaBox(new Rect(0, y, W0, boxH), "용병 뽑기", Meta.PullRate, Meta.UnitPity, Meta.UnitTickets, Meta.PullCost, Meta.Pull10Cost,
                     "새 유닛은 얻는 즉시 게임에 등장해요. 이미 있으면 조각으로 바뀌어요.", new Color(0.24f, 0.16f, 0.26f), Purple,
                     (n, t) => { pullShow = Meta.Pull(n, t); });
        y += boxH + 10;
        // 아이템 뽑기
        DrawGachaBox(new Rect(0, y, W0, boxH), "아이템 뽑기", Meta.ItemPullRate, Meta.ItemPity, Meta.ItemTickets, Meta.ItemPullCost, Meta.ItemPull10Cost,
                     "전설 이상은 공용 또는 전용 아이템. 전용은 주인 유닛만 끼고 전용 스킬이 붙어요.", new Color(0.28f, 0.2f, 0.1f), new Color(0.6f, 0.42f, 0.12f),
                     (n, t) => { itemPullShow = Meta.PullItems(n, t); });
        y += boxH + 10;

        // 조각 판매(하루마다 바뀜)
        Label(new Rect(0, y, 260, 30), "오늘의 조각", 18, Gold, TextAnchor.MiddleLeft, true);
        if (Button(new Rect(W0 - 170, y, 170, 34), "새로고침 " + Col("옥 " + Meta.RefreshCost, Jade), new Color(0.35f, 0.3f, 0.25f), Meta.Jade >= Meta.RefreshCost, 14))
            Meta.Refresh();
        y += 40;
        var shop = Meta.Shop;
        for (int i = 0; i < shop.Count; i++)
        {
            var sl = shop[i];
            var d = GameDB.Unit(sl.id);
            if (d == null) continue;
            var c = new Rect((i % 3) * (cw + 6), y + (i / 3) * (ch + 6), cw, ch);
            Box(c, new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[(int)d.Tier]);
            Portrait(new Rect(c.x + 6, c.y + 6, c.width - 12, 90), d, sl.sold);
            Label(new Rect(c.x + 4, c.y + 96, c.width - 8, 22), d.name, Fit(d.name, c.width - 14, 15), TierColor[(int)d.Tier], TextAnchor.MiddleCenter, true, true);
            Label(new Rect(c.x, c.y + 118, c.width, 20), "조각 x" + sl.shards + "  (보유 " + Meta.Shards(d.id) + ")", 12, Color.white, TextAnchor.MiddleCenter);
            if (sl.sold) Label(new Rect(c.x, c.y + 140, c.width, 40), "구매 완료", 15, new Color(0.6f, 0.6f, 0.6f), TextAnchor.MiddleCenter, true);
            else if (Button(new Rect(c.x + 8, c.y + 140, c.width - 16, 38), Col("금전 " + sl.price, Gold), new Color(0.45f, 0.35f, 0.2f), Meta.Gold >= sl.price, 15))
            {
                if (Meta.Buy(sl)) MetaToast(d.name + " 조각 +" + sl.shards);
            }
        }
        y += 2 * (ch + 6);
        Label(new Rect(0, y, W0, 60), "금전과 옥은 게임이 끝날 때 도달한 웨이브만큼 받아요(난이도가 높을수록 더 많이).\n소환권은 일일 던전에서 얻어요.", 13, new Color(0.8f, 0.75f, 0.65f), TextAnchor.UpperLeft);
        GUI.EndScrollView();
        MetaMessage(area);
    }

    void DrawGachaBox(Rect r, string title, float[] rates, int pity, int tickets, int cost1, int cost10, string note, Color bg, Color btn, System.Action<int, bool> pull)
    {
        Box(r, bg);
        Label(new Rect(r.x + 16, r.y + 10, 200, 26), title, 20, Gold, TextAnchor.MiddleLeft, true);
        Label(new Rect(r.x + 200, r.y + 10, r.width - 214, 26), "신화 이상 확정까지 " + Col((Meta.PityLimit - pity) + "회", new Color(1f, 0.6f, 0.5f)), 13, Color.white, TextAnchor.MiddleRight, true);
        string rs = "";
        for (int i = 0; i < 6; i++) rs += Col(GameDB.TierNames[i] + " " + (rates[i] * 100).ToString("0.#") + "%", TierColor[i]) + (i < 5 ? "  " : "");
        Label(new Rect(r.x + 12, r.y + 38, r.width - 24, 22), rs, 12, Color.white, TextAnchor.MiddleLeft);
        Label(new Rect(r.x + 12, r.y + 58, r.width - 24, 22), note, 12, new Color(0.85f, 0.8f, 0.75f), TextAnchor.MiddleLeft);
        float bw = (r.width - 36) / 2f;
        bool t1 = tickets >= 1, t10 = tickets >= 10;
        string l1 = "1회 뽑기\n" + (t1 ? Col("소환권 1장 (보유 " + tickets + ")", Jade) : Col("옥 " + cost1, Jade));
        string l10 = "10회 뽑기\n" + (t10 ? Col("소환권 10장", Jade) : Col("옥 " + cost10 + " (10% 할인)", Jade));
        if (Button(new Rect(r.x + 12, r.y + 86, bw, 76), l1, btn, t1 || Meta.Jade >= cost1, 17)) { scroll = Vector2.zero; pull(1, t1); }
        if (Button(new Rect(r.x + 24 + bw, r.y + 86, bw, 76), l10, btn, t10 || Meta.Jade >= cost10, 17)) { scroll = Vector2.zero; pull(10, t10); }
    }

    // 아이템 아이콘: 전용이면 주인 초상화, 아니면 등급색 바탕에 부위 글자
    // 아이템 그림(없으면 글자로 대신). 전용 아이템은 구석에 주인 초상화
    void ItemIcon(Rect r, Meta.ItemData it, bool dim = false)
    {
        Box(r, TierColor[it.tier] * (dim ? 0.15f : 0.35f));
        var tex = Art.Tex("item_" + it.id);
        var old = GUI.color;
        if (dim) GUI.color = new Color(0.15f, 0.15f, 0.18f, 1f);
        if (tex != null) GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), tex, ScaleMode.ScaleToFit);
        else
        {
            string g = it.slot == "무기" ? "검" : it.slot == "신발" ? "신" : it.slot == "장신구" ? "옥" : "보";
            Label(r, g, Mathf.RoundToInt(r.height * 0.45f), TierColor[it.tier], TextAnchor.MiddleCenter, true, true);
        }
        if (it.owner != null && r.width >= 56)
        {
            var d = GameDB.Unit(it.owner);
            float s = r.width * 0.36f;
            var pr = new Rect(r.xMax - s - 2, r.yMax - s - 2, s, s);
            Box(pr, new Color(0, 0, 0, 0.55f));
            if (d != null) Portrait(pr, d, dim);
        }
        GUI.color = old;
    }

    void DrawItemPullResult(Rect r)
    {
        Label(new Rect(r.x, r.y, 200, 30), "아이템 뽑기 결과", 18, Gold, TextAnchor.MiddleLeft, true);
        if (Button(new Rect(r.xMax - 120, r.y, 120, 34), "확인", Green, true, 15)) { itemPullShow = null; return; }
        if (itemPullShow == null) return;
        float y = r.y + 40;
        bool many = itemPullShow.Count > 1;
        int cols = many ? 5 : 1;
        float cw = many ? (r.width - 4 * 6) / 5f : 220f, ch = many ? 170f : 300f;
        float x0 = many ? r.x : r.x + (r.width - cw) / 2f;
        for (int i = 0; i < itemPullShow.Count; i++)
        {
            var p = itemPullShow[i];
            var it = p.item;
            var c = new Rect(x0 + (i % cols) * (cw + 6), y + (i / cols) * (ch + 6), cw, ch);
            Box(c, it.tier >= 3 ? TierColor[it.tier] * 0.45f : new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[it.tier]);
            float ih = many ? 84f : 170f;
            ItemIcon(new Rect(c.x + (c.width - ih) / 2f, c.y + 8, ih, ih), it);
            Label(new Rect(c.x + 2, c.y + ih + 12, c.width - 4, 22), it.name, Fit(it.name, c.width - 8, many ? 13 : 19), TierColor[it.tier], TextAnchor.MiddleCenter, true, true);
            Label(new Rect(c.x + 2, c.y + ih + 34, c.width - 4, ch - ih - 38), (p.isNew ? Col("NEW! ", new Color(1f, 0.4f, 0.4f)) : "") + GameDB.TierNames[it.tier] + " " + it.slot + "\n" + it.Desc,
                  many ? 10 : 14, Color.white, TextAnchor.UpperCenter, false, true);
        }
    }

    void DrawPullResult(Rect r)
    {
        Label(new Rect(r.x, r.y, 200, 30), "뽑기 결과", 18, Gold, TextAnchor.MiddleLeft, true);
        if (Button(new Rect(r.xMax - 120, r.y, 120, 34), "확인", Green, true, 15)) { pullShow = null; return; }
        float y = r.y + 40;
        int cols = pullShow.Count > 1 ? 5 : 1;
        float cw = pullShow.Count > 1 ? (r.width - 4 * 6) / 5f : 200f, ch = pullShow.Count > 1 ? 150f : 240f;
        float x0 = pullShow.Count > 1 ? r.x : r.x + (r.width - cw) / 2f;
        for (int i = 0; i < pullShow.Count; i++)
        {
            var p = pullShow[i];
            var d = p.unit;
            var c = new Rect(x0 + (i % cols) * (cw + 6), y + (i / cols) * (ch + 6), cw, ch);
            Box(c, (int)d.Tier >= 3 ? TierColor[(int)d.Tier] * 0.45f : new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[(int)d.Tier]);
            float ih = ch - 56;
            Portrait(new Rect(c.x + 4, c.y + 6, c.width - 8, ih), d, false);
            Label(new Rect(c.x + 2, c.y + ih + 6, c.width - 4, 20), d.name, Fit(d.name, c.width - 8, cols > 1 ? 13 : 18), TierColor[(int)d.Tier], TextAnchor.MiddleCenter, true, true);
            Label(new Rect(c.x, c.y + ih + 26, c.width, 20), p.isNew ? Col("NEW!", new Color(1f, 0.4f, 0.4f)) : "조각 +" + p.shards, cols > 1 ? 11 : 15, Color.white, TextAnchor.MiddleCenter, true, true);
        }
    }
}
