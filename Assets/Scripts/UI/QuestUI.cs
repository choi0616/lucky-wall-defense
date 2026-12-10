using UnityEngine;

// 판 안의 퀘스트 창, 첫 화면의 일일 던전 창
public partial class Hud
{
    Rect QuestBtnRect => new Rect(12, TopBar + 8 + (questBossOffset ? 34 : 0), 112, 46);
    bool questBossOffset;

    void DrawQuestButton(bool bossBar)
    {
        questBossOffset = bossBar;
        int n = gm.Quests.Claimable;
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
        Color c = n > 0 ? new Color(0.75f * pulse, 0.55f * pulse, 0.12f) : new Color(0.3f, 0.25f, 0.2f, 0.9f);
        if (Button(QuestBtnRect, "퀘스트" + (n > 0 ? "\n" + Col(n + "개 완료!", Color.white) : ""), c, true, n > 0 ? 14 : 16))
        { modal = Modal.Quest; scroll = Vector2.zero; }
    }

    void DrawQuests()
    {
        var area = Window("퀘스트 · 코인 " + gm.Coins + " · 신수석 " + gm.Stones, out bool close);
        if (close) { modal = Modal.None; return; }
        var list = gm.Quests.List;
        // 받을 수 있는 것 → 진행 중 → 받은 것 순서
        var order = new System.Collections.Generic.List<QuestManager.Quest>(list);
        order.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        const float rowH = 86f;
        scroll = BeginScroll(area, scroll, new Rect(0, 0, area.width - 20, order.Count * rowH));
        float y = 0;
        foreach (var q in order)
        {
            var r = new Rect(0, y, area.width - 24, rowH - 6);
            bool done = q.Done;
            Box(r, q.claimed ? new Color(0.1f, 0.09f, 0.08f) : done ? new Color(0.3f, 0.24f, 0.12f) : new Color(0.2f, 0.16f, 0.12f));
            Label(new Rect(r.x + 16, r.y + 8, r.width - 160, 24), q.name, 17, q.claimed ? new Color(0.5f, 0.5f, 0.5f) : Gold, TextAnchor.MiddleLeft, true);
            Label(new Rect(r.x + 16, r.y + 32, r.width - 160, 20), q.desc, 13, new Color(0.85f, 0.8f, 0.72f), TextAnchor.MiddleLeft);
            string rew = (q.coins > 0 ? Col("코인 " + q.coins, Gold) : "") + (q.coins > 0 && q.stones > 0 ? " · " : "") + (q.stones > 0 ? Col("신수석 " + q.stones, Jade) : "");
            int p = Mathf.Min(q.progress(), q.goal);
            Bar(new Rect(r.x + 16, r.y + 54, r.width - 180, 16), p / (float)q.goal, done ? Green : Blue);
            Label(new Rect(r.x + 16, r.y + 54, r.width - 180, 16), p + " / " + q.goal, 11, Color.white, TextAnchor.MiddleCenter, true, true);
            var br = new Rect(r.xMax - 140, r.y + 10, 128, r.height - 20);
            if (q.claimed) Label(br, "받음", 16, new Color(0.5f, 0.5f, 0.5f), TextAnchor.MiddleCenter, true);
            else if (Button(br, "받기\n" + rew, done ? Green : new Color(0.3f, 0.28f, 0.24f), done, 13))
                if (gm.Quests.Claim(q)) gm.Toast(q.name + " 완료! " + (q.coins > 0 ? "코인 +" + q.coins + " " : "") + (q.stones > 0 ? "신수석 +" + q.stones : ""));
            y += rowH;
        }
        GUI.EndScrollView();
    }

    static int Rank(QuestManager.Quest q) => q.claimed ? 2 : q.Done ? 0 : 1;

    int[] dungeonSel;

