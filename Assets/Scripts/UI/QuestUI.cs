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

    void DrawDungeon()
    {
        var area = Window("일일 던전", out bool close);
        Wallet(new Rect(area.xMax - 300, area.y - 58, 230, 40));
        if (close) { modal = Modal.None; return; }
        float y = area.y;
        Label(new Rect(area.x + 4, y, area.width - 8, 50),
              "던전마다 하루 " + Meta.DungeonEntries + "번 입장할 수 있어요. " + Meta.DungeonWaves + "웨이브를 버틸수록 보상이 커지고, 끝까지 버티면 추가 보상!\n" +
              "보유 소환권  " + Col("용병 " + Meta.UnitTickets + "장", TierColor[2]) + " · " + Col("아이템 " + Meta.ItemTickets + "장", TierColor[3]), 14, new Color(0.9f, 0.85f, 0.75f));
        y += 60;
        Color[] cols = { new Color(0.45f, 0.3f, 0.55f), new Color(0.55f, 0.42f, 0.15f), new Color(0.18f, 0.45f, 0.38f) };
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(area.x, y, area.width, 150);
            Box(r, new Color(0.2f, 0.16f, 0.12f));
            Box(new Rect(r.x, r.y, 6, r.height), cols[i]);
            Label(new Rect(r.x + 20, r.y + 10, r.width - 200, 30), Meta.DungeonNames[i], 22, Gold, TextAnchor.MiddleLeft, true);
            Label(new Rect(r.x + 20, r.y + 42, r.width - 200, 22), Meta.DungeonDescs[i], 15, Color.white, TextAnchor.MiddleLeft);
            var half = Meta.DungeonReward(i, 8, false);
            var full = Meta.DungeonReward(i, Meta.DungeonWaves, true);
            Label(new Rect(r.x + 20, r.y + 68, r.width - 200, 70),
                  "8웨이브: " + Meta.DungeonRewardText(i, half.tickets, half.jade) + "\n" +
                  "돌파: " + Col(Meta.DungeonRewardText(i, full.tickets, full.jade), Jade), 13, new Color(0.85f, 0.8f, 0.72f));
            int left = Meta.DungeonLeft(i);
            if (Button(new Rect(r.xMax - 164, r.y + 30, 150, 90), "입장\n" + Col("남은 " + left + " / " + Meta.DungeonEntries, Color.white), cols[i], left > 0, 18))
            {
                modal = Modal.None;
                gm.EnterDungeon(i);
                return;
            }
            y += 160;
        }
    }
}
