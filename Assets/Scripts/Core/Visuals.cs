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

    // 퍼지면서 사라지는 원 (폭발, 범위 공격, 오라)
    public static void Burst(Vector3 at, float fromRadius, float toRadius, Color color, float life)
    {
        var sr = MakeSprite("Burst", null, Circle, color, fromRadius * 2f, 8);
        sr.transform.position = at;
        var fx = sr.gameObject.AddComponent<Fx>();
        fx.Setup(life, fromRadius * 2f, toRadius * 2f, color.a, 0f, 0f);
    }

    // 도끼 휘두르기: 회전하며 커지는 네모
    public static void Swing(Vector3 at, float radius, Color color)
    {
        var sr = MakeSprite("Swing", null, Square, new Color(color.r, color.g, color.b, 0.35f), radius * 0.6f, 8);
        sr.transform.position = at;
        sr.gameObject.AddComponent<Fx>().Setup(0.22f, radius * 0.6f, radius * 1.6f, 0.45f, 0f, 540f);
    }

    // 번개처럼 꺾인 선
    public static void Zigzag(Vector3 from, Vector3 to, Color color)
    {
        if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
        var go = new GameObject("Zigzag");
        var lr = go.AddComponent<LineRenderer>();
        lr.material = lineMat;
        const int n = 7;
        lr.positionCount = n;
        Vector3 dir = to - from;
        Vector3 side = new Vector3(-dir.y, dir.x, 0f).normalized;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            float off = (i == 0 || i == n - 1) ? 0f : Random.Range(-0.18f, 0.18f);
            lr.SetPosition(i, from + dir * t + side * off);
        }
        lr.startWidth = 0.09f; lr.endWidth = 0.04f;
        lr.startColor = Color.white; lr.endColor = color;
        lr.sortingOrder = 20;
        Object.Destroy(go, 0.12f);
    }

    // 날아가서 맞으면 onHit를 부르는 탄
    public static void Shoot(Vector3 from, Monster target, Sprite sprite, Color color, float size, float speed, System.Action<Monster, Vector3> onHit, bool stretch = false)
    {
        var sr = MakeSprite("Shot", null, sprite, color, size, 15);
        sr.transform.position = from;
        if (stretch) sr.transform.localScale = new Vector3(size * 2.5f, size * 0.6f, 1f);
        var p = sr.gameObject.AddComponent<Projectile>();
        p.target = target; p.speed = speed; p.onHit = onHit; p.lastPos = target.transform.position; p.rotate = stretch;
    }
}

// 일정 시간 동안 크기·투명도·회전을 바꾸다 사라지는 효과
public class Fx : MonoBehaviour
{
    float life, t, fromScale, toScale, fromAlpha, toAlpha, spin;
    SpriteRenderer sr;

    public void Setup(float life, float fromScale, float toScale, float fromAlpha, float toAlpha, float spin)
    {
        this.life = life; this.fromScale = fromScale; this.toScale = toScale;
        this.fromAlpha = fromAlpha; this.toAlpha = toAlpha; this.spin = spin;
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / life);
        float sc = Mathf.Lerp(fromScale, toScale, k);
        transform.localScale = new Vector3(sc, sc, 1f);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        var c = sr.color; c.a = Mathf.Lerp(fromAlpha, toAlpha, k); sr.color = c;
        if (k >= 1f) Destroy(gameObject);
    }
}

public class Projectile : MonoBehaviour
{
    public Monster target;
    public float speed;
    public System.Action<Monster, Vector3> onHit;
    public Vector3 lastPos;
    public bool rotate;

    void Update()
    {
        if (target != null && target.Alive) lastPos = target.transform.position;
        Vector3 d = lastPos - transform.position;
        float step = speed * Time.deltaTime;
        if (rotate && d.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        if (d.magnitude <= step)
        {
            onHit?.Invoke(target != null && target.Alive ? target : null, lastPos);
            Destroy(gameObject);
            return;
        }
        transform.position += d.normalized * step;
    }
}
