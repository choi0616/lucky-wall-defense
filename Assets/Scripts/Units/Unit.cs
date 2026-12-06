using System.Collections.Generic;
using UnityEngine;

// 격자 위 유닛: 모양, 타겟팅, 공격/쿨타임, 스킬 발동.
public class Unit : MonoBehaviour
{
    public UnitData data;
    public Vector2Int cell;
    float cooldown;
    float punch;
    Transform visual;
    SpriteRenderer glow, rays;

    public void Init(UnitData d)
    {
        data = d;
        cooldown = Random.Range(0f, d.interval);
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        int tier = (int)d.Tier;

        if (Art.Get("unit_" + d.id) == null)
            Visuals.MakeSprite("Shadow", transform, IconFactory.Shadow, Color.white, 0.95f, 3).transform.localPosition = new Vector3(0.04f, -0.3f, 0);
        if (tier >= 2)
        {
            glow = Visuals.MakeSprite("Glow", visual, IconFactory.Glow, tier == 3 ? new Color(1f, 0.85f, 0.4f, 0.55f) : new Color(0.8f, 0.5f, 1f, 0.45f), 1.5f, 4);
        }
        if (tier == 3)
            rays = Visuals.MakeSprite("Rays", visual, IconFactory.Rays, new Color(1f, 0.9f, 0.5f, 0.5f), 1.6f, 4);
        var token = Art.Get("unit_" + d.id);
        if (token != null)
            Visuals.MakeSprite("Character", visual, token, Color.white, 1.02f, 6).transform.localPosition = new Vector3(0, 0.08f, 0);
        else
        {
            Visuals.MakeSprite("Disc", visual, IconFactory.Disc, d.Tint, 0.82f, 5);
            Visuals.MakeSprite("Ring", visual, IconFactory.TierRing(tier), Color.white, 0.9f, 6);
            Visuals.MakeSprite("Icon", visual, IconFactory.Icon(d.icon), Color.white, 0.56f, 7).transform.localPosition = new Vector3(0, 0.02f, 0);
        }
    }

    public void PopIn() { punch = -0.5f; }

    void Update()
    {
        // 등장/공격 시 살짝 튀는 연출
        if (punch != 0f)
        {
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 2.5f);
            float s = 1f + (punch < 0 ? punch : Mathf.Sin(punch * Mathf.PI) * 0.12f);
            visual.localScale = Vector3.one * s;
        }
        if (rays != null) rays.transform.Rotate(0, 0, 25f * Time.deltaTime);
        if (glow != null)
        {
            var c = glow.color; c.a = 0.4f + Mathf.Sin(Time.time * 3f + cell.x) * 0.12f; glow.color = c;
        }

