using UnityEngine;

// 성벽 둘레 길을 따라 계속 도는 적
public class Enemy : MonoBehaviour
{
    public float maxHp, hp, speed;
    public bool isBoss;
    public float distance;          // 출발 후 이동한 거리 (클수록 앞선 적)

    float slowUntil, slowFactor;
    float burnUntil, burnDps;
    float flashUntil;
    SpriteRenderer body;
    Transform hpFill;
    float barW;
    Color baseColor;

    public string mobName;

    public void Init(float hp, float speed, bool boss, GameConfig.Mob mob)
    {
        maxHp = this.hp = hp;
        this.speed = speed;
        isBoss = boss;
        mobName = mob.name;
        baseColor = mob.color;
        float size = mob.size;
        var outline = Visuals.MakeSprite("Outline", transform, Visuals.Circle, new Color(0.1f, 0.05f, 0.05f), size + 0.06f, 4);
        body = Visuals.MakeSprite("Body", transform, Visuals.Circle, baseColor, size, 5);
        // 눈 두 개
        for (int i = -1; i <= 1; i += 2)
        {
            var eye = Visuals.MakeSprite("Eye", transform, Visuals.Circle, boss ? new Color(1f, 0.3f, 0.2f) : Color.white, size * 0.22f, 6);
            eye.transform.localPosition = new Vector3(i * size * 0.18f, size * 0.1f, 0f);
        }
        // 체력 바
        barW = boss ? 0.9f : 0.5f;
        float barY = size * 0.5f + 0.1f;
        var bg = Visuals.MakeSprite("HpBack", transform, Visuals.Square, new Color(0f, 0f, 0f, 0.7f), 1f, 6);
        bg.transform.localPosition = new Vector3(0f, barY, 0f);
        bg.transform.localScale = new Vector3(barW + 0.04f, 0.1f, 1f);
        var fg = Visuals.MakeSprite("HpFill", transform, Visuals.Square, boss ? new Color(0.85f, 0.3f, 1f) : new Color(0.35f, 0.95f, 0.35f), 1f, 7);
        hpFill = fg.transform;
        hpFill.localPosition = new Vector3(0f, barY, 0f);
        hpFill.localScale = new Vector3(barW, 0.06f, 1f);
        transform.position = GameManager.PathPoint(0f);
    }

    void Update()
    {
        var gm = GameManager.I;
        float s = speed * gm.EnemySpeedMultiplier;
        if (Time.time < slowUntil) s *= 1f - slowFactor;
        distance += s * Time.deltaTime;
        transform.position = GameManager.PathPoint(distance);

        if (Time.time < burnUntil) Damage(burnDps * Time.deltaTime, false);

        Color col = baseColor;
        if (Time.time < slowUntil) col = Color.Lerp(col, new Color(0.4f, 0.8f, 1f), 0.55f);
        if (Time.time < burnUntil) col = Color.Lerp(col, new Color(1f, 0.6f, 0.1f), 0.35f + 0.25f * Mathf.Sin(Time.time * 20f));
        if (Time.time < flashUntil) col = Color.white;
        body.color = col;

        float r = Mathf.Clamp01(hp / maxHp);
        hpFill.localScale = new Vector3(barW * r, 0.06f, 1f);
        hpFill.localPosition = new Vector3(-barW * (1f - r) / 2f, hpFill.localPosition.y, 0f);
    }

    public void Damage(float amount, bool showHit = true)
    {
        if (hp <= 0f) return;
        if (isBoss) amount *= GameManager.I.BossDamageMultiplier;
        hp -= amount;
        if (showHit) flashUntil = Time.time + 0.05f;
        if (hp <= 0f) GameManager.I.OnEnemyKilled(this);
    }

    public void Slow(float factor, float duration)
    {
        slowFactor = Mathf.Max(factor, Time.time < slowUntil ? slowFactor : 0f);
        slowUntil = Time.time + duration;
    }

    public void Burn(float dps, float duration)
    {
        burnDps = Mathf.Max(dps, Time.time < burnUntil ? burnDps : 0f);
        burnUntil = Time.time + duration;
    }
}
