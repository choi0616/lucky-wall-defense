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
                gm.AddCoins(Mathf.RoundToInt(3f * Mathf.Pow(2.5f, grade)), transform.position);
                cooldownLeft = Def.cooldown;
                return;
            case UnitKind.Drummer:
                cooldownLeft = Def.cooldown; // 드러머는 공격하지 않고 주변 유닛을 강화한다
                return;
        }

        Vector3 pos = transform.position;
        float range = Def.range;
        Enemy target = kind == UnitKind.Sniper ? gm.StrongestInRange(pos, range) : gm.FrontmostInRange(pos, range);
        if (target == null) { cooldownLeft = 0.05f; return; }

        float dmg = gm.DamageFor(this);
        Color c = Def.color;

        switch (kind)
        {
            case UnitKind.Archer:
            case UnitKind.Sniper:
                Visuals.Tracer(pos, target.transform.position, c, kind == UnitKind.Sniper ? 0.1f : 0.05f);
                target.Damage(dmg);
                break;
            case UnitKind.Axe:
                Visuals.Ring(pos, range, c);
                foreach (var e in gm.EnemiesInRange(pos, range)) e.Damage(dmg);
                break;
            case UnitKind.Fire:
                Visuals.Tracer(pos, target.transform.position, c, 0.08f);
                target.Damage(dmg);
                target.Burn(dmg * 0.5f, 3f);
                break;
            case UnitKind.Ice:
                Visuals.Tracer(pos, target.transform.position, c, 0.08f);
                target.Damage(dmg);
                target.Slow(0.35f + 0.05f * grade, 1.5f);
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
            Visuals.Tracer(from, cur.transform.position, Def.color, 0.06f);
            hit.Add(cur);
            from = cur.transform.position;
            cur.Damage(dmg * (i == 0 ? 1f : 0.7f));
            cur = gm.NearestEnemy(from, 2.2f, hit);
        }
    }
}