        var gm = GameManager.I;
        if (gm == null || !gm.IsPlaying || gm.Dragged == this) return;
        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        var target = FindTarget();
        if (target == null) { cooldown = 0.1f; return; }
        cooldown = data.interval;
        Attack(target);
    }

    // ---------- 타겟팅 ----------
    Monster FindTarget()
    {
        var list = GameManager.I.Monsters;
        Vector3 p = transform.position;
        float r2 = data.range * data.range;
        Monster best = null;
        int seen = 0;
        foreach (var m in list)
        {
            if (!m.Alive || (m.transform.position - p).sqrMagnitude > r2) continue;
            switch (data.Target)
            {
                case Targeting.Front:
                    if (best == null || m.distance > best.distance) best = m;
                    break;
                case Targeting.Strongest:
                    if (best == null || m.hp > best.hp || (m.boss && !best.boss)) best = m;
                    break;
                case Targeting.Random:
                    seen++;
                    if (Random.Range(0, seen) == 0) best = m;
                    break;
            }
        }
        return best;
    }

    // ---------- 공격 ----------
    void Attack(Monster target)
    {
        punch = 0.01f;
        float dmg = GameManager.I.DamageFor(this);
        Vector3 from = transform.position;
        Color col = Color.Lerp(data.Tint, Color.white, 0.35f);

        switch (data.Attack)
        {
            case AttackType.Single:
                if (data.range >= 2.4f)
                {
                    bool bullet = data.icon == "musket";
                    if (bullet) Visuals.Tracer(from, target.transform.position, new Color(1f, 0.95f, 0.7f), 0.05f);
                    if (bullet) OnHit(target, dmg);
                    else Visuals.Shoot(from, target, IconFactory.Glow, col, 0.28f, 11f, (m, pos) => { if (m != null) OnHit(m, dmg); }, data.icon == "bow");
                }
                else
                {
                    Visuals.Swing(target.transform.position, 0.5f, col);
                    OnHit(target, dmg);
                }
                break;

            case AttackType.Splash:
                if (data.range >= 2.4f)
                    Visuals.Shoot(from, target, IconFactory.Glow, col, 0.32f, 9f, (m, pos) => Splash(pos, dmg, col));
                else
                {
                    Visuals.Swing(target.transform.position, data.splash, col);
                    Splash(target.transform.position, dmg, col);
                }
                break;

            case AttackType.Chain:
            {
                var hit = new HashSet<Monster>();
                Vector3 a = from;
                Monster cur = target;
                for (int i = 0; i < Mathf.Max(1, data.chain) && cur != null; i++)
                {
                    Visuals.Zigzag(a, cur.transform.position, col);
                    hit.Add(cur);
                    a = cur.transform.position;
                    OnHit(cur, dmg * (i == 0 ? 1f : 0.8f));
                    cur = GameManager.I.NearestMonster(a, 1.8f, hit);
                }
                break;
            }

            case AttackType.Line:
            {
                Vector3 dir = (target.transform.position - from).normalized;
                Vector3 end = from + dir * (data.range + 0.5f);
                Visuals.Tracer(from, end, new Color(col.r, col.g, col.b, 0.8f), data.splash * 1.2f);
                foreach (var m in GameManager.I.MonstersNearSegment(from, end, data.splash)) OnHit(m, dmg);
                break;
            }
        }

        // 스킬 발동
        var sk = data.skill;
        if (sk != null && sk.chance > 0f && Random.value < sk.chance) CastSkill(target, dmg);
    }

    void Splash(Vector3 at, float dmg, Color col)
    {
        Visuals.Burst(at, 0.1f, data.splash, new Color(col.r, col.g, col.b, 0.45f), 0.22f);
        foreach (var m in GameManager.I.MonstersInRange(at, data.splash)) OnHit(m, dmg);
    }

    void OnHit(Monster m, float dmg)
    {
        if (m == null || !m.Alive) return;
        if (data.armorBreak > 0f) CombatSystem.ApplyArmorBreak(m, data.armorBreak);
        CombatSystem.Hit(m, dmg, this, false);
        if (m.Alive) CombatSystem.ApplyCC(m, data.cc);
    }

    void CastSkill(Monster target, float dmg)
    {
        var sk = data.skill;
        if (target == null) return;
        Vector3 at = target.transform.position;
        GameManager.I.FloatText(transform.position + Vector3.up * 0.55f, sk.name, new Color(1f, 0.92f, 0.55f), 0.9f);
        Color col = SkillColor(sk.cc.Type);
        if (sk.radius > 0f)
        {
            Visuals.Burst(at, 0.2f, sk.radius, col, 0.4f);
            Visuals.Burst(at, 0.1f, sk.radius * 0.6f, new Color(1, 1, 1, 0.5f), 0.25f);
            foreach (var m in GameManager.I.MonstersInRange(at, sk.radius)) SkillHit(m, dmg * sk.damageMul);
        }
        else
        {
            Visuals.Tracer(transform.position, at, col, 0.14f);
            Visuals.Burst(at, 0.1f, 0.7f, col, 0.3f);
            SkillHit(target, dmg * sk.damageMul);
        }
    }

    void SkillHit(Monster m, float dmg)
    {
        if (m == null || !m.Alive) return;
        var sk = data.skill;
        if (sk.armorBreak > 0f) CombatSystem.ApplyArmorBreak(m, sk.armorBreak);
        CombatSystem.Hit(m, dmg, this, true);
        if (m.Alive) CombatSystem.ApplyCC(m, sk.cc);
    }

    static Color SkillColor(CCType t)
    {
        switch (t)
        {
            case CCType.Freeze: return new Color(0.6f, 0.9f, 1f, 0.7f);
            case CCType.Stun:
            case CCType.AreaStun: return new Color(1f, 0.95f, 0.4f, 0.65f);
            case CCType.Root: return new Color(0.6f, 0.4f, 0.2f, 0.7f);
            case CCType.Slow: return new Color(0.4f, 0.6f, 1f, 0.6f);
            case CCType.Seal: return new Color(1f, 0.8f, 0.3f, 0.75f);
        }
        return new Color(1f, 0.5f, 0.2f, 0.65f);
    }
}
