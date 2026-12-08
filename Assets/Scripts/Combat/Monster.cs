using UnityEngine;

// 길을 따라 계속 도는 몬스터. 체력, 등급, CC 상태를 가진다.
public class Monster : MonoBehaviour
{
    public MonsterGradeCCRule rule;
    public int grade;
    public bool boss;
    public string bossName;
    public float maxHp, hp, baseSpeed;
    public float distance;
    public int coinReward;
    public int stoneReward;
    public bool bonus;                 // 보물 도깨비(보너스 사냥 대상)

    // ---------- CC 상태 ----------
    public float slowPower, slowUntil;          // 경 CC
    public CCType hardType;                     // 포박/기절/빙결/광역기절/봉인
    public float hardUntil;
    public float resistUntil;                   // 이 시간 전까지 하드 CC 저항
    public float armorBreak, armorBreakUntil;   // 방깎
    public int vulnStacks; public float vulnUntil; // CC 무효 시 대체 시너지(취약)
    public float lastFeedback;                  // 면역/저항 글자 너무 자주 안 뜨게

    float Now => Time.time;
    public bool Alive => hp > 0f;
    public bool IsSlowed => Now < slowUntil;
    public bool IsHardCC => Now < hardUntil;
    public bool IsFrozen => IsHardCC && hardType == CCType.Freeze;
    public bool IsDisabled => IsHardCC && hardType != CCType.Freeze; // 기절·포박·봉인
    public bool IsBroken => Now < armorBreakUntil && armorBreak > 0f;
    public float Armor => Mathf.Max(0f, rule.armor - (IsBroken ? armorBreak : 0f));
    public float Vulnerability => Now < vulnUntil ? vulnStacks * GameDB.Balance.vulnerablePerStack : 0f;

    SpriteRenderer body, hpBack, hpFill, statusFx, tint;
    Transform starRoot;
    float bob;
    float hitFlash;

    public void Init(int grade, float hp, float speed, bool boss, string bossName, bool bonus = false)
    {
        this.bonus = bonus;
        this.grade = Mathf.Clamp(grade, 1, 10);
        rule = GameDB.Grade(this.grade);
        this.boss = boss;
        this.bossName = bossName;
        maxHp = this.hp = hp;
        baseSpeed = speed;
        bob = Random.value * 10f;
        coinReward = GameDB.Balance.killCoinByGrade[this.grade - 1] * (boss ? 15 : 1);

        // 화면에서 잘 보이고 창끝이 닿는 느낌이 나도록 25% 크게
        float size = (boss ? 1.25f : bonus ? 0.85f : 0.5f + this.grade * 0.022f) * 1.25f;
        Visuals.MakeSprite("Shadow", transform, IconFactory.Shadow, Color.white, size * 0.9f, 11).transform.localPosition = new Vector3(0, -size * 0.38f, 0);
        var art = Art.Get(boss ? "mon_boss" : bonus ? "mon_bonus" : "mon_" + this.grade);
        body = art != null ? Visuals.MakeSprite("Body", transform, art, Color.white, size * (boss ? 1.45f : 1.5f), 12)
                           : Visuals.MakeSprite("Body", transform, IconFactory.Monster(this.grade, boss), Color.white, size, 12);
        tint = Visuals.MakeSprite("Status", transform, IconFactory.Ice, Color.white, size * 1.05f, 13);
        tint.enabled = false;
        statusFx = Visuals.MakeSprite("Ring", transform, IconFactory.ThinRing, Color.white, size * 1.2f, 13);
        statusFx.enabled = false;
        starRoot = new GameObject("Stars").transform;
        starRoot.SetParent(transform, false);
        starRoot.localPosition = new Vector3(0, size * 0.55f, 0);
        for (int i = 0; i < 3; i++)
        {
            var s = Visuals.MakeSprite("Star", starRoot, IconFactory.Star, new Color(1f, 0.95f, 0.4f), 0.16f, 14);
            float a = i * Mathf.PI * 2f / 3f;
            s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.22f, Mathf.Sin(a) * 0.08f, 0);
        }
        starRoot.gameObject.SetActive(false);

        float barW = boss ? 1.3f : 0.55f;
        hpBack = Visuals.MakeSprite("HpBack", transform, Visuals.Square, new Color(0, 0, 0, 0.75f), 1f, 15);
        hpBack.transform.localScale = new Vector3(barW + 0.06f, 0.11f, 1f);
        hpBack.transform.localPosition = new Vector3(0, size * 0.62f + 0.05f, 0);
        hpFill = Visuals.MakeSprite("HpFill", transform, Visuals.Square, boss ? new Color(1f, 0.35f, 0.25f) : new Color(0.4f, 0.95f, 0.35f), 1f, 16);
        hpFill.transform.localPosition = hpBack.transform.localPosition;
        hpFill.transform.localScale = new Vector3(barW, 0.07f, 1f);
        transform.position = BoardLayout.PathPoint(0f);
    }

    void Update()
    {
        if (!GameManager.I.IsPlaying) return;
        float speed = baseSpeed * GameManager.I.Difficulty.speedMul;
        if (IsHardCC) speed = 0f;
        else if (IsSlowed) speed *= 1f - slowPower;
        distance += speed * Time.deltaTime;
        bob += Time.deltaTime * (speed > 0 ? 9f : 0f);
        Vector3 p = BoardLayout.PathPoint(distance);
        // 그림은 오른쪽을 보고 있으므로 왼쪽으로 갈 때 좌우 반전
        float dx = p.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.0005f) body.flipX = dx < 0f;
        transform.position = p;
        body.transform.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(bob)) * 0.06f, 0);

        // 상태 표시
        bool frozen = IsFrozen;
        tint.enabled = frozen;
        starRoot.gameObject.SetActive(IsDisabled && (hardType == CCType.Stun || hardType == CCType.AreaStun));
        if (starRoot.gameObject.activeSelf) starRoot.Rotate(0, 0, 360f * Time.deltaTime);
        bool ring = IsDisabled && (hardType == CCType.Root || hardType == CCType.Seal);
        statusFx.enabled = ring;
        if (ring) statusFx.color = hardType == CCType.Seal ? new Color(1f, 0.85f, 0.3f, 0.9f) : new Color(0.55f, 0.35f, 0.15f, 0.95f);

        Color c = Color.white;
        if (IsSlowed && !frozen) c = new Color(0.6f, 0.75f, 1f);
        if (IsBroken) c = Color.Lerp(c, new Color(1f, 0.6f, 0.5f), 0.35f);
        if (hitFlash > 0f) { hitFlash -= Time.deltaTime; c = Color.Lerp(c, Color.white * 2f, 0.6f); }
        body.color = c;
    }

    public void SetHpBar()
    {
        float barW = boss ? 1.3f : 0.55f;
        float k = Mathf.Clamp01(hp / maxHp);
        hpFill.transform.localScale = new Vector3(barW * k, 0.07f, 1f);
        hpFill.transform.localPosition = hpBack.transform.localPosition + new Vector3(-(barW * (1f - k)) / 2f, 0, 0);
    }

    public void Flash() { hitFlash = 0.06f; }
}
