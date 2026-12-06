using UnityEngine;

// 그림 파일 없이 코드로 도형 스프라이트를 만든다. 나중에 진짜 그림으로 바꾸면 된다.
public static class Visuals
{
    static Sprite square, circle;
    static Material lineMat;

    public static Sprite Square
    {
        get
        {
            if (square == null) square = Make(false);
            return square;
        }
    }

    public static Sprite Circle
    {
        get
        {
            if (circle == null) circle = Make(true);
            return circle;
        }
    }

    static Sprite Make(bool round)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            byte a = 255;
            if (round)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                a = (byte)(Mathf.Clamp01(r - d) * 255);
            }
            px[y * size + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    public static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, Color color, float scale, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    // 공격할 때 잠깐 보이는 선
    public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.06f)
    {
        if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.material = lineMat;
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = 20;
        Object.Destroy(go, 0.08f);
    }

    // 도끼 같은 범위 공격 표시
    public static void Ring(Vector3 at, float radius, Color color)
    {
        var sr = MakeSprite("Ring", null, Circle, new Color(color.r, color.g, color.b, 0.25f), radius * 2f, 1);
        sr.transform.position = at;
        Object.Destroy(sr.gameObject, 0.12f);
    }
}
