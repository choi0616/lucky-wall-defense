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
    Color baseColor;

    public void Init(float hp, float speed, bool boss)
    {
        maxHp = this.hp = hp;
        this.speed = speed;
        isBoss = boss;
        baseColor = boss ? new Color(0.55f, 0.15f, 0.75f) : new Color(0.90f, 0.25f, 0.25f);
        body = Visuals.MakeSprite("Body", transform, Visuals.Circle, baseColor, boss ? 0.9f : 0.45f, 5);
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
