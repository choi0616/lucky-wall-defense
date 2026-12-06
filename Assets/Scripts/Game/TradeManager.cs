using System.Collections.Generic;
using UnityEngine;

// 보부상 무역: 10·20·30·40웨이브 보스를 잡으면 잠깐 들른다.
// 들를 때마다 ① 지난번에 산 특산물을 시세(폭락/본전/폭등)대로 정산하고 ② 새로 살 수 있다.
// 40웨이브에 산 물건은 45웨이브가 끝난 뒤 마지막 정산을 한다.
public class TradeManager
{
    public class Holding { public TradeGoodData good; public int qty; public int paid; }
    public class Settlement { public TradeGoodData good; public int qty; public int paid; public TradeOutcome outcome; public int payout; }

    public readonly List<Holding> holdings = new List<Holding>();
    public readonly List<Settlement> lastResults = new List<Settlement>();
    public bool Open { get; private set; }
    public bool SettleOnly { get; private set; }
    public float TimeLeft { get; private set; }
    public int TotalProfit { get; private set; }

    public void Reset()
    {
        holdings.Clear(); lastResults.Clear();
        Open = false; TotalProfit = 0;
    }

    public void OpenVisit(bool settleOnly)
    {
        Open = true;
        SettleOnly = settleOnly;
        TimeLeft = GameDB.Balance.tradeSeconds;
        Settle();
    }

    void Settle()
    {
        lastResults.Clear();
        foreach (var h in holdings)
        {
            if (h.qty <= 0) continue;
            var o = Roll(h.good);
            int payout = Mathf.RoundToInt(h.paid * o.multiplier);
            lastResults.Add(new Settlement { good = h.good, qty = h.qty, paid = h.paid, outcome = o, payout = payout });
            GameManager.I.Coins += payout;
            TotalProfit += payout - h.paid;
        }
        holdings.Clear();
    }

    static TradeOutcome Roll(TradeGoodData g)
    {
        float total = 0f;
        foreach (var o in g.outcomes) total += o.weight;
        float r = Random.value * total;
        foreach (var o in g.outcomes)
        {
            if (r < o.weight) return o;
            r -= o.weight;
        }
        return g.outcomes[g.outcomes.Length - 1];
    }

    public int Owned(TradeGoodData g)
    {
        foreach (var h in holdings) if (h.good == g) return h.qty;
        return 0;
    }

    public string Buy(TradeGoodData g, int qty)
    {
        if (!Open || SettleOnly) return "지금은 살 수 없어요";
        int owned = Owned(g);
        qty = Mathf.Min(qty, g.maxBuy - owned);
        if (qty <= 0) return "더 실을 자리가 없어요";
        int cost = g.price * qty;
        if (GameManager.I.Coins < cost) return "코인이 부족해요";
        GameManager.I.Coins -= cost;
        Holding h = null;
        foreach (var x in holdings) if (x.good == g) h = x;
        if (h == null) { h = new Holding { good = g }; holdings.Add(h); }
        h.qty += qty;
        h.paid += cost;
        return null;
    }

    // 실시간(게임 속도와 무관)으로 흐른다. 끝나면 true
    public bool Tick(float realDt)
    {
        if (!Open) return false;
        TimeLeft -= realDt;
        return TimeLeft <= 0f;
    }

    public void Close() { Open = false; }
}
