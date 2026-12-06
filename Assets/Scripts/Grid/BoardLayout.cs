using UnityEngine;

// 판의 위치 정보: 유닛을 놓는 격자(6×5)와 그 둘레를 도는 몬스터 길(웨이포인트).
public static class BoardLayout
{
    public const int Cols = 6;
    public const int Rows = 5;
    public const float Cell = 1.05f;
    public static readonly Vector2 Center = new Vector2(0f, 1.5f);

    // 몬스터 길: 격자를 시계 방향으로 한 바퀴 도는 사각형. 왼쪽 위에서 출발한다.
    public const float RoadWidth = 0.66f;
    const float RoadGap = 0.78f; // 격자 가장자리에서 길 중심까지
    public static readonly float HalfW = Cols * Cell / 2f + RoadGap;
    public static readonly float HalfH = Rows * Cell / 2f + RoadGap;

    public static readonly Vector3[] Waypoints =
    {
        new Vector3(Center.x - HalfW, Center.y + HalfH, 0f), // 왼쪽 위 (출발)
        new Vector3(Center.x + HalfW, Center.y + HalfH, 0f), // 오른쪽 위
        new Vector3(Center.x + HalfW, Center.y - HalfH, 0f), // 오른쪽 아래
        new Vector3(Center.x - HalfW, Center.y - HalfH, 0f), // 왼쪽 아래
    };

    static float[] segLen;
    public static float LoopLength
    {
        get { Init(); return loop; }
    }
    static float loop;

    static void Init()
    {
        if (segLen != null) return;
        segLen = new float[Waypoints.Length];
        loop = 0f;
        for (int i = 0; i < Waypoints.Length; i++)
        {
            segLen[i] = Vector3.Distance(Waypoints[i], Waypoints[(i + 1) % Waypoints.Length]);
            loop += segLen[i];
        }
    }

    // 출발점에서 길을 따라 d만큼 간 위치 (한 바퀴 넘으면 다시 처음부터)
    public static Vector3 PathPoint(float d)
    {
        Init();
        d = Mathf.Repeat(d, loop);
        for (int i = 0; i < Waypoints.Length; i++)
        {
            if (d <= segLen[i])
                return Vector3.Lerp(Waypoints[i], Waypoints[(i + 1) % Waypoints.Length], d / segLen[i]);
            d -= segLen[i];
        }
        return Waypoints[0];
    }

    // 격자 칸 중심 좌표
    public static Vector3 CellPos(Vector2Int c)
    {
        float x0 = Center.x - (Cols - 1) * Cell / 2f;
        float y0 = Center.y - (Rows - 1) * Cell / 2f;
        return new Vector3(x0 + c.x * Cell, y0 + c.y * Cell, 0f);
    }

    public static bool WorldToCell(Vector3 w, out Vector2Int c)
    {
        float x0 = Center.x - (Cols - 1) * Cell / 2f;
        float y0 = Center.y - (Rows - 1) * Cell / 2f;
        float fx = (w.x - x0) / Cell, fy = (w.y - y0) / Cell;
        int x = Mathf.RoundToInt(fx), y = Mathf.RoundToInt(fy);
        c = new Vector2Int(x, y);
        return x >= 0 && x < Cols && y >= 0 && y < Rows && Mathf.Abs(fx - x) <= 0.5f && Mathf.Abs(fy - y) <= 0.5f;
    }

    public static bool InGrid(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < Cols && c.y < Rows;
}
