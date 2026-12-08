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
            Label(new Rect(area.x + 4, ay, area.width - 180, 40), "레벨업 가능 " + Col(ready + "종", ready > 0 ? new Color(0.5f, 1f, 0.5f) : Color.white), 15, Color.white, TextAnchor.MiddleLeft, true);
            if (Button(new Rect(area.xMax - 170, ay, 170, 40), "선택 레벨업", Green, true, 16)) { pickMode = true; picked.Clear(); }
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
                if (!pickMode) selUnit = d;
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

        // 특수 능력(5레벨마다)
        y += 224;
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

    // ---------- 상점 ----------
    void DrawShop()
    {
        var area = Window("상점", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; return; }
        float y = area.y;

        // 뽑기
        Box(new Rect(area.x, y, area.width, 150), new Color(0.24f, 0.16f, 0.26f));
        Label(new Rect(area.x + 16, y + 10, area.width - 24, 26), "용병 뽑기", 20, Gold, TextAnchor.MiddleLeft, true);
        string rates = "";
        for (int i = 0; i < 6; i++) rates += Col(GameDB.TierNames[i] + " " + (Meta.PullRate[i] * 100).ToString("0.#") + "%", TierColor[i]) + (i < 5 ? "  " : "");
        Label(new Rect(area.x + 12, y + 32, area.width - 24, 22), rates, 12, Color.white, TextAnchor.MiddleLeft);
        Label(new Rect(area.x + 12, y + 52, area.width - 24, 22), "새 유닛은 얻는 즉시 게임에 등장해요. 이미 있으면 조각으로 바뀌어요.", 12, new Color(0.85f, 0.8f, 0.75f), TextAnchor.MiddleLeft);
        float bw = (area.width - 36) / 2f;
        if (Button(new Rect(area.x + 12, y + 80, bw, 60), "1회 뽑기\n" + Col("옥 " + Meta.PullCost, Jade), Purple, Meta.Jade >= Meta.PullCost, 17))
        { pullShow = Meta.Pull(1); scroll = Vector2.zero; }
        if (Button(new Rect(area.x + 24 + bw, y + 80, bw, 60), "10회 뽑기\n" + Col("옥 " + Meta.Pull10Cost + " (10% 할인)", Jade), Purple, Meta.Jade >= Meta.Pull10Cost, 17))
        { pullShow = Meta.Pull(10); scroll = Vector2.zero; }
        y += 160;

        if (pullShow != null)
        {
            DrawPullResult(new Rect(area.x, y, area.width, area.yMax - y));
            return;
        }

        // 조각 판매(하루마다 바뀜)
        Label(new Rect(area.x, y, 260, 30), "오늘의 조각", 18, Gold, TextAnchor.MiddleLeft, true);
        if (Button(new Rect(area.xMax - 170, y, 170, 34), "새로고침 " + Col("옥 " + Meta.RefreshCost, Jade), new Color(0.35f, 0.3f, 0.25f), Meta.Jade >= Meta.RefreshCost, 14))
            Meta.Refresh();
        y += 40;
        var shop = Meta.Shop;
        float cw = (area.width - 12) / 3f, ch = 196f;
        for (int i = 0; i < shop.Count; i++)
        {
            var sl = shop[i];
            var d = GameDB.Unit(sl.id);
            if (d == null) continue;
            var c = new Rect(area.x + (i % 3) * (cw + 6), y + (i / 3) * (ch + 6), cw, ch);
            Box(c, new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[(int)d.Tier]);
            Portrait(new Rect(c.x + 6, c.y + 6, c.width - 12, 96), d, sl.sold);
            Label(new Rect(c.x + 4, c.y + 102, c.width - 8, 22), d.name, Fit(d.name, c.width - 14, 15), TierColor[(int)d.Tier], TextAnchor.MiddleCenter, true, true);
            Label(new Rect(c.x, c.y + 124, c.width, 20), "조각 x" + sl.shards + "  (보유 " + Meta.Shards(d.id) + ")", 12, Color.white, TextAnchor.MiddleCenter);
            if (sl.sold) Label(new Rect(c.x, c.y + 148, c.width, 40), "구매 완료", 15, new Color(0.6f, 0.6f, 0.6f), TextAnchor.MiddleCenter, true);
            else if (Button(new Rect(c.x + 8, c.y + 148, c.width - 16, 40), Col("금전 " + sl.price, Gold), new Color(0.45f, 0.35f, 0.2f), Meta.Gold >= sl.price, 15))
            {
                if (Meta.Buy(sl)) MetaToast(d.name + " 조각 +" + sl.shards);
            }
        }
        y += 2 * (ch + 6);
        Label(new Rect(area.x, y, area.width, 60), "금전과 옥은 게임이 끝날 때 도달한 웨이브만큼 받아요(난이도가 높을수록 더 많이).\n조각은 용병 창에서 레벨업에 써요.", 13, new Color(0.8f, 0.75f, 0.65f), TextAnchor.UpperLeft);
        MetaMessage(area);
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
