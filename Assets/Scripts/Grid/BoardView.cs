using UnityEngine;

// 판 그림: 풀밭, 흙길, 돌담, 나무 판자 칸, 덤불 장식.
public static class BoardView
{
    public static float TopWorld => BoardLayout.Center.y + BoardLayout.HalfH + BoardLayout.RoadWidth / 2f + 0.15f;
    public static float BottomWorld => BoardLayout.Center.y - BoardLayout.HalfH - BoardLayout.RoadWidth / 2f - 0.15f;

    public static void Build()
    {
        var root = new GameObject("Board").transform;
        var c = BoardLayout.Center;

        // 풀밭 (화면 전체를 덮을 만큼 크게)
        var grass = Visuals.MakeSprite("Grass", root, IconFactory.Ground(128, 256, 128f / 12f, new Color(0.2f, 0.36f, 0.2f), new Color(0.3f, 0.48f, 0.26f), 0.05f, 3), Color.white, 1f, -10);
        grass.transform.position = new Vector3(0, c.y, 0);
        grass.transform.localScale = new Vector3(1.2f, 1.6f, 1f);

        // 흙길 4개
        var dirt = IconFactory.Ground(64, 64, 64f, new Color(0.45f, 0.36f, 0.25f), new Color(0.6f, 0.49f, 0.34f), 0.12f, 7);
        float w = BoardLayout.HalfW * 2f, h = BoardLayout.HalfH * 2f, rw = BoardLayout.RoadWidth;
        Road(root, dirt, new Vector3(c.x, c.y + BoardLayout.HalfH), new Vector2(w + rw, rw));
        Road(root, dirt, new Vector3(c.x, c.y - BoardLayout.HalfH), new Vector2(w + rw, rw));
        Road(root, dirt, new Vector3(c.x - BoardLayout.HalfW, c.y), new Vector2(rw, h));
        Road(root, dirt, new Vector3(c.x + BoardLayout.HalfW, c.y), new Vector2(rw, h));

        // 돌담 (격자 바깥 테두리)
        float gw = BoardLayout.Cols * BoardLayout.Cell, gh = BoardLayout.Rows * BoardLayout.Cell;
        var wallShadow = Visuals.MakeSprite("WallShadow", root, Visuals.Square, new Color(0, 0, 0, 0.35f), 1f, -6);
        wallShadow.transform.position = new Vector3(c.x + 0.06f, c.y - 0.08f, 0);
        wallShadow.transform.localScale = new Vector3(gw + 0.4f, gh + 0.4f, 1);
        var wall = Visuals.MakeSprite("Wall", root, IconFactory.Ground(64, 64, 64f, new Color(0.42f, 0.42f, 0.45f), new Color(0.6f, 0.6f, 0.62f), 0.3f, 11), Color.white, 1f, -5);
        wall.transform.position = new Vector3(c.x, c.y, 0);
        wall.transform.localScale = new Vector3(gw + 0.34f, gh + 0.34f, 1);
        var floor = Visuals.MakeSprite("Floor", root, Visuals.Square, new Color(0.22f, 0.17f, 0.12f), 1f, -4);
        floor.transform.position = new Vector3(c.x, c.y, 0);
        floor.transform.localScale = new Vector3(gw + 0.06f, gh + 0.06f, 1);

        // 나무 판자 칸
        for (int x = 0; x < BoardLayout.Cols; x++)
        for (int y = 0; y < BoardLayout.Rows; y++)
        {
            var t = Visuals.MakeSprite("Tile", root, IconFactory.Tile, Color.white, BoardLayout.Cell * 0.96f, -3);
            t.transform.position = BoardLayout.CellPos(new Vector2Int(x, y));
        }

        // 출발 지점 표시
        var gate = Visuals.MakeSprite("Gate", root, IconFactory.Glow, new Color(1f, 0.3f, 0.2f, 0.7f), 1.1f, -1);
        gate.transform.position = BoardLayout.Waypoints[0];

        // 덤불 장식 (판 바깥)
        var rnd = new System.Random(7);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)(rnd.NextDouble() * 9.0 - 4.5);
            float y = (float)(rnd.NextDouble() * 12.0 - 4.5);
            if (Mathf.Abs(x - c.x) < BoardLayout.HalfW + 0.6f && Mathf.Abs(y - c.y) < BoardLayout.HalfH + 0.6f) continue;
            float s = 0.35f + (float)rnd.NextDouble() * 0.35f;
            var sh = Visuals.MakeSprite("BushShadow", root, IconFactory.Shadow, Color.white, s * 1.1f, -8);
            sh.transform.position = new Vector3(x + 0.05f, y - s * 0.3f, 0);
            for (int k = 0; k < 3; k++)
            {
                var b = Visuals.MakeSprite("Bush", root, Visuals.Circle, Color.Lerp(new Color(0.12f, 0.3f, 0.14f), new Color(0.25f, 0.5f, 0.22f), k / 2f), s * (1f - k * 0.25f), -7);
                b.transform.position = new Vector3(x - k * 0.04f, y + k * 0.05f, 0);
            }
        }
    }

    static void Road(Transform root, Sprite tex, Vector3 pos, Vector2 size)
    {
        var edge = Visuals.MakeSprite("RoadEdge", root, Visuals.Square, new Color(0.25f, 0.2f, 0.14f), 1f, -9);
        edge.transform.position = pos;
        edge.transform.localScale = new Vector3(size.x + 0.1f, size.y + 0.1f, 1f);
        var r = Visuals.MakeSprite("Road", root, tex, Color.white, 1f, -8);
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = size;
        r.transform.position = pos;
    }
}
