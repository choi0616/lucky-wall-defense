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

    // ---------- 공격 모션 ----------
    enum Motion { Swing, Thrust, Bow, Gun, Magic, Lunge }
    Motion motion;
    Transform body, weaponT;          // 몸과 무기를 따로 움직인다 (그림이 있을 때)
    Vector3 bodyBase, weaponBase;
    float animT = -1f, animDur = 0.35f;
    Vector3 animDir = Vector3.right;
    Vector3 dashOff;                  // 근접 유닛이 적에게 달려드는 거리(월드 좌표)
    const float MeleeReach = 0.7f;    // 몸 중심에서 무기 끝까지 대략의 거리
    const float MaxDash = 2.2f;
    const float ImpactAt = 0.6f;      // 동작 중 무기가 적에게 닿는 시점(0~1)
    float facing = 1f;

    // 그림 좌표(512)에서 오른손 위치 → 스프라이트 기준점
    static readonly Vector2 HandPivot = new Vector2(334f / 512f, 1f - 246f / 512f);
    // AI로 그린 유닛은 손 위치가 달라 따로 둔다 (Tools/ai/make_units.py 출력과 같게)
    static readonly System.Collections.Generic.Dictionary<string, Vector2> HandOverride =
        new System.Collections.Generic.Dictionary<string, Vector2>
        {
            { "spearman", new Vector2(364.4f / 512f, 1f - 299.5f / 512f) },
        };
    // 무기를 몸 뒤에 그리는 유닛 (주먹이 자루를 덮어 쥔 것처럼 보임)
    static readonly System.Collections.Generic.HashSet<string> WeaponBehind =
        new System.Collections.Generic.HashSet<string> { "spearman" };
    const float CharScale = 1.02f;
    static readonly Vector3 CharOffset = new Vector3(0, 0.08f, 0);

    // 창·칼·발톱처럼 붙어서 때리는 유닛: 적에게 달려들어 치고 돌아온다
    static bool IsMelee(UnitData d)
    {
        switch (d.icon)
        {
            case "spear": case "katana": case "claw": case "twinblade": case "halberd": return true;
        }
        return d.range < 2.4f;
    }

    static Motion MotionFor(UnitData d)
    {
        switch (d.icon)
        {
            case "spear": case "claw": return Motion.Thrust;
            case "bow": return Motion.Bow;
            case "musket": case "cannon": return Motion.Gun;
            case "talisman": case "fan": case "wing": case "flag": case "mask": return Motion.Magic;
            case "turtle": case "firecart": case "dragon": case "beast": return Motion.Lunge;
        }
        if (d.Attack == AttackType.Chain) return Motion.Magic;
        return Motion.Swing;
    }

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
        motion = MotionFor(d);
        var token = Art.Get("unit_" + d.id);
        var bodyArt = Art.Get("unit_" + d.id + "_body");
        var hand = HandOverride.TryGetValue(d.id, out var hp) ? hp : HandPivot;
        var wpnArt = Art.GetPivot("unit_" + d.id + "_wpn", hand);
        if (bodyArt != null && wpnArt != null)
        {
            // 몸 + 손에 든 무기 (활·깃발은 등 뒤라 몸 아래에 그린다)
            bool back = d.icon == "bow" || d.icon == "flag" || WeaponBehind.Contains(d.id);
            var b = Visuals.MakeSprite("Body", visual, bodyArt, Color.white, CharScale, 6);
            b.transform.localPosition = CharOffset;
            var w = Visuals.MakeSprite("Weapon", visual, wpnArt, Color.white, CharScale, back ? 5 : 7);
            w.transform.localPosition = CharOffset + new Vector3((hand.x - 0.5f) * CharScale, (hand.y - 0.5f) * CharScale, 0);
            body = b.transform; weaponT = w.transform;
            bodyBase = body.localPosition; weaponBase = weaponT.localPosition;
        }
        else if (token != null)
        {
            var b = Visuals.MakeSprite("Character", visual, token, Color.white, CharScale, 6);
            b.transform.localPosition = CharOffset;
            body = b.transform; bodyBase = body.localPosition;
            if (motion != Motion.Magic) motion = Motion.Lunge;
        }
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
            visual.localScale = new Vector3(s * facing, s, 1f);
        }
        if (rays != null) rays.transform.Rotate(0, 0, 25f * Time.deltaTime);
        Animate();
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
    void StartMotion(Monster target)
    {
        animDir = (target.transform.position - transform.position);
        animDir.z = 0;
        animDir = animDir.sqrMagnitude > 0.0001f ? animDir.normalized : Vector3.right;
        // 적 쪽을 바라보게 좌우 뒤집기
        if (Mathf.Abs(animDir.x) > 0.15f) facing = animDir.x >= 0 ? 1f : -1f;
        var sc = visual.localScale; sc.x = Mathf.Abs(sc.x) * facing; visual.localScale = sc;
        animDur = Mathf.Clamp(data.interval * 0.8f, 0.18f, 0.45f);
        animT = 0f;
        dashOff = Vector3.zero;
        if (IsMelee(data))
        {
            Vector3 to = target.transform.position - transform.position; to.z = 0;
            float dist = to.magnitude;
            if (dist > MeleeReach) dashOff = to / dist * Mathf.Min(dist - MeleeReach, MaxDash);
            animDur = Mathf.Clamp(data.interval * 0.8f, 0.3f, 0.5f);
        }
        if (motion == Motion.Gun && weaponT != null)
            Visuals.Burst(weaponT.position + animDir * 0.35f, 0.05f, 0.35f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.12f);
    }

    // 동작별 움직임: 0→1 진행도 k로 몸/무기 위치·회전을 정한다
    void Animate()
    {
        if (body == null) return;
        if (animT < 0f)
        {
            // 쉬는 동안 아주 살짝 숨쉬기
            float br = Mathf.Sin(Time.time * 2.2f + cell.x * 1.3f + cell.y) * 0.008f;
            visual.localPosition = Vector3.zero;
            body.localPosition = bodyBase + new Vector3(0, br, 0);
            if (weaponT != null) { weaponT.localPosition = weaponBase + new Vector3(0, br, 0); weaponT.localRotation = Quaternion.identity; }
            return;
        }
        animT += Time.deltaTime;
        float k = Mathf.Clamp01(animT / animDur);
        // 바라보는 방향 기준 로컬 방향 (visual이 뒤집혀 있으므로 x에 facing을 곱함)
        Vector3 d = new Vector3(animDir.x * facing, animDir.y, 0);
        Vector3 bOff = Vector3.zero, wOff = Vector3.zero;
        float wRot = 0f, bScaleY = 1f;
        switch (motion)
        {
            case Motion.Swing:
            {
                // 들어올렸다가(+) 크게 내려베기(-)
                if (k < 0.3f) wRot = 45f * (k / 0.3f);
                else
                {
                    float cut = Mathf.Sin(Mathf.Clamp01((k - 0.3f) / 0.45f) * Mathf.PI * 0.5f);
                    float back = k > 0.75f ? (k - 0.75f) / 0.25f : 0f;
                    wRot = Mathf.Lerp(45f, -95f, cut) * (1f - back);
                }
                bOff = d * 0.1f * Mathf.Sin(k * Mathf.PI);
                break;
            }
            case Motion.Thrust:
            {
                // 낮게 웅크리며 창끝을 앞으로 눕혔다가(준비) → 앞으로 힘껏 찌르고 → 제자리
                float ready = k < 0.3f ? Mathf.SmoothStep(0f, 1f, k / 0.3f)
                            : k > 0.75f ? 1f - Mathf.SmoothStep(0f, 1f, (k - 0.75f) / 0.25f) : 1f;
                float s = k < 0.3f ? -0.25f * (k / 0.3f)
                        : k < 0.75f ? Mathf.Sin((k - 0.3f) / 0.45f * Mathf.PI * 0.5f) : 1f - (k - 0.75f) / 0.25f;
                wRot = -62f * ready;
                // 창은 자기 자루 방향으로 미끄러지듯 나간다(손 안에서 밀어 찌르기)
                wOff = Quaternion.Euler(0, 0, wRot) * Vector3.up * (0.2f * s) + new Vector3(0, -0.04f * ready, 0);
                bOff = d * 0.08f * Mathf.Max(0f, s) + new Vector3(0, -0.03f * ready, 0);
                bScaleY = 1f - 0.08f * ready;
                break;
            }
            case Motion.Bow:
            {
                // 시위를 당겼다(몸 움츠림) 놓기
                float draw = k < 0.6f ? k / 0.6f : 1f - (k - 0.6f) / 0.4f;
                bScaleY = 1f - 0.04f * draw;
                bOff = -d * 0.04f * draw;
                wOff = -d * 0.05f * draw;
                break;
            }
            case Motion.Gun:
            {
                float r = Mathf.Exp(-k * 6f) * (1f - Mathf.Exp(-k * 60f));
                bOff = -d * 0.07f * r;
                wOff = -d * 0.08f * r;
                wRot = 20f * r;
                break;
            }
            case Motion.Magic:
            {
                float h = Mathf.Sin(k * Mathf.PI);
                bOff = new Vector3(0, 0.07f * h, 0);
                wOff = new Vector3(0, 0.1f * h, 0);
                wRot = 35f * h;
                bScaleY = 1f + 0.04f * h;
                break;
            }
            case Motion.Lunge:
            {
                float h = Mathf.Sin(k * Mathf.PI);
                bOff = d * 0.16f * h;
                bScaleY = 1f + 0.06f * h;
                wOff = bOff;
                break;
            }
        }
        // 달려들기: 빠르게 나갔다가(0~0.35) 찌르는 동안 머물고 천천히 복귀(0.8~1)
        if (dashOff != Vector3.zero)
        {
            float go = k < 0.35f ? Mathf.SmoothStep(0f, 1f, k / 0.35f)
                     : k < 0.8f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.8f) / 0.2f);
            visual.localPosition = dashOff * go;
        }
        body.localPosition = bodyBase + bOff;
        body.localScale = new Vector3(CharScale, CharScale * bScaleY, 1f);
        if (weaponT != null)
        {
            weaponT.localPosition = weaponBase + bOff + wOff;
            weaponT.localRotation = Quaternion.Euler(0, 0, wRot);
        }
        if (k >= 1f) animT = -1f;
    }

    void Attack(Monster target)
    {
        punch = 0.01f;
        StartMotion(target);
        float dmg = GameManager.I.DamageFor(this);
        Vector3 from = transform.position;
        Color col = Color.Lerp(data.Tint, Color.white, 0.35f);

        if (IsMelee(data) && (data.Attack == AttackType.Single || data.Attack == AttackType.Splash))
        {
            StartCoroutine(MeleeImpact(target, dmg, col, animDur * ImpactAt));
            var msk = data.skill;
            if (msk != null && msk.chance > 0f && Random.value < msk.chance) CastSkill(target, dmg);
            return;
        }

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

    // 무기가 적에게 닿는 순간 피해·타격 이펙트
    System.Collections.IEnumerator MeleeImpact(Monster target, float dmg, Color col, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (target == null || !target.Alive) yield break;
        Vector3 at = target.transform.position;
        Visuals.Burst(at, 0.05f, 0.42f, new Color(1f, 1f, 0.9f, 0.85f), 0.12f);
        Visuals.Swing(at, data.Attack == AttackType.Splash ? data.splash : 0.45f, col);
        if (data.Attack == AttackType.Splash) Splash(at, dmg, col);
        else OnHit(target, dmg);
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
        Vector3 from = transform.position + Vector3.up * 0.15f;
        if (sk.radius > 0f)
        {
            // 유닛에서 적까지 이어지는 줄기 → 적 위치에서 터짐
            Visuals.Tracer(from, at, new Color(col.r, col.g, col.b, 0.85f), 0.16f);
            Visuals.Burst(at, 0.2f, sk.radius, col, 0.4f);
            Visuals.Burst(at, 0.1f, sk.radius * 0.6f, new Color(1, 1, 1, 0.5f), 0.25f);
            foreach (var m in GameManager.I.MonstersInRange(at, sk.radius)) SkillHit(m, dmg * sk.damageMul);
        }
        else
        {
            Visuals.Tracer(from, at, col, 0.14f);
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
