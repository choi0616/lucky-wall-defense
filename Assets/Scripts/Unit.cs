using System.Collections.Generic;
using UnityEngine;

// 성벽 안 칸에 놓이는 수비 유닛
public class Unit : MonoBehaviour
{
    public UnitKind kind;
    public int grade;
    public Vector2Int cell;

    float cooldownLeft;
    SpriteRenderer body, border;

    public UnitDef Def => GameConfig.Units[(int)kind];

    public void Init(UnitKind kind, int grade, Vector2Int cell)
    {
        this.kind = kind;
        this.grade = grade;
        this.cell = cell;
        border = Visuals.MakeSprite("Border", transform, Visuals.Square, GameConfig.GradeColors[grade], 0.9f, 2);
        body = Visuals.MakeSprite("Body", transform, Visuals.Square, Def.color, 0.72f, 3);
        transform.position = GameManager.CellPos(cell);
        cooldownLeft = Random.Range(0f, Def.cooldown);
    }

    SpriteRenderer halo;

    public void SetSelected(bool on)
    {
        if (halo == null)
        {
            halo = Visuals.MakeSprite("Halo", transform, Visuals.Square, new Color(1f, 1f, 1f, 0.9f), 1.04f, 1);
        }
        halo.enabled = on;
    }

    public void SetDragging(bool dragging)
    {
        border.sortingOrder = dragging ? 30 : 2;
        body.sortingOrder = dragging ? 31 : 3;
        transform.localScale = Vector3.one * (dragging ? 1.15f : 1f);
    }

    void Update()
    {
        var gm = GameManager.I;
        if (gm.dragged == this) return;

        cooldownLeft -= Time.deltaTime * gm.AttackSpeedMultiplier;
        if (cooldownLeft > 0f) return;

        switch (kind)
        {
            case UnitKind.Merchant:
                int earn = Mathf.RoundToInt(3f * Mathf.Pow(2.5f, grade));
                gm.AddCoins(earn, transform.position);
                Visuals.Burst(transform.position, 0.2f, 0.6f, new Color(1f, 0.85f, 0.2f, 0.6f), 0.35f);
                cooldownLeft = Def.cooldown;
                return;
            case UnitKind.Drummer:
                // 공격하지 않고 주변 유닛을 강화한다. 북소리처럼 퍼지는 원으로 보여준다.
                Visuals.Burst(transform.position, 0.3f, 1.5f, new Color(0.8f, 0.4f, 0.85f, 0.35f), 0.5f);
                cooldownLeft = Def.cooldown;
                return;
        }

        Vector3 pos = transform.position;
        float range = Def.range;
        Enemy target = kind == UnitKind.Sniper ? gm.StrongestInRange(pos, range) : gm.FrontmostInRange(pos, range);
        if (target == null) { cooldownLeft = 0.05f; return; }

        float dmg = gm.DamageFor(this);
        Color c = Def.color;
        int g = grade;

        switch (kind)
        {
            case UnitKind.Archer:
                // 화살: 가늘고 빠른 탄
                Visuals.Shoot(pos, target, Visuals.Square, c, 0.12f, 16f, (e, at) => { if (e != null) e.Damage(dmg); }, true);
                break;
            case UnitKind.Sniper:
                // 저격: 굵은 선 + 맞은 곳 섬광
                Visuals.Tracer(pos, target.transform.position, Color.white, 0.12f);
                Visuals.Burst(pos, 0.15f, 0.45f, new Color(1f, 1f, 0.8f, 0.8f), 0.12f);
                Visuals.Burst(target.transform.position, 0.1f, 0.7f, new Color(1f, 1f, 1f, 0.9f), 0.15f);
                target.Damage(dmg);
                break;
            case UnitKind.Axe:
                // 도끼: 회전하며 퍼지는 베기
                Visuals.Swing(pos, range, c);
                foreach (var e in gm.EnemiesInRange(pos, range)) e.Damage(dmg);
                break;
            case UnitKind.Fire:
                // 불덩이: 날아가서 폭발
                Visuals.Shoot(pos, target, Visuals.Circle, c, 0.28f, 8f, (e, at) =>
                {
                    Visuals.Burst(at, 0.2f, 0.8f, new Color(1f, 0.5f, 0.1f, 0.7f), 0.25f);
                    if (e != null) { e.Damage(dmg); e.Burn(dmg * 0.5f, 3f); }
                });
                break;
            case UnitKind.Ice:
                // 얼음 구슬: 맞으면 서리 원
                Visuals.Shoot(pos, target, Visuals.Circle, new Color(0.75f, 0.95f, 1f), 0.22f, 9f, (e, at) =>
                {
                    Visuals.Burst(at, 0.3f, 0.6f, new Color(0.6f, 0.9f, 1f, 0.6f), 0.3f);
                    if (e != null) { e.Damage(dmg); e.Slow(0.35f + 0.05f * g, 1.5f); }
                });
                break;
            case UnitKind.Lightning:
                ChainLightning(target, dmg, 2 + grade);
                break;
        }
        cooldownLeft = Def.cooldown;
    }

    void ChainLightning(Enemy first, float dmg, int extraJumps)
    {
        var gm = GameManager.I;
        var hit = new HashSet<Enemy>();
        Vector3 from = transform.position;
        Enemy cur = first;
        for (int i = 0; i <= extraJumps && cur != null; i++)
        {
            Visuals.Zigzag(from, cur.transform.position, Def.color);
            hit.Add(cur);
            from = cur.transform.position;
            cur.Damage(dmg * (i == 0 ? 1f : 0.7f));
            cur = gm.NearestEnemy(from, 2.2f, hit);
        }
    }
}
