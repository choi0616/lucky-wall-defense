using System;
using System.Collections.Generic;
using UnityEngine;

// 그림 파일 없이 코드로 유닛 아이콘, 몬스터, 바닥, 테두리, 빛 효과를 그린다.
// 도형은 "거리 함수"(SDF)로 정의한다: 음수면 도형 안, 양수면 밖.
public static class IconFactory
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // ---------- 거리 함수 도구 ----------
    static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }

    static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * round;
        return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - round;
    }

    static float Poly(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    static float Ring(Vector2 p, Vector2 c, float r, float w) => Mathf.Abs((p - c).magnitude - r) - w;

    static float Min(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) m = Mathf.Min(m, v[i]); return m; }

    static Vector2 V(float x, float y) => new Vector2(x, y);

    static Vector2 Rot(Vector2 p, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
    }

    // ---------- 유닛 아이콘 모양 (-1~1 공간) ----------
    static float Shape(string icon, Vector2 p)
    {
        switch (icon)
        {
            case "spear":
            {
                var q = Rot(p, -45f);
                return Min(Seg(q, V(0, -0.9f), V(0, 0.45f), 0.06f), Poly(q, new[] { V(0, 0.95f), V(-0.17f, 0.45f), V(0.17f, 0.45f) }),
                    Seg(q, V(-0.2f, 0.38f), V(0.2f, 0.38f), 0.05f));
            }
            case "bow":
            {
                Vector2 c = V(0.25f, 0f);
                float bow = Mathf.Max(Ring(p, c, 0.7f, 0.08f), p.x - 0.02f);
                float str = Seg(p, V(0f, 0.65f), V(0f, -0.65f), 0.025f);
                float shaft = Seg(p, V(-0.65f, 0f), V(0.55f, 0f), 0.045f);
                float head = Poly(p, new[] { V(0.85f, 0f), V(0.5f, 0.18f), V(0.5f, -0.18f) });
                return Min(bow, str, shaft, head);
            }
            case "katana":
            {
                var q = Rot(p, -40f);
                float blade = Mathf.Max(Ring(q, V(-1.6f, 0.2f), 1.62f, 0.075f), -q.y - 0.25f);
                blade = Mathf.Max(blade, q.y - 0.95f);
                return Min(blade, Seg(q, V(0, -0.85f), V(0, -0.35f), 0.08f), Box(q, V(0, -0.3f), V(0.2f, 0.05f), 0.02f));
            }
            case "musket":
            {
                var q = Rot(p, 30f);
                return Min(Seg(q, V(-0.3f, 0f), V(0.9f, 0f), 0.07f), Poly(q, new[] { V(-0.85f, -0.25f), V(-0.3f, -0.1f), V(-0.3f, 0.1f), V(-0.85f, 0.05f) }),
                    Seg(q, V(-0.15f, -0.08f), V(-0.1f, -0.3f), 0.05f));
            }
            case "talisman":
            {
                float paper = Box(p, V(0, 0), V(0.38f, 0.8f), 0.05f);
                float marks = Min(Seg(p, V(-0.2f, 0.5f), V(0.2f, 0.5f), 0.05f), Seg(p, V(0, 0.55f), V(0, -0.5f), 0.05f),
                    Seg(p, V(-0.2f, 0.1f), V(0.2f, -0.15f), 0.05f), Circle(p, V(0, -0.55f), 0.1f));
                return Mathf.Max(paper, -marks);
            }
            case "cannon":
            {
                float barrel = Seg(p, V(-0.5f, 0.05f), V(0.7f, 0.35f), 0.2f);
                float wheel = Circle(p, V(-0.25f, -0.35f), 0.35f);
                float hub = Circle(p, V(-0.25f, -0.35f), 0.1f);
                return Mathf.Min(barrel, Mathf.Max(wheel, -hub));
            }
            case "claw":
            {
                float d = 99f;
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.45f + i * 0.45f;
                    d = Mathf.Min(d, Mathf.Max(Ring(p, V(x - 0.9f, -0.3f), 0.95f, 0.08f), -p.x + x - 0.25f));
                }
                return Mathf.Max(d, Mathf.Abs(p.y) - 0.9f);
            }
            case "mask":
            {
                float face = Mathf.Min(Circle(p, V(0, 0.1f), 0.7f), Box(p, V(0, -0.35f), V(0.45f, 0.4f), 0.2f));
                float holes = Min(Circle(p, V(-0.27f, 0.15f), 0.15f), Circle(p, V(0.27f, 0.15f), 0.15f), Box(p, V(0, -0.4f), V(0.25f, 0.06f), 0.03f));
                return Mathf.Max(face, -holes);
            }
            case "ship":
            {
                float hull = Poly(p, new[] { V(-0.9f, -0.15f), V(0.9f, -0.15f), V(0.6f, -0.6f), V(-0.6f, -0.6f) });
                float mast = Seg(p, V(0, -0.15f), V(0, 0.85f), 0.05f);
                float sail = Poly(p, new[] { V(0.08f, 0.8f), V(0.65f, 0.1f), V(0.08f, 0.0f) });
                float sail2 = Poly(p, new[] { V(-0.08f, 0.7f), V(-0.5f, 0.05f), V(-0.08f, 0.0f) });
                return Min(hull, mast, sail, sail2);
            }
            case "flag":
            {
                float pole = Seg(p, V(-0.5f, -0.9f), V(-0.5f, 0.9f), 0.06f);
                float cloth = Poly(p, new[] { V(-0.45f, 0.85f), V(0.8f, 0.6f), V(0.55f, 0.3f), V(0.8f, 0.0f), V(-0.45f, 0.1f) });
                return Mathf.Min(pole, cloth);
            }
            case "twinblade":
            {
                float a = Seg(Rot(p, 35f), V(0, -0.85f), V(0, 0.85f), 0.07f);
                float b = Seg(Rot(p, -35f), V(0, -0.85f), V(0, 0.85f), 0.07f);
                float guards = Mathf.Min(Box(Rot(p, 35f), V(0, -0.45f), V(0.2f, 0.05f), 0.02f), Box(Rot(p, -35f), V(0, -0.45f), V(0.2f, 0.05f), 0.02f));
                return Min(a, b, guards);
            }
            case "fan":
            {
                float ang = Mathf.Atan2(p.y + 0.6f, p.x) * Mathf.Rad2Deg;
                float r = (p - V(0, -0.6f)).magnitude;
                float body = Mathf.Max(r - 1.35f, Mathf.Max(0.25f - r, Mathf.Abs(ang - 90f) - 60f));
                float ribs = 99f;
                for (int i = -2; i <= 2; i++) ribs = Mathf.Min(ribs, Seg(p, V(0, -0.6f), V(0, -0.6f) + (Vector2)(Quaternion.Euler(0, 0, i * 24f) * Vector3.up) * 1.3f, 0.025f));
                return Mathf.Max(body, -ribs);
            }
            case "thunder":
                return Poly(p, new[] { V(0.2f, 0.9f), V(-0.5f, -0.05f), V(-0.05f, -0.05f), V(-0.3f, -0.9f), V(0.5f, 0.15f), V(0.05f, 0.15f) });
            case "wing":
            {
                float d = 99f;
                for (int i = 0; i < 4; i++)
                {
                    var q = Rot(p - V(-0.4f, -0.4f), -10f - i * 22f);
                    d = Mathf.Min(d, Box(q, V(0.55f, 0), V(0.55f - i * 0.06f, 0.1f), 0.1f));
                }
                return Mathf.Min(d, Circle(p, V(-0.45f, -0.45f), 0.2f));
            }
            case "halberd":
            {
                var q = Rot(p, -35f);
                float pole = Seg(q, V(0, -0.9f), V(0, 0.7f), 0.06f);
                float blade = Poly(q, new[] { V(0.05f, 0.55f), V(0.55f, 0.75f), V(0.6f, 0.2f), V(0.05f, 0.3f) });
                float tip = Poly(q, new[] { V(0, 0.95f), V(-0.12f, 0.6f), V(0.12f, 0.6f) });
                return Min(pole, blade, tip);
            }
            case "turtle":
            {
                float shell = Mathf.Max(Circle(p, V(0, -0.3f), 0.8f), -p.y - 0.3f);
                float head = Circle(p, V(0.82f, -0.1f), 0.2f);
                float spikes = 99f;
                for (int i = -2; i <= 2; i++) spikes = Mathf.Min(spikes, Poly(p, new[] { V(i * 0.28f - 0.08f, 0.35f), V(i * 0.28f + 0.08f, 0.35f), V(i * 0.28f, 0.6f) }));
                float wheels = Mathf.Min(Circle(p, V(-0.45f, -0.45f), 0.18f), Circle(p, V(0.45f, -0.45f), 0.18f));
                float shellLines = Mathf.Abs(Circle(p, V(0, -0.3f), 0.45f)) - 0.035f;
                return Min(Mathf.Max(shell, -shellLines), head, spikes, wheels);
            }
            case "firecart":
            {
                float cart = Box(p, V(-0.15f, -0.3f), V(0.55f, 0.25f), 0.08f);
                float wheels = Mathf.Min(Circle(p, V(-0.45f, -0.6f), 0.2f), Circle(p, V(0.2f, -0.6f), 0.2f));
                float flame = Min(Circle(p, V(0.55f, 0.2f), 0.25f), Poly(p, new[] { V(0.35f, 0.2f), V(0.75f, 0.2f), V(0.9f, 0.85f), V(0.6f, 0.5f), V(0.45f, 0.75f) }));
                float pipe = Seg(p, V(-0.1f, 0f), V(0.45f, 0.2f), 0.1f);
                return Min(cart, wheels, flame, pipe);
            }
            case "dragon":
            {
                // 여의주를 감싼 용 몸통(나선)
                float orb = Circle(p, V(0, 0), 0.3f);
                float d = 99f;
                for (int i = 0; i < 40; i++)
                {
                    float t = i / 39f;
                    float a = t * Mathf.PI * 3.2f;
                    float r = 0.42f + t * 0.42f;
                    d = Mathf.Min(d, Circle(p, V(Mathf.Cos(a) * r, Mathf.Sin(a) * r), 0.13f - t * 0.06f));
                }
                return Mathf.Min(orb, d);
            }
            case "guardian":
            {
                float shield = Poly(p, new[] { V(-0.7f, 0.75f), V(0.7f, 0.75f), V(0.65f, -0.1f), V(0, -0.9f), V(-0.65f, -0.1f) });
                float emblem = Min(Seg(p, V(0, 0.5f), V(0, -0.45f), 0.07f), Seg(p, V(-0.38f, 0.2f), V(0.38f, 0.2f), 0.07f));
                return Mathf.Max(shield, -emblem);
            }
            case "beast":
            {
                float head = Circle(p, V(0, -0.15f), 0.6f);
                float horns = Mathf.Min(Poly(p, new[] { V(-0.55f, 0.15f), V(-0.25f, 0.35f), V(-0.8f, 0.95f) }), Poly(p, new[] { V(0.55f, 0.15f), V(0.25f, 0.35f), V(0.8f, 0.95f) }));
                float eyes = Mathf.Min(Poly(p, new[] { V(-0.42f, 0.0f), V(-0.12f, -0.12f), V(-0.4f, -0.2f) }), Poly(p, new[] { V(0.42f, 0.0f), V(0.12f, -0.12f), V(0.4f, -0.2f) }));
                float mouth = Box(p, V(0, -0.5f), V(0.3f, 0.05f), 0.02f);
                return Mathf.Max(Mathf.Min(head, horns), -Mathf.Min(eyes, mouth));
            }
            case "wrath":
            {
                // 불꽃 광배 + 금강저
                float halo = 99f;
                for (int i = 0; i < 9; i++)
                {
                    float a = (i / 9f) * Mathf.PI * 2f;
                    Vector2 c = V(Mathf.Cos(a), Mathf.Sin(a)) * 0.68f;
                    halo = Mathf.Min(halo, Poly(p, new[] { c * 0.85f + V(-Mathf.Sin(a), Mathf.Cos(a)) * 0.14f, c * 1.35f, c * 0.85f - V(-Mathf.Sin(a), Mathf.Cos(a)) * 0.14f }));
                }
                float ring = Ring(p, Vector2.zero, 0.6f, 0.07f);
                float vajra = Min(Seg(p, V(0, -0.45f), V(0, 0.45f), 0.08f), Circle(p, Vector2.zero, 0.15f),
                    Poly(p, new[] { V(0, 0.5f), V(-0.15f, 0.3f), V(0.15f, 0.3f) }), Poly(p, new[] { V(0, -0.5f), V(-0.15f, -0.3f), V(0.15f, -0.3f) }));
                return Min(halo, ring, vajra);
            }
            case "ginseng":
            {
                float root = Min(Circle(p, V(0, 0.05f), 0.3f), Seg(p, V(0, 0), V(-0.35f, -0.8f), 0.1f), Seg(p, V(0, 0), V(0.35f, -0.8f), 0.1f), Seg(p, V(0, 0.2f), V(-0.55f, -0.2f), 0.07f));
                float leaves = Min(Circle(p, V(-0.25f, 0.65f), 0.18f), Circle(p, V(0.25f, 0.65f), 0.18f), Circle(p, V(0, 0.8f), 0.18f), Seg(p, V(0, 0.3f), V(0, 0.7f), 0.04f));
                return Mathf.Min(root, leaves);
            }
            case "silk":
            {
                float roll = Box(p, V(0, 0.2f), V(0.65f, 0.35f), 0.15f);
                float end = Poly(p, new[] { V(-0.5f, -0.1f), V(0.6f, -0.1f), V(0.45f, -0.85f), V(-0.35f, -0.65f) });
                float line = Seg(p, V(-0.65f, 0.2f), V(0.65f, 0.2f), 0.03f);
                return Mathf.Max(Mathf.Min(roll, end), -line);
            }
            case "pearl":
                return Mathf.Min(Circle(p, V(0, 0.1f), 0.5f), Mathf.Max(Ring(p, V(0, -0.1f), 0.75f, 0.07f), p.y + 0.1f));
        }
        return Circle(p, Vector2.zero, 0.5f);
    }

    static Sprite ToSprite(Color32[] px, int w, int h, float ppu)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
    }

    static Sprite Render(int size, Func<Vector2, Color> shade)
    {
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
            px[y * size + x] = shade(p);
        }
        return ToSprite(px, size, size, size);
    }

    static Sprite Cached(string key, Func<Sprite> make)
    {
        if (cache.TryGetValue(key, out var s)) return s;
        s = make();
        cache[key] = s;
        return s;
    }

    // ---------- 유닛 ----------
    // 하얀 아이콘 + 진한 테두리 (원판 위에 올린다)
    public static Sprite Icon(string icon) => Cached("icon_" + icon, () =>
    {
        const int size = 128;
        float px = 2.4f / size;
        return Render(size, p0 =>
        {
            Vector2 p = p0 * 1.25f;
            float d = Shape(icon, p);
            float aIn = Mathf.Clamp01(0.5f - d / px);
            float aOut = Mathf.Clamp01(0.5f - (d - 0.09f) / px);
            Color fill = Color.Lerp(new Color(0.86f, 0.86f, 0.9f), Color.white, Mathf.Clamp01(p.y * 0.5f + 0.6f));
            Color c = Color.Lerp(new Color(0.08f, 0.06f, 0.1f, 1f), fill, aIn);
            c.a = aOut;
            return c;
        });
    });

    // 국가 색 원판: 위가 밝은 둥근 메달
    public static Sprite Disc => Cached("disc", () =>
    {
        const int size = 128;
        float px = 2f / size;
        return Render(size, p =>
        {
            float d = p.magnitude - 0.9f;
            float a = Mathf.Clamp01(0.5f - d / px);
            float shade = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01((p.y - p.x * 0.3f) * 0.5f + 0.5f));
            float rim = Mathf.Clamp01(0.5f - (Mathf.Abs(p.magnitude - 0.8f) - 0.03f) / px) * 0.25f;
            float v = Mathf.Clamp01(shade + rim);
            // 반사광
            float spec = Mathf.Clamp01(1f - (p - V(-0.3f, 0.45f)).magnitude / 0.35f) * 0.35f;
            return new Color(v + spec, v + spec, v + spec, a);
        });
    });

    // 단계별 테두리 고리: 0 용병(청동) 1 장수(은청) 2 고급 장수(보라) 3 신화(금)
    public static Sprite TierRing(int tier) => Cached("ring" + tier, () =>
    {
        Color[] a = { new Color(0.72f, 0.52f, 0.32f), new Color(0.55f, 0.8f, 1f), new Color(0.82f, 0.5f, 1f), new Color(1f, 0.85f, 0.35f) };
        Color[] b = { new Color(0.38f, 0.24f, 0.12f), new Color(0.15f, 0.35f, 0.75f), new Color(0.38f, 0.12f, 0.6f), new Color(0.75f, 0.42f, 0.05f) };
        const int size = 128;
        float px = 2f / size;
        float w = 0.06f + 0.02f * tier;
        return Render(size, p =>
        {
            float r = p.magnitude;
            float d = Mathf.Abs(r - 0.9f) - w;
            float alpha = Mathf.Clamp01(0.5f - d / px);
            Color c = Color.Lerp(b[tier], a[tier], Mathf.Clamp01(p.y * 0.6f + 0.5f));
            // 위쪽 하이라이트
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(0.5f - (Mathf.Abs(r - 0.9f + w * 0.3f) - 0.01f) / px) * 0.5f * Mathf.Clamp01(p.y));
            if (tier >= 2)
            {
                // 보석 4개
                for (int i = 0; i < 4; i++)
                {
                    float ang = i * Mathf.PI / 2f + Mathf.PI / 4f;
                    var gc = V(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.9f;
                    float g = Circle(p, gc, 0.11f);
                    float ga = Mathf.Clamp01(0.5f - g / px);
                    Color gem = tier == 3 ? new Color(1f, 0.25f, 0.3f) : new Color(1f, 0.85f, 0.35f);
                    c = Color.Lerp(c, Color.Lerp(gem, Color.white, Mathf.Clamp01(-g * 7f)), ga);
                    alpha = Mathf.Max(alpha, ga);
                }
            }
            c.a = alpha;
            return c;
        });
    });

    // ---------- 몬스터 ----------
    // 등급이 높을수록 뿔·가시가 붙는다
    public static Sprite Monster(int grade, bool boss) => Cached("mon" + grade + boss, () =>
    {
        const int size = 128;
        float px = 2.2f / size;
        Color baseC = GameDB.Grade(grade).Tint;
        Color dark = Color.Lerp(baseC, Color.black, 0.55f);
        Color light = Color.Lerp(baseC, Color.white, 0.35f);
        return Render(size, p0 =>
        {
            Vector2 p = p0 * 1.1f;
            float body = Circle(p, V(0, -0.12f), 0.62f);
            // 아래쪽은 살짝 납작하게
            body = Mathf.Max(body, -(p.y + 0.62f));
            float horns = 99f;
            if (grade >= 4)
            {
                float hl = 0.25f + grade * 0.035f;
                horns = Mathf.Min(Poly(p, new[] { V(-0.45f, 0.25f), V(-0.2f, 0.42f), V(-0.55f, 0.42f + hl) }),
                                  Poly(p, new[] { V(0.45f, 0.25f), V(0.2f, 0.42f), V(0.55f, 0.42f + hl) }));
            }
            float spikes = 99f;
            if (grade >= 7)
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.PI * (0.15f + i * 0.175f) + Mathf.PI;
                    Vector2 dir = V(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 side = V(-dir.y, dir.x);
                    Vector2 c = V(0, -0.12f) + dir * 0.55f;
                    spikes = Mathf.Min(spikes, Poly(p, new[] { c + side * 0.12f, c + dir * 0.3f, c - side * 0.12f }));
                }
            float crown = 99f;
            if (boss)
                crown = Poly(p, new[] { V(-0.38f, 0.42f), V(0.38f, 0.42f), V(0.45f, 0.85f), V(0.2f, 0.62f), V(0f, 0.9f), V(-0.2f, 0.62f), V(-0.45f, 0.85f) });
            float shape = Min(body, horns, spikes);
            float all = Mathf.Min(shape, crown);
            float aOut = Mathf.Clamp01(0.5f - (all - 0.07f) / px);
            Color c2;
            if (crown < shape && crown < 0.02f)
                c2 = Color.Lerp(new Color(0.9f, 0.6f, 0.1f), new Color(1f, 0.95f, 0.5f), Mathf.Clamp01((p.y - 0.42f) * 2f));
            else if (body > 0.01f)
                c2 = Color.Lerp(new Color(0.85f, 0.8f, 0.7f), new Color(0.5f, 0.45f, 0.4f), Mathf.Clamp01(p.y)); // 뿔·가시
            else
            {
                float sh = Mathf.Clamp01((p.y - p.x * 0.4f) * 0.7f + 0.55f);
                c2 = Color.Lerp(dark, light, sh);
                // 눈
                for (int s = -1; s <= 1; s += 2)
                {
                    float eye = Circle(p, V(0.22f * s, 0.02f), 0.14f);
                    float pupil = Circle(p, V(0.22f * s + 0.03f, -0.0f), 0.065f);
                    c2 = Color.Lerp(c2, Color.white, Mathf.Clamp01(0.5f - eye / px));
                    c2 = Color.Lerp(c2, grade >= 6 ? new Color(0.9f, 0.1f, 0.1f) : new Color(0.08f, 0.05f, 0.05f), Mathf.Clamp01(0.5f - pupil / px));
                }
                // 입
                float mouth = Mathf.Max(Ring(p, V(0, -0.15f), 0.2f, 0.03f), p.y + 0.18f);
                c2 = Color.Lerp(c2, dark * 0.5f, Mathf.Clamp01(0.5f - mouth / px));
            }
            float aIn = Mathf.Clamp01(0.5f - all / px);
            Color o = Color.Lerp(new Color(0.06f, 0.04f, 0.05f), c2, aIn);
            o.a = aOut;
            return o;
        });
    });

    // ---------- 바닥 ----------
    public static Sprite Ground(int w, int h, float ppu, Color a, Color b, float scale, int seed) => Cached("ground" + w + h + seed, () =>
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float n = Mathf.PerlinNoise(seed + x * scale, seed * 2 + y * scale) * 0.7f + Mathf.PerlinNoise(seed + x * scale * 4f, y * scale * 4f) * 0.3f;
            px[y * w + x] = Color.Lerp(a, b, n);
        }
        var s = ToSprite(px, w, h, ppu);
        s.texture.wrapMode = TextureWrapMode.Repeat;
        return s;
    });

    // 나무 판자 칸
    public static Sprite Tile => Cached("tile", () =>
    {
        const int size = 96;
        float px = 2f / size;
        return Render(size, p =>
        {
            float d = Box(p, Vector2.zero, V(0.94f, 0.94f), 0.18f);
            float a = Mathf.Clamp01(0.5f - d / px);
            float grain = Mathf.PerlinNoise(p.x * 1.5f + 10f, p.y * 9f) * 0.12f;
            Color c = Color.Lerp(new Color(0.42f, 0.3f, 0.2f), new Color(0.56f, 0.42f, 0.28f), Mathf.Clamp01(p.y * 0.4f + 0.5f + grain));
            float edge = Mathf.Clamp01(0.5f - (d + 0.09f) / px);
            c = Color.Lerp(new Color(0.25f, 0.17f, 0.1f), c, edge);
            // 위쪽 밝은 테두리
            float hl = Mathf.Clamp01(0.5f - (Mathf.Abs(d + 0.11f) - 0.012f) / px) * Mathf.Clamp01(p.y + 0.3f);
            c = Color.Lerp(c, new Color(0.75f, 0.6f, 0.42f), hl * 0.6f);
            c.a = a;
            return c;
        });
    });

    // ---------- 효과 ----------
    public static Sprite Glow => Cached("glow", () => Render(64, p => { float t = Mathf.Clamp01(1f - p.magnitude); return new Color(1, 1, 1, t * t); }));

    public static Sprite Shadow => Cached("shadow", () => Render(64, p => { float t = Mathf.Clamp01(1f - p.magnitude); return new Color(0, 0, 0, Mathf.Clamp01(t * 1.6f) * 0.45f); }));

    public static Sprite Rays => Cached("rays", () => Render(128, p =>
    {
        float r = p.magnitude;
        float ang = Mathf.Atan2(p.y, p.x);
        float ray = Mathf.Clamp01((Mathf.Cos(ang * 8f) - 0.55f) * 3f);
        float fall = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 3f);
        return new Color(1, 1, 1, ray * fall);
    }));

    // 화살: 오른쪽(+x)을 향함. 자루 + 촉 + 깃
    public static Sprite Arrow => Cached("arrow", () => Render(64, p =>
    {
        float a = 0f; Color c = new Color(0.55f, 0.36f, 0.2f);
        if (Mathf.Abs(p.y) < 0.045f && p.x > -0.85f && p.x < 0.55f) a = 1f;
        float head = 0.95f - p.x;   // 촉(삼각형)
        if (p.x > 0.45f && Mathf.Abs(p.y) < head * 0.38f) { a = 1f; c = new Color(0.85f, 0.88f, 0.92f); }
        float f = p.x + 0.95f;      // 깃
        if (p.x < -0.6f && p.x > -0.98f && Mathf.Abs(p.y) < 0.05f + f * 0.45f && Mathf.Abs(p.y) > 0.03f) { a = 1f; c = new Color(0.95f, 0.95f, 0.9f); }
        c.a = a; return c;
    }));

    // 베기 궤적: 오른쪽이 볼록한 초승달, 가운데가 가장 밝다
    public static Sprite Slash => Cached("slash", () => Render(128, p =>
    {
        float outer = 0.95f - p.magnitude;
        float inner = (p - new Vector2(-0.32f, 0f)).magnitude - 0.82f;
        float a = Mathf.Clamp01(Mathf.Min(outer, inner) * 40f);
        float fade = Mathf.Clamp01(1f - Mathf.Abs(p.y) * 1.05f);
        return new Color(1f, 1f, 1f, a * fade);
    }));

    // 할퀴기 자국: 대각선 세 줄
    public static Sprite Claw => Cached("claw", () => Render(96, p =>
    {
        float a = 0f;
        for (int k = -1; k <= 1; k++)
        {
            float d = Mathf.Abs(p.y - p.x * 1.2f - k * 0.42f) / 1.56f;
            float len = Mathf.Clamp01(1f - Mathf.Abs(p.x + p.y * 0.3f) / 0.75f);
            a = Mathf.Max(a, Mathf.Clamp01((0.05f * len - d) * 60f));
        }
        return new Color(1f, 1f, 1f, a);
    }));

    // 포탄: 어두운 쇠공 + 반사광
    public static Sprite Ball => Cached("ball", () => Render(48, p =>
    {
        float d = p.magnitude;
        float a = Mathf.Clamp01((0.9f - d) * 24f);
        float hl = Mathf.Clamp01(1f - (p - new Vector2(-0.3f, 0.3f)).magnitude * 2.2f);
        var c = Color.Lerp(new Color(0.13f, 0.12f, 0.14f), new Color(0.6f, 0.6f, 0.65f), hl);
        c.a = a; return c;
    }));

    // 사거리 원 (테두리만)
    public static Sprite RangeRing => Cached("rangering", () =>
    {
        float px = 2f / 256f;
        return Render(256, p =>
        {
            float d = p.magnitude;
            float edge = Mathf.Clamp01(0.5f - (Mathf.Abs(d - 0.985f) - 0.012f) / px);
            float fill = d < 0.985f ? 0.12f : 0f;
            return new Color(1, 1, 1, Mathf.Max(edge, fill));
        });
    });

    // 얇은 고리 (포박·봉인 표시)
    public static Sprite ThinRing => Cached("thinring", () =>
    {
        float px = 2f / 64f;
        return Render(64, p => new Color(1, 1, 1, Mathf.Clamp01(0.5f - (Mathf.Abs(p.magnitude - 0.85f) - 0.06f) / px)));
    });

    // 별 (기절 표시)
    public static Sprite Star => Cached("star", () =>
    {
        float px = 2f / 48f;
        var v = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? 0.95f : 0.42f;
            v[i] = V(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }
        return Render(48, p => new Color(1, 1, 1, Mathf.Clamp01(0.5f - Poly(p, v) / px)));
    });

    // 얼음 덩어리 (빙결 표시)
    public static Sprite Ice => Cached("ice", () =>
    {
        float px = 2f / 96f;
        var v = new[] { V(-0.2f, 0.9f), V(0.5f, 0.75f), V(0.92f, 0.1f), V(0.6f, -0.8f), V(-0.4f, -0.9f), V(-0.92f, -0.2f), V(-0.75f, 0.5f) };
        return Render(96, p =>
        {
            float d = Poly(p, v);
            float a = Mathf.Clamp01(0.5f - d / px);
            float facet = Mathf.Clamp01((p.x + p.y) * 0.5f + 0.5f);
            Color c = Color.Lerp(new Color(0.55f, 0.8f, 1f, 0.55f), new Color(0.9f, 0.97f, 1f, 0.8f), facet);
            float edge = Mathf.Clamp01(0.5f - (Mathf.Abs(d) - 0.04f) / px);
            c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.95f), edge);
            c.a *= a;
            return c;
        });
    });
}
