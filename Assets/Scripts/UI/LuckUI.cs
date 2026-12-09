using UnityEngine;

// 인게임 '나가기(포기)' 확인 창과 '운수' 창(신수석 뽑기·도박)
public partial class Hud
{
    string luckMsg; Color luckMsgColor = Color.white; float luckMsgAt;

    void LuckResult(string s, Color c) { luckMsg = s; luckMsgColor = c; luckMsgAt = Time.unscaledTime; }

    // 작은 확인 창(바깥 누르면 닫힘)
    Rect Dialog(float h, out bool outside)
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
        var r = new Rect(40, (H - h) / 2f, W - 80, h);
        var ev = Event.current;
        outside = ev.type == EventType.MouseDown && !r.Contains(ev.mousePosition);
        if (outside) ev.Use();
        Box(r, new Color(0.17f, 0.14f, 0.11f, 0.98f));
        return r;
    }

    void DrawQuit()
    {
        var r = Dialog(280, out bool outside);
        if (outside) { modal = Modal.None; return; }
        Label(new Rect(r.x, r.y + 18, r.width, 40), "게임을 포기할까요?", 26, Gold, TextAnchor.MiddleCenter, true);
        var rw = Meta.RunReward(gm.Waves.Wave, gm.Difficulty.level, false);
        Label(new Rect(r.x + 20, r.y + 70, r.width - 40, 90),
              "지금 나가면 " + Col(gm.Waves.Wave + "웨이브", Gold) + "까지의 보상만 받아요.\n" +
              Col("금전 +" + rw.gold, Gold) + "  ·  " + Col("옥 +" + rw.jade, Jade), 17, Color.white, TextAnchor.MiddleCenter);
        float bw = (r.width - 50) / 2f;
        if (Button(new Rect(r.x + 20, r.yMax - 84, bw, 64), "계속 하기", Green, true, 20)) modal = Modal.None;
        if (Button(new Rect(r.x + 30 + bw, r.yMax - 84, bw, 64), "포기하고 나가기", new Color(0.6f, 0.22f, 0.18f), true, 18))
        { modal = Modal.None; gm.GiveUp(); }
    }

    void DrawLuck()
    {
        var area = Window("운수 · 신수석 " + gm.Stones + "개 · 코인 " + gm.Coins, out bool close);
        if (close) { modal = Modal.None; return; }
        var B = GameDB.Balance;
        float y = area.y;
        Color mint = new Color(0.75f, 1f, 0.9f);

        // 1) 신수석 뽑기
        Label(new Rect(area.x + 4, y, area.width, 28), "신수석 뽑기", 19, Gold, TextAnchor.MiddleLeft, true);
        y += 30;
        Label(new Rect(area.x + 4, y, area.width - 8, 40), "보유한 유닛 중에서 높은 등급이 바로 소환돼요. 빈 칸이 있어야 해요.", 13, new Color(0.85f, 0.8f, 0.75f));
        y += 40;
        float bw = (area.width - 12) / 2f;
        string r1 = Col(GameDB.TierNames[1] + " " + Pct(B.stonePullRates[0]), TierColor[1]) + " · " + Col(GameDB.TierNames[2] + " " + Pct(B.stonePullRates[1]), TierColor[2]);
        string r2 = Col(GameDB.TierNames[2] + " " + Pct(B.stonePremiumRates[0]), TierColor[2]) + " · " + Col(GameDB.TierNames[3] + " " + Pct(B.stonePremiumRates[1]), TierColor[3]);
        if (Button(new Rect(area.x, y, bw, 96), "장수 뽑기\n" + Col("신수석 " + B.stonePullCost, mint) + "\n" + r1, new Color(0.3f, 0.4f, 0.55f), gm.Stones >= B.stonePullCost && !gm.Grid.IsFull, 15))
            DoStonePull(false);
        if (Button(new Rect(area.x + bw + 12, y, bw, 96), "고급 뽑기\n" + Col("신수석 " + B.stonePremiumCost, mint) + "\n" + r2, Purple, gm.Stones >= B.stonePremiumCost && !gm.Grid.IsFull, 15))
            DoStonePull(true);
        y += 110;

        // 2) 도박
        Label(new Rect(area.x + 4, y, area.width, 28), "도박", 19, Gold, TextAnchor.MiddleLeft, true);
        y += 30;
        if (Button(new Rect(area.x, y, bw, 96), "홀짝\n" + Col("신수석 1개 걸기", mint) + "\n" + Col("맞히면 2개 (" + Pct(B.gambleWinChance) + ")", Color.white), new Color(0.55f, 0.3f, 0.15f), gm.Stones >= 1, 15))
        {
            gm.Stones--; gm.Quests.Gambles++;
            if (Random.value < B.gambleWinChance) { gm.Stones += 2; LuckResult("맞혔어요! 신수석 +2", Gold); }
            else LuckResult("틀렸어요... 신수석 1개를 잃었어요", new Color(1f, 0.55f, 0.45f));
        }
        if (Button(new Rect(area.x + bw + 12, y, bw, 96), "복주머니\n" + Col("신수석 1개", mint) + "\n" + Col("코인 또는 신수석 3개", Color.white), new Color(0.6f, 0.2f, 0.25f), gm.Stones >= 1, 15))
        {
            gm.Stones--; gm.Quests.Gambles++;
            float v = Random.value, acc = 0f;
            int k = B.pouchChances.Length - 1;
            for (int i = 0; i < B.pouchChances.Length; i++) { acc += B.pouchChances[i]; if (v < acc) { k = i; break; } }
            if (k == B.pouchChances.Length - 1) { gm.Stones += 3; LuckResult("대박! 신수석 +3", Gold); }
            else
            {
                int c = Mathf.RoundToInt(B.pouchCoins[k] * gm.Difficulty.coinMul * (1f + gm.Waves.Wave * 0.04f));
                gm.Coins += c;
                LuckResult((k >= 2 ? "대박! " : "") + "코인 +" + c, k >= 2 ? Gold : Color.white);
            }
        }
        y += 104;
        string pouch = "";
        for (int i = 0; i < B.pouchChances.Length; i++)
            pouch += (i == B.pouchChances.Length - 1 ? "신수석 3개" : "코인 " + Mathf.RoundToInt(B.pouchCoins[i] * gm.Difficulty.coinMul * (1f + gm.Waves.Wave * 0.04f))) + " " + Pct(B.pouchChances[i]) + (i < B.pouchChances.Length - 1 ? " · " : "");
        Label(new Rect(area.x + 4, y, area.width - 8, 40), "복주머니: " + pouch, 13, new Color(0.85f, 0.8f, 0.75f));
        y += 48;

        // 3) 이자 안내
        Box(new Rect(area.x, y, area.width, 70), new Color(0.12f, 0.1f, 0.09f));
        int cap = gm.InterestCap(gm.Waves.Wave + 1);
        Label(new Rect(area.x + 14, y + 6, area.width - 28, 60),
              Col("코인 이자", Gold) + "  웨이브가 시작될 때 보유 코인의 " + Pct(B.interestRate) + " (최대 " + cap + ")\n" +
              "다음 이자 " + Col("+" + gm.InterestPreview(gm.Waves.Wave + 1), Gold), 15, Color.white);
        y += 80;

        if (luckMsg != null && Time.unscaledTime - luckMsgAt < 3f)
        {
            var r = new Rect(area.x + 20, Mathf.Min(y, area.yMax - 54), area.width - 40, 48);
            Box(r, new Color(0, 0, 0, 0.85f));
            Label(r, luckMsg, 19, luckMsgColor, TextAnchor.MiddleCenter, true);
        }
    }

    static string Pct(float v) => (v * 100f).ToString("0.#") + "%";

    void DoStonePull(bool premium)
    {
        var err = gm.Units.StonePull(premium, out var u);
        if (err != null) { LuckResult(err, new Color(1f, 0.55f, 0.45f)); return; }
        LuckResult(GameDB.TierName(u.data.Tier) + " " + u.data.name + " 소환!", TierColor[(int)u.data.Tier]);
    }
}
