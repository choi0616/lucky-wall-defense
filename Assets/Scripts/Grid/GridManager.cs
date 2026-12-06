using System.Collections.Generic;
using UnityEngine;

// 격자 타일 관리: 어느 칸에 어떤 유닛이 있는지, 최대 인구수, 빈 칸 찾기, 자리 바꾸기.
public class GridManager
{
    readonly Unit[,] cells = new Unit[BoardLayout.Cols, BoardLayout.Rows];
    public int Capacity { get; set; }          // 최대 인구수 (객잔 증축으로 증가)
    public int Population { get; private set; }

    public static int TotalCells => BoardLayout.Cols * BoardLayout.Rows;
    public bool IsFull => Population >= Capacity || Population >= TotalCells;

    public Unit At(Vector2Int c) => BoardLayout.InGrid(c) ? cells[c.x, c.y] : null;

    public IEnumerable<Unit> All()
    {
        for (int y = 0; y < BoardLayout.Rows; y++)
        for (int x = 0; x < BoardLayout.Cols; x++)
            if (cells[x, y] != null) yield return cells[x, y];
    }

    public List<Unit> AllList() => new List<Unit>(All());

    // 빈 칸 중 하나를 무작위로 고른다. 사거리를 주면 길에 닿는 칸을 먼저 고른다
    public bool TryGetEmptyCell(out Vector2Int cell, float range = 99f)
    {
        var empty = new List<Vector2Int>();
        var reach = new List<Vector2Int>();
        for (int y = 0; y < BoardLayout.Rows; y++)
        for (int x = 0; x < BoardLayout.Cols; x++)
        {
            if (cells[x, y] != null) continue;
            var c = new Vector2Int(x, y);
            empty.Add(c);
            if (DistanceToRoad(c) <= range - 0.3f) reach.Add(c);
        }
        cell = default;
        if (empty.Count == 0) return false;
        var pool = reach.Count > 0 ? reach : empty;
        cell = pool[Random.Range(0, pool.Count)];
        return true;
    }

    // 칸 중심에서 가장 가까운 길까지 거리
    public static float DistanceToRoad(Vector2Int c)
    {
        Vector3 p = BoardLayout.CellPos(c);
        float dx = BoardLayout.HalfW - Mathf.Abs(p.x - BoardLayout.Center.x);
        float dy = BoardLayout.HalfH - Mathf.Abs(p.y - BoardLayout.Center.y);
        return Mathf.Min(dx, dy);
    }

    public void Place(Unit u, Vector2Int c)
    {
        cells[c.x, c.y] = u;
        u.cell = c;
        u.transform.position = BoardLayout.CellPos(c);
        Population++;
    }

    public void Remove(Unit u)
    {
        if (u == null) return;
        if (BoardLayout.InGrid(u.cell) && cells[u.cell.x, u.cell.y] == u)
        {
            cells[u.cell.x, u.cell.y] = null;
            Population--;
        }
    }

    // 끌어서 옮기기: 빈 칸이면 이동, 유닛이 있으면 서로 자리 바꿈
    public void MoveOrSwap(Unit u, Vector2Int to)
    {
        if (!BoardLayout.InGrid(to) || u.cell == to) { u.transform.position = BoardLayout.CellPos(u.cell); return; }
        var other = cells[to.x, to.y];
        var from = u.cell;
        cells[from.x, from.y] = other;
        if (other != null) { other.cell = from; other.transform.position = BoardLayout.CellPos(from); }
        cells[to.x, to.y] = u;
        u.cell = to;
        u.transform.position = BoardLayout.CellPos(to);
    }

    public void Clear()
    {
        for (int y = 0; y < BoardLayout.Rows; y++)
        for (int x = 0; x < BoardLayout.Cols; x++)
        {
            if (cells[x, y] != null) Object.Destroy(cells[x, y].gameObject);
            cells[x, y] = null;
        }
        Population = 0;
    }

    // 주변 8칸 유닛
    public IEnumerable<Unit> Neighbors(Vector2Int c)
    {
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            if (dx == 0 && dy == 0) continue;
            var n = At(new Vector2Int(c.x + dx, c.y + dy));
            if (n != null) yield return n;
        }
    }
}
