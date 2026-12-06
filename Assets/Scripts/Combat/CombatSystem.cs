using UnityEngine;

// 피해 계산과 CC 판정.
// - 몬스터 등급(1~10)별 CC 효율 계수: 0이면 면역
// - 하드 CC가 끝난 직후 짧은 저항 쿨타임 (같은 대상 연속 CC 방지)
// - 둔화/기절/빙결/방깎 상태의 적을 치면 추가 피해, 쇄빙, 치명타 보너스
// - 8~10등급이 CC를 면역/저항하면 '취약' 스택과 방깎으로 대체 시너지
public static class CombatSystem
{
    static BalanceData B => GameDB.Balance;

    public struct HitInfo
    {
        public float damage;
        public bool crit, shatter, executed;
    }

    // 피해 계산 + 적용. 반환값은 실제 결과
    public static HitInfo Hit(Monster m, float baseDamage, Unit src, bool skill)
    {
        var info = new HitInfo();
        if (m == null || !m.Alive) return info;
        var d = src.data;
        float dmg = baseDamage;

        // 상태 연계 보너스
        if (m.IsFrozen) dmg *= 1f + B.bonusVsFreeze;
        else if (m.IsDisabled) dmg *= 1f + B.bonusVsStun;
        else if (m.IsSlowed) dmg *= 1f + B.bonusVsSlow;
        if (m.IsBroken) dmg *= 1f + B.bonusVsBroken;
        dmg *= 1f + m.Vulnerability;

        switch (d.Combo)
        {
            case ComboTag.Crit:
            {
                float chance = (m.IsDisabled || m.IsFrozen) ? 0.5f : B.critChance;
                if (Random.value < chance) { dmg *= B.critMul; info.crit = true; }
                break;
            }
            case ComboTag.Shatter:
                if (m.IsFrozen)
                {
                    dmg *= B.shatterMul;
                    info.shatter = true;
                    m.hardUntil = Time.time; // 얼음이 깨진다
                    Visuals.Burst(m.transform.position, 0.2f, 0.9f, new Color(0.8f, 0.95f, 1f, 0.9f), 0.3f);
                }
                break;
            case ComboTag.Crush:
                if (m.IsDisabled || m.IsFrozen) dmg *= 1.5f;
                break;
            case ComboTag.BossSlayer:
                if (m.boss) dmg *= 2f;
                break;
        }

        // 방어력
        dmg *= 1f - m.Armor;

        m.hp -= dmg;
        info.damage = dmg;
        m.Flash();

        if (d.Combo == ComboTag.Execute && !m.boss && m.hp > 0f && m.hp < m.maxHp * 0.12f)
        {
            m.hp = 0f;
            info.executed = true;
        }
        m.SetHpBar();

        var gm = GameManager.I;
        Vector3 tp = m.transform.position + Vector3.up * 0.45f;
        if (info.shatter) gm.FloatText(tp, "쇄빙! " + Fmt(dmg), new Color(0.7f, 0.95f, 1f));
        else if (info.executed) gm.FloatText(tp, "탐식!", new Color(1f, 0.4f, 0.4f));
        else if (info.crit) gm.FloatText(tp, "치명! " + Fmt(dmg), new Color(1f, 0.55f, 0.2f));
        else if (skill) gm.FloatText(tp, Fmt(dmg), new Color(1f, 1f, 0.7f), 0.6f);

        if (m.hp <= 0f) gm.Waves.OnMonsterKilled(m);
        return info;
    }

    public static void ApplyArmorBreak(Monster m, float amount)
    {
        if (m == null || !m.Alive || amount <= 0f) return;
        m.armorBreak = Mathf.Max(m.IsBroken ? m.armorBreak : 0f, amount);
        m.armorBreakUntil = Time.time + 4f;
    }

    // CC 판정. 확률 → 등급별 효율 → 저항 쿨타임 → 적용
    public static void ApplyCC(Monster m, CCEffect cc)
    {
        if (m == null || !m.Alive || cc == null || cc.IsNone) return;
        if (Random.value > cc.chance) return;

        var cls = GameDB.ClassOf(cc.Type);
        float eff = m.rule.Efficiency(cls);
        float now = Time.time;

        if (eff <= 0f)
        {
            Feedback(m, "면역", new Color(0.75f, 0.75f, 0.8f));
            Substitute(m, cls);
            return;
        }

        switch (cc.Type)
        {
            case CCType.Slow:
            {
                float power = cc.power * eff;
                if (!m.IsSlowed || power >= m.slowPower) m.slowPower = power;
                m.slowUntil = Mathf.Max(m.slowUntil, now + cc.duration * eff);
                break;
            }
            case CCType.Knockback:
                m.distance = Mathf.Max(0f, m.distance - cc.power * eff);
                break;
            default:
            {
                // 하드 CC: 저항 쿨타임 중이면 저항 (특수·신화 CC는 무시하고 들어간다)
                bool inResist = now < m.resistUntil && !m.IsHardCC;
                if (inResist && cls != CCClass.Special)
                {
                    Feedback(m, "저항", new Color(0.85f, 0.85f, 0.6f));
                    if (m.grade >= 8) Substitute(m, cls);
                    return;
                }
                float dur = cc.duration * eff;
                if (m.boss) dur *= 0.6f;
                float until = now + dur;
                if (until > m.hardUntil)
                {
                    m.hardUntil = until;
                    m.hardType = cc.Type;
                }
                m.resistUntil = m.hardUntil + m.rule.resistCooldown + B.ccResistBase;
                if (eff < 1f && m.grade >= 7) Feedback(m, "약화", new Color(0.8f, 0.8f, 0.9f));
                break;
            }
        }
    }

    // CC가 통하지 않을 때 대신 들어가는 효과: 취약 스택(받는 피해 증가) + 방깎
    static void Substitute(Monster m, CCClass cls)
    {
        m.vulnStacks = Mathf.Min(B.vulnerableMaxStack, (Time.time < m.vulnUntil ? m.vulnStacks : 0) + 1);
        m.vulnUntil = Time.time + 3f;
        ApplyArmorBreak(m, cls >= CCClass.Strong ? 0.12f : 0.06f);
    }

    static void Feedback(Monster m, string text, Color c)
    {
        if (Time.time - m.lastFeedback < 0.7f) return;
        m.lastFeedback = Time.time;
        GameManager.I.FloatText(m.transform.position + new Vector3(0.25f, 0.6f, 0), text, c, 0.7f);
    }

    public static string Fmt(float v)
    {
        if (v >= 1000000f) return (v / 1000000f).ToString("0.0") + "M";
        if (v >= 10000f) return (v / 1000f).ToString("0") + "K";
        if (v >= 1000f) return (v / 1000f).ToString("0.0") + "K";
        return Mathf.RoundToInt(v).ToString();
    }
}