    void DrawDungeon()
    {
        var area = Window("일일 던전", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; return; }
        if (dungeonSel == null)
        {
            dungeonSel = new int[Meta.DungeonCount];
            for (int i = 0; i < Meta.DungeonCount; i++) dungeonSel[i] = Mathf.Min(Meta.DungeonBest(i) + 1, Meta.DungeonLevels);
        }
        Label(new Rect(area.x + 4, area.y, area.width - 8, 50),
              "던전마다 하루 " + Meta.DungeonEntries + "번 · " + Meta.DungeonWaves + "웨이브(10웨이브마다 보스). 난이도가 높을수록 보상이 크고, 난이도마다 처음 돌파하면 추가 보상!\n" +
              "보유 소환권  " + Col("용병 " + Meta.UnitTickets + "장", TierColor[2]) + " · " + Col("아이템 " + Meta.ItemTickets + "장", TierColor[3]), 13, new Color(0.9f, 0.85f, 0.75f));
        var view = new Rect(area.x, area.y + 56, area.width, area.height - 56);
        const float cardH = 196f;
        scroll = BeginScroll(view, scroll, new Rect(0, 0, view.width - 20, Meta.DungeonCount * (cardH + 8)));
        Color[] cols = { new Color(0.45f, 0.3f, 0.55f), new Color(0.55f, 0.42f, 0.15f), new Color(0.18f, 0.45f, 0.38f), new Color(0.7f, 0.55f, 0.1f) };
        string[] lvNames = { "쉬움", "보통", "어려움", "지옥", "신화" };
        float y = 0;
        for (int i = 0; i < Meta.DungeonCount; i++)
        {
            var r = new Rect(0, y, view.width - 24, cardH);
            Box(r, new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(r.x, r.y, 6, r.height), cols[i]);
            Label(new Rect(r.x + 20, r.y + 8, r.width - 190, 30), Meta.DungeonNames[i], 21, Gold, TextAnchor.MiddleLeft, true);
            Label(new Rect(r.x + 20, r.y + 38, r.width - 190, 20), Meta.DungeonDescs[i] + " · 돌파 " + Meta.DungeonBest(i) + "단계", 13, Color.white, TextAnchor.MiddleLeft);
            // 난이도 고르기
            int best = Meta.DungeonBest(i);
            float bw = (r.width - 36) / Meta.DungeonLevels;
            for (int lv = 1; lv <= Meta.DungeonLevels; lv++)
            {
                bool open = Meta.DungeonUnlocked(i, lv);
                bool sel = dungeonSel[i] == lv;
                string t = lv + "단계\n" + (lv <= best ? Col("돌파", new Color(0.5f, 1f, 0.5f)) : open ? lvNames[lv - 1] : "잠김");
                if (Button(new Rect(r.x + 20 + (lv - 1) * bw, r.y + 62, bw - 4, 46), t, sel ? cols[i] : new Color(0.3f, 0.25f, 0.2f), open, 12))
                    dungeonSel[i] = lv;
            }
            int L = dungeonSel[i];
            var full = Meta.DungeonReward(i, L, Meta.DungeonWaves, true);
            string rew = "돌파 보상: " + Col(Meta.DungeonRewardText(i, full), Jade);
            if (L > best) rew += "\n최초 돌파: " + Col(Meta.DungeonRewardText(i, Meta.DungeonFirstBonus(i, L)), Gold);
            else rew += "\n" + Col("최초 돌파 보상 받음", new Color(0.6f, 0.6f, 0.6f));
            Label(new Rect(r.x + 20, r.y + 114, r.width - 190, 76), rew + "\n몬스터 체력 x" + GameDB.Difficulties[L - 1].hpMul.ToString("0.#"), 12, new Color(0.88f, 0.84f, 0.76f));
            int left = Meta.DungeonLeft(i);
            if (Button(new Rect(r.xMax - 160, r.y + 116, 146, 70), "입장\n" + Col("남은 " + left + " / " + Meta.DungeonEntries, Color.white), cols[i], left > 0, 17))
            {
                GUI.EndScrollView();
                modal = Modal.None;
                gm.EnterDungeon(i, L);
                return;
            }
            y += cardH + 8;
        }
        GUI.EndScrollView();
    }
}
