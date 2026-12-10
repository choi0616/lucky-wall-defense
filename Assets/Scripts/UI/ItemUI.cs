using System.Collections.Generic;
using UnityEngine;

// 홈 화면의 아이템 창: 보유 아이템 목록(전체·등급별), 아이템 정보, 유닛에게 장착
public partial class Hud
{
    int itemTab = -1;
    Meta.ItemData selItem;
    bool itemOwnedOnly = true;

    void DrawItems()
    {
        var area = Window("아이템", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; selItem = null; return; }
        if (selItem != null) { DrawItemDetail(area); MetaMessage(area); return; }

        // 탭: 전체 + 등급
        float tw = area.width / 7f;
        for (int i = -1; i < 6; i++)
        {
            string name = i < 0 ? "전체" : GameDB.TierNames[i];
            Color c = itemTab == i ? (i < 0 ? new Color(0.6f, 0.45f, 0.2f) : TierColor[i] * 0.7f) : new Color(0.3f, 0.25f, 0.2f);
            if (Button(new Rect(area.x + (i + 1) * tw, area.y, tw - 4, 40), name, c, true, 15)) { itemTab = i; scroll = Vector2.zero; }
        }
        float ay = area.y + 46;
        int ownKinds = 0;
        foreach (var it in Meta.Items) if (Meta.ItemCount(it.id) > 0) ownKinds++;
        Label(new Rect(area.x + 4, ay, area.width - 190, 40), "보유 " + Col(ownKinds + " / " + Meta.Items.Count + "종", Gold) + "   " +
              Col("아이템 소환권 " + Meta.ItemTickets + "장", Jade), 15, Color.white, TextAnchor.MiddleLeft, true);
        if (Button(new Rect(area.xMax - 180, ay, 180, 40), itemOwnedOnly ? "보유만 보기" : "모두 보기", new Color(0.35f, 0.3f, 0.25f), true, 15))
        { itemOwnedOnly = !itemOwnedOnly; scroll = Vector2.zero; }

        var list = new List<Meta.ItemData>();
        foreach (var it in Meta.Items)
            if ((itemTab < 0 || it.tier == itemTab) && (!itemOwnedOnly || Meta.ItemCount(it.id) > 0)) list.Add(it);
        list.Sort((a, b) => a.tier != b.tier ? b.tier.CompareTo(a.tier) : (a.owner != null).CompareTo(b.owner != null));

        var view = new Rect(area.x, area.y + 94, area.width, area.height - 94);
        if (list.Count == 0)
        {
            Label(view, "아직 아이템이 없어요.\n상점의 아이템 뽑기나 일일 던전(고분 보물창고) 소환권으로 얻어요.", 16, new Color(0.8f, 0.8f, 0.8f), TextAnchor.UpperCenter);
            return;
        }
        const int cols = 3;
        float cw = (view.width - 20) / cols, ch = 186f;
        int rows = (list.Count + cols - 1) / cols;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, rows * ch + 8));
        for (int i = 0; i < list.Count; i++)
        {
            var it = list[i];
            var c = new Rect((i % cols) * cw, (i / cols) * ch, cw - 6, ch - 6);
            int cnt = Meta.ItemCount(it.id);
            if (Button(c, "", cnt > 0 ? new Color(0.22f, 0.18f, 0.14f) : new Color(0.12f, 0.11f, 0.1f), true, 14)) selItem = it;
            Box(new Rect(c.x, c.y, c.width, 4), TierColor[it.tier]);
            float ih = 108f;
            ItemIcon(new Rect(c.x + (c.width - ih) / 2f, c.y + 8, ih, ih), it, cnt == 0);
            Label(new Rect(c.x + 4, c.y + ih + 12, c.width - 8, 24), it.name, Fit(it.name, c.width - 12, 16), TierColor[it.tier], TextAnchor.MiddleCenter, true, true);
            string sub = cnt > 0 ? "보유 " + cnt + (Meta.EquippedCount(it.id) > 0 ? " · 장착 " + Meta.EquippedCount(it.id) : "") : "미보유";
            Label(new Rect(c.x, c.y + ih + 36, c.width, 20), (it.owner != null ? Col("전용 ", new Color(0.5f, 1f, 0.95f)) : "") + sub, 12, new Color(0.85f, 0.8f, 0.72f), TextAnchor.MiddleCenter, true);
        }
        GUI.EndScrollView();
    }

    void DrawItemDetail(Rect area)
    {
        var it = selItem;
        if (Button(new Rect(area.x, area.y, 90, 40), "목록", new Color(0.35f, 0.3f, 0.25f), true, 15)) { selItem = null; scroll = Vector2.zero; return; }
        Label(new Rect(area.x + 100, area.y, area.width - 100, 40), it.name + "  " + Col(GameDB.TierNames[it.tier] + " · " + (it.owner != null ? "전용" : "공용 " + it.slot), new Color(0.8f, 0.75f, 0.65f)),
              Fit(it.name, area.width - 260, 20), TierColor[it.tier], TextAnchor.MiddleLeft, true);
        float y = area.y + 48;
        int cnt = Meta.ItemCount(it.id);
        ItemIcon(new Rect(area.x, y, 180, 180), it, cnt == 0);
        float x = area.x + 192, w = area.width - 192;
        string st = Col(it.Desc, Gold) + "\n보유 " + cnt + " · 장착 " + Meta.EquippedCount(it.id);
        if (it.owner != null)
        {
            var od = GameDB.Unit(it.owner);
            st += "\n" + Col("전용: " + (od != null ? od.name : it.owner) + "만 착용", new Color(0.5f, 1f, 0.95f));
        }
        else st += "\n" + Col("모든 유닛이 착용할 수 있어요", new Color(0.8f, 0.8f, 0.8f));
        Label(new Rect(x, y, w, 100), st, 15, Color.white);
        if (it.skillData != null) Label(new Rect(x, y + 100, w, 80), it.SkillDesc, 13, new Color(0.5f, 1f, 0.95f));
        y += 192;

        // 장착: 이 아이템을 낄 수 있는 보유 유닛
        Label(new Rect(area.x, y, area.width, 28), "장착할 유닛 고르기" + (Meta.FreeCount(it.id) > 0 ? "" : Col("  (남은 아이템 없음)", new Color(1f, 0.55f, 0.45f))), 17, Gold, TextAnchor.MiddleLeft, true);
        y += 32;
        var units = new List<UnitData>();
        foreach (var d in GameDB.Units) if (Meta.Owns(d.id) && Meta.CanEquip(d, it)) units.Add(d);
        units.Sort((a, b) => b.Tier.CompareTo(a.Tier));
        var view = new Rect(area.x, y, area.width, area.yMax - y);
        const int cols = 4;
        float cw = (view.width - 20) / cols, ch = 132f;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, ((units.Count + cols - 1) / cols) * ch + 8));
        for (int i = 0; i < units.Count; i++)
        {
            var d = units[i];
            var c = new Rect((i % cols) * cw, (i / cols) * ch, cw - 6, ch - 6);
            var eq = Meta.Equipped(d.id);
            bool has = eq == it;
            bool can = has || Meta.FreeCount(it.id) > 0;
            if (Button(c, "", has ? new Color(0.2f, 0.42f, 0.2f) : new Color(0.22f, 0.18f, 0.14f), can && cnt > 0, 13))
            {
                if (has) { Meta.EquipItem(d.id, null); MetaToast(d.name + " 장비 해제"); }
                else { Meta.EquipItem(d.id, it.id); MetaToast(d.name + "에게 " + it.name + " 장착!"); }
            }
            Box(new Rect(c.x, c.y, c.width, 3), TierColor[(int)d.Tier]);
            Portrait(new Rect(c.x + 4, c.y + 4, c.width - 8, 76), d, false);
            Label(new Rect(c.x + 2, c.y + 80, c.width - 4, 20), d.name, Fit(d.name, c.width - 8, 13), TierColor[(int)d.Tier], TextAnchor.MiddleCenter, true, true);
            Label(new Rect(c.x + 2, c.y + 100, c.width - 4, 22), has ? Col("장착 중", new Color(0.5f, 1f, 0.5f)) : eq != null ? Fit2(eq.name) : "빈 칸", 11, new Color(0.8f, 0.75f, 0.68f), TextAnchor.MiddleCenter, true);
        }
        GUI.EndScrollView();
    }

    static string Fit2(string s) => s.Length > 6 ? s.Substring(0, 6) + ".." : s;
}

