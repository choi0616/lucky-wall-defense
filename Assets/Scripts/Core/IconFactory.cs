using System;
using System.Collections.Generic;
using UnityEngine;

// 그림 파일 없이 코드로 유닛 아이콘, 등급별 테두리, 빛 효과를 그린다.
// 도형은 "거리 함수"(SDF)로 정의한다: 음수면 도형 안, 양수면 밖.
public static class IconFactory
{
    const int Size = 128;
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

    static float Min(params float[] v) { float m = v[0]; for (int i = 1; i < v.Length; i++) m = Mathf.Min(m, v[i]); return m; }

    static Vector2 V(float x, float y) => new Vector2(x, y);

    // ---------- 유닛 모양 ----------
    static float Shape(UnitKind k, Vector2 p)
    {
        switch (k)
        {
            case UnitKind.Archer:
            {
                // 활(왼쪽으로 휜 호) + 시위 + 화살
                Vector2 c = V(0.25f, 0f);
                float ring = Mathf.Abs((p - c).magnitude - 0.7f) - 0.08f;
                float bow = Mathf.Max(ring, p.x - 0.02f);
                float str = Seg(p, V(0f, 0.65f), V(0f, -0.65f), 0.025f);
                float shaft = Seg(p, V(-0.65f, 0f), V(0.55f, 0f), 0.045f);
                float head = Poly(p, new[] { V(0.85f, 0f), V(0.5f, 0.18f), V(0.5f, -0.18f) });
                float fletch = Poly(p, new[] { V(-0.65f, 0f), V(-0.8f, 0.15f), V(-0.55f, 0.15f), V(-0.45f, 0f), V(-0.55f, -0.15f), V(-0.8f, -0.15f) });
                return Min(bow, str, shaft, head, fletch);
            }
            case UnitKind.Axe:
            {
                float handle = Seg(p, V(-0.55f, -0.8f), V(0.3f, 0.55f), 0.075f);
                float blade = Poly(p, new[] { V(-0.05f, 0.2f), V(0.45f, 0.85f), V(0.85f, 0.35f), V(0.6f, -0.15f) });
                return Mathf.Min(handle, blade);
            }
            case UnitKind.Fire:
            {
                float body = Circle(p, V(0f, -0.3f), 0.5f);
                float tip = Poly(p, new[] { V(-0.48f, -0.2f), V(0.48f, -0.2f), V(0.25f, 0.4f), V(0.05f, 0.9f), V(-0.2f, 0.45f) });
                float side = Poly(p, new[] { V(-0.5f, -0.1f), V(-0.62f, 0.45f), V(-0.2f, 0.2f) });
                return Min(body, tip, side);
            }
            case UnitKind.Ice:
            {
                float d = 99f;
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Vector2 dir = V(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 mid = dir * 0.5f;
                    d = Mathf.Min(d, Seg(p, Vector2.zero, dir * 0.85f, 0.06f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float b = a + s * Mathf.PI / 4f;
                        d = Mathf.Min(d, Seg(p, mid, mid + V(Mathf.Cos(b), Mathf.Sin(b)) * 0.25f, 0.045f));
                    }
                }
                return Mathf.Min(d, Circle(p, Vector2.zero, 0.15f));
            }
            case UnitKind.Lightning:
                return Poly(p, new[] { V(0.2f, 0.9f), V(-0.5f, -0.05f), V(-0.05f, -0.05f), V(-0.3f, -0.9f), V(0.5f, 0.15f), V(0.05f, 0.15f) });
            case UnitKind.Sniper:
            {
                float ring = Mathf.Abs(Circle(p, Vector2.zero, 0.6f)) - 0.07f;
                float l = Min(Seg(p, V(0, 0.25f), V(0, 0.88f), 0.05f), Seg(p, V(0, -0.25f), V(0, -0.88f), 0.05f),
                              Seg(p, V(0.25f, 0), V(0.88f, 0), 0.05f), Seg(p, V(-0.25f, 0), V(-0.88f, 0), 0.05f));
                return Min(ring, l, Circle(p, Vector2.zero, 0.1f));
            }
            case UnitKind.Merchant:
            {
                float coin = Circle(p, Vector2.zero, 0.75f);
                float groove = Mathf.Abs(Circle(p, Vector2.zero, 0.55f)) - 0.035f;
                float bar = Seg(p, V(0, -0.32f), V(0, 0.32f), 0.06f);
                float s1 = Seg(p, V(-0.18f, 0.15f), V(0.18f, 0.15f), 0.05f);
                float s2 = Seg(p, V(-0.18f, -0.15f), V(0.18f, -0.15f), 0.05f);
                return Mathf.Max(coin, -Min(groove, bar, s1, s2));
            }
            case UnitKind.Drummer:
            {
                float drum = Box(p, V(0f, -0.2f), V(0.62f, 0.42f), 0.12f);
                float rim = Mathf.Abs(Box(p, V(0f, 0.2f), V(0.62f, 0.12f), 0.1f)) - 0.04f;
                float body = Mathf.Max(drum, -rim);
                float stick1 = Seg(p, V(-0.75f, 0.85f), V(-0.15f, 0.3f), 0.05f);
                float stick2 = Seg(p, V(0.75f, 0.85f), V(0.15f, 0.3f), 0.05f);
                return Min(body, stick1, stick2, Circle(p, V(-0.75f, 0.85f), 0.09f), Circle(p, V(0.75f, 0.85f), 0.09f));
            }
        }
        return 1f;
    }

    static Sprite ToSprite(Color32[] px, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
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
        return ToSprite(px, size);
    }

    // 유닛 아이콘: 등급이 높을수록 밝고 금빛 테두리
    public static Sprite Icon(UnitKind k, int grade)
    {
        string key = "icon" + k + grade;
        if (cache.TryGetValue(key, out var s)) return s;
        Color fill = GameConfig.Units[(int)k].color;
        Color light = Color.Lerp(fill, Color.white, 0.55f);
        Color outline = grade >= 3 ? new Color(0.45f, 0.25f, 0.0f) : new Color(0.08f, 0.08f, 0.1f);
        float px = 2.4f / Size;
        float outW = 0.07f + 0.015f * grade;
        s = Render(Size, p0 =>
        {
            Vector2 p = p0 * 1.2f;
            float d = Shape(k, p);
            float aIn = Mathf.Clamp01(0.5f - d / px);
            float aOut = Mathf.Clamp01(0.5f - (d - outW) / px);
            // 위쪽이 밝은 세로 그라데이션
            Color f = Color.Lerp(fill, light, Mathf.Clamp01(p.y * 0.5f + 0.5f));
            Color c = Color.Lerp(outline, f, aIn);
            c.a = aOut;
            return c;
        });
        cache[key] = s;
        return s;
    }

    // 등급별 테두리 판
    public static Sprite Frame(int grade)
    {
        string key = "frame" + grade;
        if (cache.TryGetValue(key, out var s)) return s;
        Color[] top = { new Color(0.62f, 0.64f, 0.66f), new Color(0.35f, 0.62f, 1f), new Color(0.72f, 0.4f, 1f), new Color(1f, 0.88f, 0.4f) };
        Color[] bottom = { new Color(0.38f, 0.40f, 0.43f), new Color(0.12f, 0.28f, 0.65f), new Color(0.35f, 0.1f, 0.55f), new Color(0.85f, 0.45f, 0.05f) };
        Color[] border = { new Color(0.25f, 0.26f, 0.28f), new Color(0.75f, 0.9f, 1f), new Color(1f, 0.6f, 0.95f), new Color(1f, 1f, 0.85f) };
        float bw = 0.06f + 0.025f * grade;
        float px = 2f / Size;
        s = Render(Size, p =>
        {
            float d = Box(p, Vector2.zero, V(0.96f, 0.96f), 0.22f);
            float a = Mathf.Clamp01(0.5f - d / px);
            Color c = Color.Lerp(bottom[grade], top[grade], p.y * 0.5f + 0.5f);
            if (grade >= 3) c = Color.Lerp(c, Color.white, Mathf.Clamp01(0.35f - p.magnitude * 0.35f));
            float inner = Mathf.Clamp01(0.5f - (d + bw) / px);
            c = Color.Lerp(border[grade], c, inner);
            if (grade >= 1)
            {
                // 안쪽 얇은 하이라이트 선
                float line = Mathf.Abs(d + bw + 0.03f) - 0.012f;
                c = Color.Lerp(c, Color.Lerp(c, Color.white, 0.6f), Mathf.Clamp01(0.5f - line / px));
            }
            if (grade >= 2)
            {
                // 네 모서리 보석
                Color gem = grade >= 3 ? new Color(1f, 0.25f, 0.25f) : new Color(1f, 0.85f, 0.3f);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 cpos = V(i % 2 == 0 ? -0.74f : 0.74f, i < 2 ? -0.74f : 0.74f);
                    float g = Circle(p, cpos, 0.1f);
                    c = Color.Lerp(c, Color.Lerp(gem, Color.white, Mathf.Clamp01(-g * 6f)), Mathf.Clamp01(0.5f - g / px));
                }
            }
            c.a = a;
            return c;
        });
        cache[key] = s;
        return s;
    }

