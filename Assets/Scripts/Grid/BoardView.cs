using UnityEngine;

// 판 그림: 풀밭, 흙길, 성곽(돌담 + 성가퀴), 마루 칸, 나무·바위 장식.
// Resources/Art 그림이 있으면 쓰고, 없으면 예전처럼 코드로 그린 그림을 쓴다.
public static class BoardView
{
    public static float TopWorld => BoardLayout.Center.y + BoardLayout.HalfH + BoardLayout.RoadWidth / 2f + 0.15f;
    public static float BottomWorld => BoardLayout.Center.y - BoardLayout.HalfH - BoardLayout.RoadWidth / 2f - 0.15f;

    const float WallBorder = 0.28f; // 격자 가장자리에서 성벽 바깥까지

    public static void Build()
    {
        var root = new GameObject("Board").transform;
        var c = BoardLayout.Center;
        float w = BoardLayout.HalfW * 2f, h = BoardLayout.HalfH * 2f, rw = BoardLayout.RoadWidth;
        float gw = BoardLayout.Cols * BoardLayout.Cell, gh = BoardLayout.Rows * BoardLayout.Cell;

        // 풀밭 (화면 전체를 덮을 만큼 크게, 반복 무늬)
        var grassArt = Art.Get("tile_grass", 4f, true);
        if (grassArt != null)
        {
            var g = Visuals.MakeSprite("Grass", root, grassArt, Color.white, 1f, -10);
            g.drawMode = SpriteDrawMode.Tiled;
            g.size = new Vector2(16f, 40f);
            g.transform.position = new Vector3(0, c.y, 0);
        }
        else
        {
            var grass = Visuals.MakeSprite("Grass", root, IconFactory.Ground(128, 256, 128f / 12f, new Color(0.2f, 0.36f, 0.2f), new Color(0.3f, 0.48f, 0.26f), 0.05f, 3), Color.white, 1f, -10);
            grass.transform.position = new Vector3(0, c.y, 0);
            grass.transform.localScale = new Vector3(1.2f, 1.6f, 1f);
        }

        // 흙길 4개
        var dirt = Art.Get("tile_road", 1.4f, true) ?? IconFactory.Ground(64, 64, 64f, new Color(0.45f, 0.36f, 0.25f), new Color(0.6f, 0.49f, 0.34f), 0.12f, 7);
        Road(root, dirt, new Vector3(c.x, c.y + BoardLayout.HalfH), new Vector2(w + rw, rw));
        Road(root, dirt, new Vector3(c.x, c.y - BoardLayout.HalfH), new Vector2(w + rw, rw));
        Road(root, dirt, new Vector3(c.x - BoardLayout.HalfW, c.y), new Vector2(rw, h));
        Road(root, dirt, new Vector3(c.x + BoardLayout.HalfW, c.y), new Vector2(rw, h));

        // 성곽 (격자 바깥 테두리)
        float ww = gw + WallBorder * 2f, wh = gh + WallBorder * 2f;
        var wallShadow = Visuals.MakeSprite("WallShadow", root, Visuals.Square, new Color(0, 0, 0, 0.38f), 1f, -7);
        wallShadow.transform.position = new Vector3(c.x + 0.07f, c.y - 0.1f, 0);
        wallShadow.transform.localScale = new Vector3(ww + 0.06f, wh + 0.06f, 1);

        var wallArt = Art.Get("tile_wall", 1f, true);
        if (wallArt != null)
        {
            var wall = Visuals.MakeSprite("Wall", root, wallArt, Color.white, 1f, -6);
            wall.drawMode = SpriteDrawMode.Tiled;
            wall.size = new Vector2(ww, wh);
            wall.transform.position = new Vector3(c.x, c.y, 0);
            var edge = Visuals.MakeSprite("WallEdge", root, Visuals.Square, new Color(0.12f, 0.1f, 0.08f), 1f, -7);
            edge.transform.position = new Vector3(c.x, c.y, 0);
            edge.transform.localScale = new Vector3(ww + 0.05f, wh + 0.05f, 1);
        }
        else
        {
            var wall = Visuals.MakeSprite("Wall", root, IconFactory.Ground(64, 64, 64f, new Color(0.42f, 0.42f, 0.45f), new Color(0.6f, 0.6f, 0.62f), 0.3f, 11), Color.white, 1f, -6);
            wall.transform.position = new Vector3(c.x, c.y, 0);
            wall.transform.localScale = new Vector3(ww, wh, 1);
        }

        // 성가퀴: 성벽 바깥 가장자리를 따라 돌덩이를 일정한 간격으로 놓는다
        var merlon = Art.Get("merlon");
        if (merlon != null)
        {
            float mx = ww / 2f - 0.09f, my = wh / 2f - 0.09f;
            const float size = 0.2f;
            int nx = Mathf.RoundToInt(ww / 0.36f), ny = Mathf.RoundToInt(wh / 0.36f);
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(-mx, mx, i / (float)nx);
                Visuals.MakeSprite("Merlon", root, merlon, Color.white, size, -5).transform.position = new Vector3(c.x + x, c.y + my, 0);
                Visuals.MakeSprite("Merlon", root, merlon, Color.white, size, -5).transform.position = new Vector3(c.x + x, c.y - my, 0);
            }
            for (int i = 1; i < ny; i++)
            {
                float y = Mathf.Lerp(-my, my, i / (float)ny);
                Visuals.MakeSprite("Merlon", root, merlon, Color.white, size, -5).transform.position = new Vector3(c.x - mx, c.y + y, 0);
                Visuals.MakeSprite("Merlon", root, merlon, Color.white, size, -5).transform.position = new Vector3(c.x + mx, c.y + y, 0);
            }
        }