// 아이템 도감: 모든 아이템(보유 여부와 상관없이)의 그림·이름·능력치·전용 스킬·얻는 곳
public partial class Hud
{
    void DrawItemCodex()
    {
        var area = Window("아이템 도감", out bool close);
        if (close) { modal = Modal.None; return; }
        TierTabs(area);
        var list = Meta.Items.FindAll(it => it.tier == codexTier);
        list.Sort((a, b) => (a.owner != null).CompareTo(b.owner != null));
        int own = 0;
        foreach (var it in Meta.Items) if (Meta.ItemCount(it.id) > 0) own++;
        Label(new Rect(area.x + 4, area.y + 44, area.width - 8, 26), "수집 " + Col(own + " / " + Meta.Items.Count, Gold) + "   " +
              Col("얻는 곳: 상점 아이템 뽑기 · 고분 보물창고 던전(아이템 소환권)", new Color(0.8f, 0.75f, 0.68f)), 13, Color.white, TextAnchor.MiddleLeft, true);
        var view = new Rect(area.x, area.y + 74, area.width, area.height - 74);
        const float rowH = 120f;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, rowH * list.Count));
        float y = 0;
        foreach (var it in list)
        {
            int cnt = Meta.ItemCount(it.id);
            var r = new Rect(0, y, view.width - 24, rowH - 6);
            Box(r, new Color(0.12f, 0.1f, 0.09f));
            ItemIcon(new Rect(r.x + 8, r.y + 8, r.height - 16, r.height - 16), it);
            float x = r.x + r.height + 2, w = r.width - x - 10;
            string owner = "";
            if (it.owner != null) { var od = GameDB.Unit(it.owner); owner = "  " + Col("전용: " + (od != null ? od.name : it.owner), new Color(0.5f, 1f, 0.95f)); }
            Label(new Rect(x, r.y + 8, w, 24), it.name + "  " + Col(GameDB.TierNames[it.tier] + " " + (it.owner != null ? "전용" : it.slot), new Color(0.75f, 0.7f, 0.62f)), 17, TierColor[it.tier], TextAnchor.MiddleLeft, true);
            Label(new Rect(x, r.y + 34, w, 80),
                  Col(it.Desc, Gold) + owner + "\n" + (it.skillData != null ? Col(it.SkillDesc, new Color(0.5f, 1f, 0.95f)) + "\n" : "") +
                  (cnt > 0 ? Col("보유 " + cnt, new Color(0.5f, 1f, 0.5f)) : Col("미보유", new Color(0.75f, 0.55f, 0.5f))), 12, Color.white);
            y += rowH;
        }
        GUI.EndScrollView();
    }
}