    // 부드러운 빛 (영웅 이상 뒤에서 깜빡임)
    public static Sprite Glow
    {
        get
        {
            if (cache.TryGetValue("glow", out var s)) return s;
            s = Render(64, p => { float t = Mathf.Clamp01(1f - p.magnitude); return new Color(1, 1, 1, t * t); });
            cache["glow"] = s;
            return s;
        }
    }

    // 회전하는 빛줄기 (전설)
    public static Sprite Rays
    {
        get
        {
            if (cache.TryGetValue("rays", out var s)) return s;
            s = Render(128, p =>
            {
                float r = p.magnitude;
                float ang = Mathf.Atan2(p.y, p.x);
                float ray = Mathf.Clamp01((Mathf.Cos(ang * 8f) - 0.55f) * 3f);
                float fall = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 3f);
                return new Color(1, 1, 1, ray * fall);
            });
            cache["rays"] = s;
            return s;
        }
    }

    // 사거리 원 (테두리만)
    public static Sprite RangeRing
    {
        get
        {
            if (cache.TryGetValue("ring", out var s)) return s;
            float px = 2f / 256f;
            s = Render(256, p =>
            {
                float d = p.magnitude;
                float edge = Mathf.Clamp01(0.5f - (Mathf.Abs(d - 0.985f) - 0.012f) / px);
                float fill = d < 0.985f ? 0.12f : 0f;
                return new Color(1, 1, 1, Mathf.Max(edge, fill));
            });
            cache["ring"] = s;
            return s;
        }
    }
}
