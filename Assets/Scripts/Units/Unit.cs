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
    enum Motion { Swing, Thrust, Bow, Gun, Magic, Lunge, Flap, Pounce, Vehicle }
    Motion motion;
    Transform body, weaponT;          // 몸과 무기를 따로 움직인다 (그림이 있을 때)
    Vector3 bodyBase, weaponBase;
    Transform armT;                   // 앞팔(있으면): 손이 무기를 따라가도록 펴고 돌린다
    Vector3 armBase, armRest;         // 팔꿈치 위치, 팔꿈치→손 기본 벡터(로컬)
    float animT = -1f, animDur = 0.35f;
    Vector3 animDir = Vector3.right;
    float aimRot;                     // 찌르기: 창끝이 적을 향하는 각도
    float thrustExt;                  // 찌르기: 창이 적까지 뻗어 나가는 길이(로컬)
    const float SpearReach = 0.62f;   // 손에서 창끝까지(그림 기준, CharScale 1일 때)
    const float MaxSlide = 0.17f;     // 손이 자루 끝을 잡을 때까지 창을 밀어낼 수 있는 길이
    const float MaxStretch = 1.6f;    // 찌르는 순간 창을 길게 늘여 속도감(애니메이션 스미어)
    float thrustSlide, thrustStretch = 1f;
    const float ImpactAt = 0.42f;     // 동작 중 무기가 적에게 닿는 시점(0~1)
    float facing = 1f;

    // 그림 좌표(512)에서 오른손 위치 → 스프라이트 기준점
    static readonly Vector2 HandPivot = new Vector2(334f / 512f, 1f - 246f / 512f);
    // AI로 그린 유닛은 손 위치가 달라 따로 둔다 (Tools/ai/make_units.py 출력과 같게)
    static readonly System.Collections.Generic.Dictionary<string, Vector2> HandOverride =
        new System.Collections.Generic.Dictionary<string, Vector2>
        {
            { "spearman", new Vector2(364.4f / 512f, 1f - 299.5f / 512f) },
            // Tools/ai/rigs.py: 무기를 떼어 코드로 그린 유닛
            { "archer", new Vector2(368f / 512f, 1f - 336f / 512f) },
            { "ronin", new Vector2(333f / 512f, 1f - 368f / 512f) },
            { "gunner", new Vector2(318f / 512f, 1f - 272f / 512f) },
            { "cannoneer", new Vector2(346f / 512f, 1f - 398f / 512f) },
            // AI가 그린 무기를 잘라 낸 유닛 (rigs.py CUTS)
            { "beastman", new Vector2(322f / 512f, 1f - 292f / 512f) },
            { "gwonyul", new Vector2(356f / 512f, 1f - 278f / 512f) },
            { "yisunsin", new Vector2(192f / 512f, 1f - 372f / 512f) },
            { "torano", new Vector2(185f / 512f, 1f - 385f / 512f) },
            { "a_torano", new Vector2(160f / 512f, 1f - 360f / 512f) },
            { "sihochung", new Vector2(195f / 512f, 1f - 370f / 512f) },
            { "a_siho", new Vector2(165f / 512f, 1f - 300f / 512f) },
            { "jiguk", new Vector2(184f / 512f, 1f - 382f / 512f) },
            { "budong", new Vector2(185f / 512f, 1f - 380f / 512f) },
            { "zhuge", new Vector2(158f / 512f, 1f - 338f / 512f) },
            { "shaman", new Vector2(152f / 512f, 1f - 340f / 512f) },
            { "taoist", new Vector2(285f / 512f, 1f - 320f / 512f) },
        };
    // 손(기준점)에서 칼끝·총구까지 (무기 스프라이트 로컬 좌표 = 픽셀/512)
    static readonly Dictionary<string, Vector2> WeaponTip = new Dictionary<string, Vector2>
    {
        { "ronin", new Vector2(72.1f / 512f, 197.5f / 512f) },
        { "gunner", new Vector2(118f / 512f, 7.5f / 512f) },
        { "cannoneer", new Vector2(101.4f / 512f, 17.9f / 512f) },
        { "beastman", new Vector2(38f / 512f, 172f / 512f) },
        { "gwonyul", new Vector2(0f / 512f, 212f / 512f) },
        { "zhuge", new Vector2(-28f / 512f, 168f / 512f) },
        { "shaman", new Vector2(-17f / 512f, 55f / 512f) },
        { "taoist", new Vector2(63f / 512f, 2f / 512f) },
    };
    // 칼을 휘두르는 각도(치켜들기, 내려베기). 왼손에 든 칼은 머리 위로 크게 돌려 앞으로 벤다
    static readonly Dictionary<string, Vector2> SwingArc = new Dictionary<string, Vector2>
    {
        { "ronin", new Vector2(80f, -125f) },
        { "yisunsin", new Vector2(20f, -190f) }, { "torano", new Vector2(30f, -150f) }, { "a_torano", new Vector2(20f, -170f) },
        { "sihochung", new Vector2(20f, -175f) }, { "a_siho", new Vector2(25f, -130f) }, { "jiguk", new Vector2(20f, -170f) },
        { "budong", new Vector2(20f, -180f) },
    };
    // 술법 유닛이 부채·지팡이·구슬을 앞으로 휘두르는 각도
    static readonly Dictionary<string, float> MagicRot = new Dictionary<string, float>
    {
        { "zhuge", -60f }, { "shaman", -40f }, { "taoist", 0f },
    };
    // 무기 종류와 다른 모션을 쓰는 유닛
    static readonly Dictionary<string, Motion> MotionOverride = new Dictionary<string, Motion>
    {
        { "gwonyul", Motion.Thrust }, { "damun", Motion.Magic }, { "hangsamse", Motion.Magic },
        { "phoenix", Motion.Flap }, { "zhuque", Motion.Flap }, { "gungi", Motion.Flap },
        { "qinglong", Motion.Pounce }, { "hundun", Motion.Pounce }, { "taotie", Motion.Pounce },
        { "turtle", Motion.Vehicle }, { "firecart", Motion.Vehicle },
    };
    const float BowTipX = -24.2f / 512f, BowTipY = 116.2f / 512f;  // 활 양 끝(시위 거는 곳)
    const float CannonRest = 10f;     // 포신이 그림에서 이미 들려 있는 각도
    Transform strTop, strBot, arrowT; // 활시위 두 줄 + 걸어 둔 화살
    float gunAim;                     // 활·총·포가 적을 겨누는 각도
    bool swingFx;
    // 앞팔을 따로 움직이는 유닛: 팔꿈치(소매 이음매) 위치
    static readonly System.Collections.Generic.Dictionary<string, Vector2> ArmPivot =
        new System.Collections.Generic.Dictionary<string, Vector2>
        {
            { "spearman", new Vector2(318f / 512f, 1f - 297f / 512f) },
        };
    // 무기를 몸 뒤에 그리는 유닛 (주먹이 자루를 덮어 쥔 것처럼 보임)
    static readonly System.Collections.Generic.HashSet<string> WeaponBehind =
        new System.Collections.Generic.HashSet<string>
        { "spearman", "ronin", "gunner", "beastman", "gwonyul", "yisunsin", "torano", "a_torano", "sihochung", "a_siho",
          "jiguk", "budong", "zhuge", "shaman" };
    const float CharScale = 1.3f;
    static readonly Vector3 CharOffset = new Vector3(0, 0.16f, 0);

    // 창·칼·발톱처럼 붙어서 때리는 유닛: 적에게 달려들어 치고 돌아온다
    public static bool IsMelee(UnitData d)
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
            case "talisman": case "fan": case "wing": case "flag": case "mask": case "thunder": return Motion.Magic;
            case "turtle": case "firecart": return Motion.Vehicle;
            case "dragon": case "beast": return Motion.Pounce;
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
            // 에픽 보라, 전설 금색, 신화 붉은 금색, 초월 무지갯빛 흰색
            Color gc = tier == 2 ? new Color(0.8f, 0.5f, 1f, 0.45f) : tier == 3 ? new Color(1f, 0.85f, 0.4f, 0.55f)
                     : tier == 4 ? new Color(1f, 0.55f, 0.35f, 0.6f) : new Color(0.85f, 1f, 1f, 0.7f);
            glow = Visuals.MakeSprite("Glow", visual, IconFactory.Glow, gc, tier >= 5 ? 1.8f : 1.5f, 4);
        }
        if (tier >= 3)
            rays = Visuals.MakeSprite("Rays", visual, IconFactory.Rays, new Color(1f, 0.9f, 0.5f, 0.5f), 1.6f, 4);
        motion = MotionOverride.TryGetValue(d.id, out var mo) ? mo : MotionFor(d);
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
            var armArt = ArmPivot.TryGetValue(d.id, out var ap) ? Art.GetPivot("unit_" + d.id + "_arm", ap) : null;
            if (armArt != null)
            {
                var a = Visuals.MakeSprite("Arm", visual, armArt, Color.white, CharScale, 8);
                armBase = CharOffset + new Vector3((ap.x - 0.5f) * CharScale, (ap.y - 0.5f) * CharScale, 0);
                a.transform.localPosition = armBase;
                armT = a.transform;
                armRest = weaponBase - armBase;
            }
            if (d.icon == "bow")
            {
                var sc = new Color(0.97f, 0.94f, 0.86f);
                strTop = Visuals.MakeSprite("String", weaponT, Visuals.Square, sc, 1f, 7).transform;
                strBot = Visuals.MakeSprite("String", weaponT, Visuals.Square, sc, 1f, 7).transform;
                arrowT = Visuals.MakeSprite("Arrow", weaponT, IconFactory.Arrow, Color.white, 0.3f, 8).transform;
                arrowT.gameObject.SetActive(false);
                SetString(0f);
            }
        }
        else if (token != null)
        {
            var b = Visuals.MakeSprite("Character", visual, token, Color.white, CharScale, 6);
            b.transform.localPosition = CharOffset;
            body = b.transform; bodyBase = body.localPosition;
            // 한 장짜리 그림: 무기 종류별 모션을 몸 전체로 표현한다(창·칼은 기울며 달려드는 느낌)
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
        cooldown = data.interval / Meta.ItemSpdMul(data.id);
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
        if (IsMelee(data))
            animDur = Mathf.Clamp(data.interval * 0.85f, 0.38f, 0.6f);
        if (motion == Motion.Thrust && weaponT != null)
        {
            // 손 위치 기준으로 적을 겨누고, 창끝이 적 가장자리에 닿을 만큼 뻗는다
            Vector3 hand = weaponT.parent.TransformPoint(weaponBase);
            Vector3 to = target.transform.position - hand; to.z = 0;
            float dist = to.magnitude;
            Vector3 dl = new Vector3(to.x * facing, to.y, 0f) / Mathf.Max(dist, 0.001f);
            aimRot = -Mathf.Atan2(dl.x, dl.y) * Mathf.Rad2Deg;
            float scale = Mathf.Abs(visual.lossyScale.y);
            float reach = WeaponTip.TryGetValue(data.id, out var tip) ? tip.magnitude : SpearReach;
            thrustExt = Mathf.Max(0f, (dist - 0.25f) / scale - reach * CharScale);
            // 먼저 자루를 밀어내고, 모자라면 창을 늘여 닿게 한다(남는 거리는 타격 때 빛줄기로 잇는다)
            thrustSlide = Mathf.Min(thrustExt, MaxSlide);
            float rest = thrustExt - thrustSlide;
            thrustStretch = Mathf.Min(1f + rest / ((reach * CharScale) + thrustSlide), MaxStretch);
        }
        swingFx = false;
        if (weaponT != null && (motion == Motion.Bow || motion == Motion.Gun))
        {
            animDur = Mathf.Clamp(data.interval * 0.85f, 0.4f, 0.8f);
            Vector3 hand = weaponT.parent.TransformPoint(weaponBase);
            Vector3 to = target.transform.position - hand;
            float a = Mathf.Atan2(to.y, to.x * facing) * Mathf.Rad2Deg;
            gunAim = data.icon == "cannon" ? Mathf.Clamp(a - CannonRest, -15f, 30f) : Mathf.Clamp(a, -40f, 40f);
        }
        if (motion == Motion.Gun && weaponT == null)
            Visuals.Burst((weaponT != null ? weaponT.position : transform.position + Vector3.up * 0.2f) + animDir * (weaponT != null ? 0.35f : 0.55f),
                          0.05f, 0.35f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.12f);
    }

    // 동작별 움직임: 0→1 진행도 k로 몸/무기 위치·회전을 정한다
    void Animate()
    {
        if (body == null) return;
        if (animT < 0f)
        {
            // 쉬는 동안 아주 살짝 숨쉬기
            float br = Mathf.Sin(Time.time * 2.2f + cell.x * 1.3f + cell.y) * 0.008f;
            body.localPosition = bodyBase + new Vector3(0, br, 0);
            body.localRotation = Quaternion.identity;
            if (weaponT != null) { weaponT.localPosition = weaponBase + new Vector3(0, br, 0); weaponT.localRotation = Quaternion.identity; weaponT.localScale = new Vector3(CharScale, CharScale, 1f); }
            if (strTop != null) { SetString(0f); arrowT.gameObject.SetActive(false); }
            if (armT != null) { armT.localPosition = armBase + new Vector3(0, br, 0); armT.localRotation = Quaternion.identity; armT.localScale = new Vector3(CharScale, CharScale, 1f); }
            return;
        }
        animT += Time.deltaTime;
        float k = Mathf.Clamp01(animT / animDur);
        // 바라보는 방향 기준 로컬 방향 (visual이 뒤집혀 있으므로 x에 facing을 곱함)
        Vector3 d = new Vector3(animDir.x * facing, animDir.y, 0);
        Vector3 bOff = Vector3.zero, wOff = Vector3.zero;
        float wRot = 0f, bScaleY = 1f, wStretch = 1f, bScaleX = 1f, bRot = 0f;
        switch (motion)
        {
            case Motion.Swing:
            {
                // 천천히 들어올렸다가(+50°) 빠르게 내려베고(-100°) 부드럽게 원위치
                // 칼을 따로 든 유닛은 머리 위로 크게 치켜들었다 앞으로 깊게 내려벤다
                float up = 50f, down = -100f;
                if (weaponT != null) { var arc = SwingArc.TryGetValue(data.id, out var sa) ? sa : new Vector2(80f, -125f); up = arc.x; down = arc.y; }
                if (k < 0.3f) wRot = up * EaseInOut(k / 0.3f);
                else if (k < 0.42f) wRot = Mathf.Lerp(up, down, EaseOut((k - 0.3f) / 0.12f));
                else if (k < 0.55f) wRot = down;
                else wRot = down * (1f - EaseInOut((k - 0.55f) / 0.45f));
                if (weaponT != null && !swingFx && k >= 0.33f)
                {
                    // 내려베는 순간 칼날 궤적
                    swingFx = true;
                    float ang = Mathf.Atan2(animDir.y, animDir.x) * Mathf.Rad2Deg;
                    Visuals.Flash(weaponT.position + animDir * 0.22f + Vector3.up * 0.05f, IconFactory.Slash,
                                  new Color(1f, 1f, 1f, 0.85f), ang - 20f * facing, 0.5f, 0.8f, 0.14f, -300f * facing);
                }
                float lean = k < 0.3f ? -EaseInOut(k / 0.3f) * 0.3f : Mathf.Sin(Mathf.Clamp01((k - 0.3f) / 0.7f) * Mathf.PI);
                bOff = d * 0.08f * lean;
                bScaleY = 1f - 0.04f * Mathf.Abs(lean);
                break;
            }
            case Motion.Thrust:
            {
                // 0~0.28 준비: 웅크리며 창을 적 쪽으로 겨누고 살짝 뒤로 당김 (부드럽게)
                // 0.28~0.42 찌르기: 빠르게 뻗음(감속 곡선)  0.42~0.55 멈춤  0.55~1 천천히 복귀
                float aim, pull, reach;
                if (k < 0.28f) { float t = EaseInOut(k / 0.28f); aim = t; pull = t; reach = 0f; }
                else if (k < 0.42f) { float t = EaseOut((k - 0.28f) / 0.14f); aim = 1f; pull = 1f - t; reach = t; }
                else if (k < 0.55f) { aim = 1f; pull = 0f; reach = 1f; }
                else { float t = EaseInOut((k - 0.55f) / 0.45f); aim = 1f - t; pull = 0f; reach = 1f - t; }
                wRot = aimRot * aim;
                Vector3 axis = Quaternion.Euler(0, 0, wRot) * Vector3.up;
                wOff = axis * (thrustSlide * reach - 0.05f * pull) + new Vector3(0, -0.05f * aim, 0);
                wStretch = 1f + (thrustStretch - 1f) * reach;
                bOff = d * (0.06f * reach - 0.04f * pull) + new Vector3(0, -0.035f * aim, 0);
                bScaleY = 1f - 0.07f * aim + 0.03f * reach;
                break;
            }
            case Motion.Bow when weaponT != null:
            {
                // 활을 들어 겨누고 → 시위를 끝까지 당겼다가 → 놓으면 시위가 떨리며 원위치
                float aim = k < 0.15f ? EaseInOut(k / 0.15f) : k < 0.72f ? 1f : 1f - EaseInOut((k - 0.72f) / 0.28f);
                wRot = gunAim * aim;
                float pull = k < 0.1f ? 0f : k < 0.55f ? EaseInOut((k - 0.1f) / 0.45f) : 0f;
                float after = k - 0.55f;
                float vib = after > 0f ? Mathf.Sin(after * 110f) * Mathf.Exp(-after * 16f) * 0.025f : 0f;
                SetString(pull * 0.16f + vib);
                arrowT.gameObject.SetActive(k >= 0.06f && k < 0.55f);
                bOff = -d * 0.03f * pull;
                bScaleY = 1f - 0.03f * pull;
                if (after > 0f) wOff = d * 0.03f * Mathf.Exp(-after * 12f);
                break;
            }
            case Motion.Gun when weaponT != null:
            {
                // 겨눔 → 발사 순간 강한 반동(총은 총구가 튀어오르고, 포는 포신이 뒤로 밀림) → 천천히 원위치
                bool can = data.icon == "cannon";
                float aim = k < 0.18f ? EaseInOut(k / 0.18f) : k < 0.7f ? 1f : 1f - EaseInOut((k - 0.7f) / 0.3f);
                float t = k - 0.2f;
                float r = t < 0f ? 0f : Mathf.Exp(-t * 9f) * (1f - Mathf.Exp(-t * 90f));
                wRot = gunAim * aim + (can ? 5f : 18f) * r;
                Vector3 axis = Quaternion.Euler(0, 0, wRot) * Vector3.right;
                wOff = -axis * (can ? 0.1f : 0.05f) * r;
                bOff = -d * (can ? 0.012f : 0.04f) * r;
                bScaleY = 1f - (can ? 0.02f : 0.035f) * r;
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
                if (weaponT != null && MagicRot.TryGetValue(data.id, out var mr))
                {
                    // 들어 올렸다가(뒤로 젖힘) 앞으로 크게 휘둘러 기운을 보낸다
                    float lift = k < 0.35f ? EaseInOut(k / 0.35f) : 1f - EaseInOut((k - 0.35f) / 0.65f);
                    float swing = k < 0.35f ? -0.35f * EaseInOut(k / 0.35f) : k < 0.5f ? Mathf.Lerp(-0.35f, 1f, EaseOut((k - 0.35f) / 0.15f)) : 1f - EaseInOut((k - 0.5f) / 0.5f);
                    wRot = mr * swing;
                    wOff = new Vector3(0, 0.08f * lift, 0) + (mr == 0f ? d * 0.12f * Mathf.Max(0f, swing) : Vector3.zero);
                }
                break;
            }
            case Motion.Flap:
            {
                // 떠오르며 날개를 두 번 퍼덕이고(위아래로 늘었다 줄었다) 앞으로 살짝 돌진
                float h = Mathf.Sin(k * Mathf.PI);
                float flap = Mathf.Sin(k * Mathf.PI * 4f);
                bOff = new Vector3(0, 0.1f * h + 0.025f * flap, 0) + d * 0.1f * Mathf.Max(0f, Mathf.Sin((k - 0.35f) / 0.65f * Mathf.PI));
                bScaleY = 1f + 0.07f * flap;
                bScaleX = 1f - 0.05f * flap;
                break;
            }
            case Motion.Pounce:
            {
                // 웅크렸다가(납작) 앞으로 덮치고(길쭉, 앞으로 기울임) 천천히 돌아옴
                if (k < 0.35f) { float c = EaseInOut(k / 0.35f); bOff = -d * 0.05f * c; bScaleY = 1f - 0.13f * c; bScaleX = 1f + 0.07f * c; bRot = 6f * c; }
                else if (k < 0.55f)
                {
                    float t = EaseOut((k - 0.35f) / 0.2f);
                    bOff = Vector3.Lerp(-d * 0.05f, d * 0.2f, t) + new Vector3(0, 0.1f * Mathf.Sin(t * Mathf.PI), 0);
                    bScaleY = Mathf.Lerp(0.87f, 1.1f, t); bScaleX = Mathf.Lerp(1.07f, 0.93f, t); bRot = Mathf.Lerp(6f, -12f, t);
                }
                else { float t = EaseInOut((k - 0.55f) / 0.45f); bOff = d * 0.2f * (1f - t); bScaleY = Mathf.Lerp(1.1f, 1f, t); bScaleX = Mathf.Lerp(0.93f, 1f, t); bRot = -12f * (1f - t); }
                break;
            }
            case Motion.Vehicle:
            {
                // 발사 반동: 뒤로 밀리며 앞이 들리고, 통통 튀었다 제자리
                float t = k - 0.1f;
                float r = t < 0f ? 0f : Mathf.Exp(-t * 7f) * (1f - Mathf.Exp(-t * 70f));
                float bounce = t < 0f ? 0f : Mathf.Abs(Mathf.Sin(t * 14f)) * Mathf.Exp(-t * 5f);
                bOff = -d * 0.09f * r + new Vector3(0, 0.03f * bounce, 0);
                bRot = 7f * r;
                bScaleY = 1f - 0.05f * r + 0.03f * bounce;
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
        body.localPosition = bodyBase + bOff;
        body.localScale = new Vector3(CharScale * bScaleX, CharScale * bScaleY, 1f);
        if (weaponT == null)
        {
            // 무기가 따로 없으면 몸을 기울여 휘두름·반동을 보여준다
            float tilt = motion == Motion.Swing ? -wRot * 0.14f
                       : motion == Motion.Thrust ? -wRot * 0.1f
                       : motion == Motion.Gun ? wRot * 0.5f : bRot;
            body.localRotation = Quaternion.Euler(0, 0, tilt);
            if (motion == Motion.Thrust || motion == Motion.Swing) body.localPosition += d * 0.1f * Mathf.Sin(k * Mathf.PI);
        }
        if (weaponT != null)
        {
            weaponT.localPosition = weaponBase + bOff + wOff;
            weaponT.localRotation = Quaternion.Euler(0, 0, wRot);
            weaponT.localScale = new Vector3(CharScale, CharScale * wStretch, 1f);
        }
        if (armT != null)
        {
            // 팔꿈치는 몸과 함께, 손은 무기 손잡이를 따라감 → 그 사이를 팔이 펴지며 잇는다
            Vector3 v = armRest + wOff;
            float ang = Mathf.Atan2(v.y, v.x) - Mathf.Atan2(armRest.y, armRest.x);
            float len = Mathf.Clamp(v.magnitude / armRest.magnitude, 0.6f, 2.4f);
            armT.localPosition = armBase + bOff;
            armT.localRotation = Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg);
            armT.localScale = new Vector3(CharScale * len, CharScale, 1f);
        }
        if (k >= 1f) animT = -1f;
    }

    // 시위: 양 끝에서 당긴 지점(nock)까지 두 줄, 화살은 nock에 걸림
    void SetString(float pull)
    {
        if (strTop == null) return;
        var nock = new Vector2(BowTipX - pull, 0f);
        Seg(strTop, new Vector2(BowTipX, BowTipY), nock);
        Seg(strBot, new Vector2(BowTipX, -BowTipY), nock);
        arrowT.localPosition = new Vector3(nock.x + 0.13f, 0f, 0f);
        arrowT.localRotation = Quaternion.identity;
    }

    static void Seg(Transform t, Vector2 a, Vector2 b)
    {
        Vector2 v = b - a;
        t.localPosition = (Vector3)((a + b) * 0.5f);
        t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(v.magnitude, 0.011f, 1f);
    }

    static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }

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
            TrySkills(target, dmg);
            return;
        }

        switch (data.Attack)
        {
            case AttackType.Single:
            case AttackType.Splash:
                if (data.range >= 2.4f)
                    StartCoroutine(Ranged(target, dmg, col, data.Attack == AttackType.Splash));
                else
                    StartCoroutine(MeleeImpact(target, dmg, col, animDur * ImpactAt));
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
        TrySkills(target, dmg);
    }

    // 무기가 적에게 닿는 순간 피해·타격 이펙트
    System.Collections.IEnumerator MeleeImpact(Monster target, float dmg, Color col, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (target == null || !target.Alive) yield break;
        Vector3 to = target.transform.position - transform.position; to.z = 0;
        if ((weaponT == null || motion == Motion.Swing) && to.magnitude > 1.1f)
        {
            // 한 장짜리 그림의 근접 유닛: 멀리 있는 적에게는 칼바람(할퀴기는 기운)이 날아가 닿는다
            bool claw = data.icon == "claw";
            Vector3 src = weaponT != null ? weaponT.position : transform.position + Vector3.up * 0.2f;
            Visuals.Fly(src + to.normalized * 0.35f, target,
                        claw ? IconFactory.Claw : IconFactory.Slash, new Color(1f, 1f, 1f, 0.9f), claw ? 0.45f : 0.55f, 16f,
                        (m, pos) => { if (m != null) Impact(m, dmg, col); }, true, 0f, new Color(col.r, col.g, col.b, 0.3f));
            yield break;
        }
        Impact(target, dmg, col);
    }

    void Impact(Monster target, float dmg, Color col)
    {
        if (target == null || !target.Alive) return;
        Vector3 at = target.transform.position;
        if (motion == Motion.Thrust && weaponT != null)
        {
            // 창끝에서 적까지 짧은 찌르기 빛줄기
            Vector3 tip = weaponT.TransformPoint(WeaponTip.TryGetValue(data.id, out var tl) ? (Vector3)tl : new Vector3(0f, 0.56f, 0f));  // 손→창끝
            if ((at - tip).sqrMagnitude > 0.04f) Visuals.Tracer(tip, at, new Color(1f, 1f, 0.92f, 0.8f), 0.08f);
        }
        Vector3 dir = at - transform.position; dir.z = 0;
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        switch (data.icon)
        {
            case "katana": case "twinblade": case "halberd":
                // 칼날 궤적(초승달)이 적 위를 크게 지나감
                Visuals.Flash(at - dir.normalized * 0.1f, IconFactory.Slash, new Color(1f, 1f, 1f, 0.95f), ang + 25f, 0.55f, 1.0f, 0.18f, -260f);
                if (data.icon == "twinblade")
                    Visuals.Flash(at, IconFactory.Slash, new Color(col.r, col.g, col.b, 0.9f), ang - 25f, 0.5f, 0.9f, 0.2f, 260f);
                break;
            case "claw":
                Visuals.Flash(at, IconFactory.Claw, new Color(1f, 0.92f, 0.85f, 0.95f), ang - 10f, 0.5f, 0.75f, 0.22f);
                break;
        }
        Visuals.Burst(at, 0.05f, 0.42f, new Color(1f, 1f, 0.9f, 0.85f), 0.12f);
        if (data.Attack == AttackType.Splash) Splash(at, dmg, col);
        else OnHit(target, dmg);
    }

    // 원거리: 무기별 발사 시점·탄·이펙트
    System.Collections.IEnumerator Ranged(Monster target, float dmg, Color col, bool splash)
    {
        string ic = data.icon;
        bool rig = weaponT != null && (ic == "bow" || ic == "musket" || ic == "cannon");
        float release = ic == "bow" ? (rig ? 0.55f : 0.6f) : ic == "musket" || ic == "cannon" ? (rig ? 0.2f : 0.12f)
                      : motion == Motion.Vehicle ? 0.12f : motion == Motion.Pounce ? 0.45f : motion == Motion.Flap ? 0.5f
                      : motion == Motion.Thrust ? ImpactAt : motion == Motion.Magic ? (weaponT != null ? 0.45f : 0.4f) : 0.35f;
        bool magic = motion == Motion.Magic;
        if (magic) Visuals.Burst(transform.position + Vector3.down * 0.25f, 0.1f, 0.6f, new Color(col.r, col.g, col.b, 0.5f), animDur * 0.6f);
        yield return new WaitForSeconds(animDur * release);
        if (target == null || !target.Alive) yield break;
        Vector3 dir = target.transform.position - transform.position; dir.z = 0; dir.Normalize();
        Vector3 from = transform.position + Vector3.up * 0.28f + dir * 0.35f;
        if (rig)
        {
            // 화살은 시위에 걸린 자리에서, 총알·포탄은 총구에서 나간다
            if (ic == "bow" && arrowT != null) from = arrowT.position;
            else if (WeaponTip.TryGetValue(data.id, out var tp)) from = weaponT.TransformPoint(tp);
            from.z = 0f;
        }
        else if (weaponT != null)
        {
            // 칼끝·부채·지팡이·구슬에서 기운이 나간다
            from = WeaponTip.TryGetValue(data.id, out var tp2) ? weaponT.TransformPoint(tp2) : weaponT.position + dir * 0.2f;
            from.z = 0f;
            if (motion == Motion.Thrust)
            {
                // 창을 뻗은 끝에서 적까지 찌르기 빛줄기
                Vector3 at = target.transform.position;
                Visuals.Tracer(from, at, new Color(1f, 1f, 0.92f, 0.85f), 0.09f);
                Visuals.Burst(at, 0.05f, 0.42f, new Color(1f, 1f, 0.9f, 0.85f), 0.12f);
                if (splash) Splash(at, dmg, col); else OnHit(target, dmg);
                yield break;
            }
        }
        System.Action<Monster, Vector3> hit = (m, pos) =>
        {
            if (splash) Splash(pos, dmg, col);
            else if (m != null) OnHit(m, dmg);
        };
        switch (ic)
        {
            case "bow":
                Visuals.Fly(from, target, IconFactory.Arrow, Color.white, 0.42f, 15f, (m, pos) =>
                { Visuals.Burst(pos, 0.03f, 0.25f, new Color(1f, 1f, 0.9f, 0.8f), 0.1f); hit(m, pos); }, true, 0.3f);
                break;
            case "musket":
                Visuals.Burst(from, 0.05f, 0.32f, new Color(1f, 0.85f, 0.35f, 0.95f), 0.09f);
                Visuals.Puff(from + dir * 0.1f, new Color(0.8f, 0.8f, 0.8f, 0.55f), 0.2f, 0.6f, 0.5f);
                Visuals.Tracer(from, target.transform.position, new Color(1f, 0.95f, 0.7f), 0.05f);
                Visuals.Burst(target.transform.position, 0.03f, 0.3f, new Color(1f, 0.9f, 0.6f, 0.9f), 0.1f);
                hit(target, target.transform.position);
                break;
            case "cannon": case "turtle":
                Visuals.Burst(from, 0.08f, 0.5f, new Color(1f, 0.75f, 0.3f, 0.95f), 0.12f);
                Visuals.Puff(from + dir * 0.15f, new Color(0.75f, 0.75f, 0.75f, 0.6f), 0.3f, 0.9f, 0.7f);
                Visuals.Puff(from - dir * 0.05f, new Color(0.6f, 0.6f, 0.62f, 0.5f), 0.25f, 0.7f, 0.6f);
                Visuals.Fly(from, target, IconFactory.Ball, Color.white, 0.24f, 8f, (m, pos) =>
                {
                    Visuals.Burst(pos, 0.1f, 0.8f, new Color(1f, 0.6f, 0.2f, 0.9f), 0.25f);
                    Visuals.Puff(pos, new Color(0.45f, 0.42f, 0.4f, 0.6f), 0.4f, 1.0f, 0.6f);
                    hit(m, pos);
                }, false, 0.7f, new Color(0.7f, 0.7f, 0.7f, 0.35f));
                break;
            case "firecart":
                for (int i = 0; i < 3; i++)
                {
                    bool first = i == 0;
                    var off = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.1f, 0.15f), 0);
                    Visuals.Fly(from + off, target, IconFactory.Arrow, new Color(1f, 0.8f, 0.5f), 0.38f, 12f - i, (m, pos) =>
                    {
                        Visuals.Burst(pos, 0.05f, 0.45f, new Color(1f, 0.55f, 0.15f, 0.85f), 0.18f);
                        if (first) hit(m, pos);
                    }, true, 0.25f + i * 0.15f, new Color(1f, 0.6f, 0.2f, 0.45f));
                }
                break;
            case "thunder":
                Vector3 at = target.transform.position;
                Visuals.Zigzag(at + Vector3.up * 3f, at, new Color(0.6f, 0.8f, 1f));
                Visuals.Zigzag(at + Vector3.up * 3f + Vector3.right * 0.3f, at, new Color(0.8f, 0.9f, 1f));
                Visuals.Burst(at, 0.1f, 0.7f, new Color(0.6f, 0.85f, 1f, 0.8f), 0.18f);
                hit(target, at);
                break;
            case "fan": case "ship": case "guardian": case "wrath": case "halberd": case "twinblade":
                // 부채바람·검기: 초승달 모양 칼바람이 날아감
                Visuals.Fly(from, target, IconFactory.Slash, new Color(col.r, col.g, col.b, 0.95f), 0.6f, 11f, (m, pos) =>
                {
                    Visuals.Flash(pos, IconFactory.Slash, Color.white, Random.Range(-40f, 40f), 0.5f, 0.9f, 0.16f, -200f);
                    hit(m, pos);
                }, true, 0f, new Color(col.r, col.g, col.b, 0.3f));
                break;
            case "beast":
                Visuals.Fly(from, target, IconFactory.Glow, new Color(0.5f, 0.2f, 0.7f, 0.95f), 0.4f, 10f, (m, pos) =>
                {
                    Visuals.Flash(pos, IconFactory.Claw, new Color(1f, 0.85f, 1f, 0.95f), -15f, 0.5f, 0.8f, 0.22f);
                    hit(m, pos);
                }, false, 0f, new Color(0.4f, 0.15f, 0.6f, 0.4f));
                break;
            default:
                // 부적·구슬·불새·용 등 술법: 꼬리를 남기는 빛 구슬
                Visuals.Fly(from, target, IconFactory.Glow, new Color(col.r, col.g, col.b, 1f), 0.42f, 10f, (m, pos) =>
                {
                    Visuals.Burst(pos, 0.08f, 0.55f, new Color(col.r, col.g, col.b, 0.75f), 0.2f);
                    hit(m, pos);
                }, false, 0.15f, new Color(col.r, col.g, col.b, 0.4f));
                break;
        }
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

    // 기본 스킬 + 레벨로 얻은 스킬(영웅·전설·신화). 한 번 공격에 하나만 발동
    List<(SkillData skill, string grade)> skills;
    void TrySkills(Monster target, float dmg)
    {
        if (skills == null) skills = Meta.ActiveSkills(data);
        float cm = Meta.SkillChanceMul(data.id), dm = Meta.SkillDamageMul(data.id);
        for (int i = skills.Count - 1; i >= 0; i--)   // 높은 등급부터
        {
            var s = skills[i];
            if (Random.value < s.skill.chance * cm) { CastSkill(target, dmg * dm, s.skill, s.grade); return; }
        }
    }

    static Color GradeColor(string g) => g == "전용" ? new Color(0.5f, 1f, 0.95f) : g == "신화" ? new Color(1f, 0.45f, 0.35f) : g == "전설" ? new Color(1f, 0.8f, 0.3f)
                                       : g == "영웅" ? new Color(0.8f, 0.6f, 1f) : new Color(1f, 0.92f, 0.55f);

    void CastSkill(Monster target, float dmg, SkillData sk, string grade)
    {
        if (target == null) return;
        Vector3 at = target.transform.position;
        GameManager.I.FloatText(transform.position + Vector3.up * 0.55f, (grade != "" ? "[" + grade + "] " : "") + sk.name, GradeColor(grade), grade == "신화" ? 1.15f : 0.9f);
        if (grade == "신화" || grade == "전설" || grade == "전용") Visuals.Burst(at, 0.3f, sk.radius * 1.3f, new Color(1f, 1f, 1f, 0.6f), 0.5f);
        Color col = SkillColor(sk.cc.Type);
        Vector3 from = transform.position + Vector3.up * 0.15f;
        if (sk.radius > 0f)
        {
            // 유닛에서 적까지 이어지는 줄기 → 적 위치에서 터짐
            Visuals.Tracer(from, at, new Color(col.r, col.g, col.b, 0.85f), 0.16f);
            Visuals.Burst(at, 0.2f, sk.radius, col, 0.4f);
            Visuals.Burst(at, 0.1f, sk.radius * 0.6f, new Color(1, 1, 1, 0.5f), 0.25f);
            foreach (var m in GameManager.I.MonstersInRange(at, sk.radius)) SkillHit(m, dmg * sk.damageMul, sk);
        }
        else
        {
            Visuals.Tracer(from, at, col, 0.14f);
            Visuals.Burst(at, 0.1f, 0.7f, col, 0.3f);
            SkillHit(target, dmg * sk.damageMul, sk);
        }
    }

    void SkillHit(Monster m, float dmg, SkillData sk)
    {
        if (m == null || !m.Alive) return;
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
