using System.Collections.Generic;
using UnityEngine;

// Resources/Art 폴더의 그림(PNG)을 스프라이트로 불러온다. 그림은 Tools/gen_art.py로 만든다.
// 그림이 없으면 null을 돌려주므로, 부르는 쪽에서 IconFactory(코드 그림)로 대신한다.
public static class Art
{
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

    public static Texture2D Tex(string name, bool repeat = false)
    {
        if (textures.TryGetValue(name, out var t)) return t;
        t = Resources.Load<Texture2D>("Art/" + name);
        if (t != null)
        {
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
        }
        textures[name] = t;
        return t;
    }

    // 기준점(pivot)을 지정한 스프라이트 (무기를 손 위치 기준으로 돌릴 때)
    public static Sprite GetPivot(string name, Vector2 pivot)
    {
        string key = name + "|pivot|" + pivot;
        if (sprites.TryGetValue(key, out var s)) return s;
        var t = Tex(name);
        s = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, t.width, 0, SpriteMeshType.FullRect);
        sprites[key] = s;
        return s;
    }

    // unitsWide: 그림 가로가 월드 좌표로 몇 칸인지 (기본 1칸 → 크기는 MakeSprite의 scale로 정함)
    public static Sprite Get(string name, float unitsWide = 1f, bool repeat = false)
    {
        string key = name + "|" + unitsWide + "|" + repeat;
        if (sprites.TryGetValue(key, out var s)) return s;
        var t = Tex(name, repeat);
        s = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width / unitsWide, 0, SpriteMeshType.FullRect);
        sprites[key] = s;
        return s;
    }
}