        // 안뜰 바닥
        var floorArt = Art.Get("tile_floor", 2f, true);
        var floor = Visuals.MakeSprite("Floor", root, floorArt ?? Visuals.Square, floorArt != null ? Color.white : new Color(0.22f, 0.17f, 0.12f), 1f, -4);
        floor.transform.position = new Vector3(c.x, c.y, 0);
        if (floorArt != null) { floor.drawMode = SpriteDrawMode.Tiled; floor.size = new Vector2(gw + 0.06f, gh + 0.06f); }
        else floor.transform.localScale = new Vector3(gw + 0.06f, gh + 0.06f, 1);

        // 마루 칸
        var cell = Art.Get("cell") ?? IconFactory.Tile;
        for (int x = 0; x < BoardLayout.Cols; x++)
        for (int y = 0; y < BoardLayout.Rows; y++)
        {
            var t = Visuals.MakeSprite("Tile", root, cell, Color.white, BoardLayout.Cell * 0.97f, -3);
            t.transform.position = BoardLayout.CellPos(new Vector2Int(x, y));
        }

        // 출발 지점 표시
        var gate = Visuals.MakeSprite("Gate", root, IconFactory.Glow, new Color(1f, 0.3f, 0.2f, 0.6f), 1.1f, -1);
        gate.transform.position = BoardLayout.Waypoints[0];
        var gateArt = Art.Get("gate");
        var flag = Art.Get("gate_flag");
        if (gateArt != null)
        {
            // 기와지붕 문: 출발 모서리 위에 세운다 (몬스터는 문 앞으로 지나감)
            var g = Visuals.MakeSprite("GateHouse", root, gateArt, Color.white, 1.15f, 0);
            g.transform.position = BoardLayout.Waypoints[0] + new Vector3(0.05f, 0.18f, 0);
        }
        else if (flag != null)
        {
            var f = Visuals.MakeSprite("GateFlag", root, flag, Color.white, 0.55f, 0);
            f.transform.position = BoardLayout.Waypoints[0] + new Vector3(0.12f, 0.12f, 0);
        }

        Decorate(root, c);
    }

    // 판 바깥 장식: 화면 양옆에 반쯤 걸친 나무(쿼터뷰)와 바위
    static void Decorate(Transform root, Vector2 c)
    {
        var pines = new[] { Art.Get("tree_pine"), Art.Get("tree_pine2"), Art.Get("tree_leaf") };
        var rocks = new[] { Art.Get("rock_1"), Art.Get("rock_2") };
        if (pines[0] == null)
        {
            OldBushes(root, c);
            return;
        }
        var rnd = new System.Random(7);
        float edgeX = BoardLayout.HalfW + BoardLayout.RoadWidth / 2f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (float y = c.y - BoardLayout.HalfH - 0.6f; y < c.y + BoardLayout.HalfH + 0.8f; y += 0.9f + (float)rnd.NextDouble() * 0.5f)
            {
                float s = 0.85f + (float)rnd.NextDouble() * 0.4f;
                float x = c.x + side * (edgeX + 0.35f + (float)rnd.NextDouble() * 0.3f);
                var sh = Visuals.MakeSprite("TreeShadow", root, IconFactory.Shadow, Color.white, s * 1.05f, -7);
                sh.transform.position = new Vector3(x + 0.1f, y - 0.12f, 0);
                var t = Visuals.MakeSprite("Tree", root, pines[rnd.Next(pines.Length)], Color.white, s, -2);
                t.transform.position = new Vector3(x, y, 0);
            }
        }
        // 위·아래 가장자리 바위 몇 개
        for (int i = 0; i < 6; i++)
        {
            float x = c.x + (float)(rnd.NextDouble() * 2 - 1) * BoardLayout.HalfW;
            float y = c.y + (i % 2 == 0 ? 1 : -1) * (BoardLayout.HalfH + BoardLayout.RoadWidth / 2f + 0.22f);
            var r = Visuals.MakeSprite("Rock", root, rocks[i % 2], Color.white, 0.32f + (float)rnd.NextDouble() * 0.12f, -7);
            r.transform.position = new Vector3(x, y, 0);
        }
    }

    static void OldBushes(Transform root, Vector2 c)
    {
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
        var edge = Visuals.MakeSprite("RoadEdge", root, Visuals.Square, new Color(0.22f, 0.17f, 0.11f, 0.85f), 1f, -9);
        edge.transform.position = pos;
        edge.transform.localScale = new Vector3(size.x + 0.1f, size.y + 0.1f, 1f);
        var r = Visuals.MakeSprite("Road", root, tex, Color.white, 1f, -8);
        r.drawMode = SpriteDrawMode.Tiled;
        r.size = size;
        r.transform.position = pos;
    }
}
